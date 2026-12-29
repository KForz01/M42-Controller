using System;

namespace M42Tool
{
    /// <summary>
    /// Xtrfy M42（Wings Tech / MWV602 方案）厂商通道里的 CPI 协议。
    ///
    /// 结论来源：对 ER_IROM1 的反汇编（0x0C3F2 处的分发器：先判 report[0]==4，
    /// 再取 report[1] 减 0xA0 查字节跳表，跳表项为 A0..AD 共 14 个处理函数），
    /// 以及真机逐条验证。
    ///
    /// A2 不是单纯的状态推送，它带子命令，区别在 report[2]：
    ///   0x01  写挡位表   —— 把 (flag, x, y) 写进第 report[3] 挡
    ///   0x02  设备主动上报 —— 表示「当前生效挡位 = report[3]」，携带该挡三元组
    ///   0x03  切换挡位   —— 立即切到第 report[3] 挡，并确保该挡等于给定三元组
    ///   0x04  写一个字节 —— 语义未明，未使用
    /// 其余 report[2] 值在固件里是空分支（do nothing），这就是早期试探
    /// 用 0x02 写入却毫无反应的原因。
    ///
    /// 注意 A2 每处理完一帧都会走 0x0B758 → 0x09C2A，按「当前配置挡」把数据区
    /// 那 30 字节整块重载到 RAM。因此写进 RAM 的挡位表只在两个配置挡数据都正确时
    /// 才稳定；配置挡选错（选到没数据的第 2 挡）会让整张表变成 0。
    /// 详见下面 OpProfile 的注释。
    ///
    /// 编码：每挡 3 字节 (flag, x, y)，x/y 恒等（X、Y 轴用同一个值）。
    ///   flag = 0x00            → 原始值 = x                （≤ 0xFF，即 ≤ 12750 CPI）
    ///   flag = 0x10 | 高字节    → 原始值 = (flag&amp;0x0F)&lt;&lt;8 | x
    /// 依据是出厂第 8 挡的三字节 (0x11, 0x40, 0x40)：0x140 = 320，320*50 = 16000，
    /// 与官方规格「400/800/1200/1600/3200/4000/7200/16000」的最后一挡完全对上。
    /// 前 7 挡 flag 全为 0，按其 x 值换算出 08/10/18/20/40/50/90 → 400..7200，同样吻合。
    ///
    /// 于是 CPI = 原始值 * 50，上限 320*50 = 16000。
    /// </summary>
    public static class CpiProto
    {
        /// <summary>鼠标硬件固定 8 个 CPI 挡位（固件里的表是 8 条 × 3 字节）。</summary>
        public const int SlotCount = 8;

        /// <summary>每个原始 LSB 对应的 CPI。</summary>
        public const int CpiUnit = 50;

        public const int MinCpi = 50;      // 原始值 0x001
        public const int MaxCpi = 16000;   // 原始值 0x140（出厂第 8 挡）

        /// <summary>界面未读取到设备配置时显示的 8 挡默认 CPI。</summary>
        public static readonly int[] DefaultCpiValues = { 400, 800, 1200, 1600, 2400, 3200, 6000, 16000 };

        /// <summary>原始值上限（9 bit：flag 低半字节做高字节）。</summary>
        public const int MaxRaw = 0x140;

        /// <summary>扩展标志：置位表示「高字节有效」，出厂第 8 挡为 0x11。</summary>
        public const byte FlagExtended = 0x10;

        /// <summary>厂商集合的报告长度（报告 ID 4，63 字节数据 + 1 字节 ID）。</summary>
        public const int ReportLength = 64;

        public const byte ReportId = 0x04;
        public const byte OpCpi = 0xA2;

        public const byte ModeWrite = 0x01;
        public const byte ModeNotify = 0x02;
        public const byte ModeSwitch = 0x03;

        /// <summary>
        /// A1 = 选配置挡（profile）。固件里 A1 处理函数（0x0B634）只认一个子命令：
        ///   report[2] == 1 且 report[3] != 表头[0x1b] 时，把 [0x1b] 记成 report[3]，
        ///   然后调 0x09C2A —— 从数据区 0x18002 + (n-1)*30 读 30 字节整块覆盖到
        ///   RAM 的 0x200009EC（就是 CPI 挡位表所在的那块 profile 结构）。
        ///
        /// 出厂数据区（ER_IROM2）里只有第 1 挡是完整的：
        ///   0x18002+ : A5 01 FF 00 08 08 00 10 10 ... 11 40 40 02 02 00
        ///               ↑  ↑  ↑  └── 8 挡三元组 ──┘ └ 传感器字节 ┘
        ///               |  |  启用挡位掩码 0xFF
        ///               |  默认生效挡位
        ///               0xA5 标记
        ///   0x18020+ : 全 0（第 2 挡没写过）
        /// 所以一旦鼠标停在配置挡 2，挡位表会被重载成全 0，表现为「CPI 全是 0 /
        /// 切了没反应 / 手感全乱」。这也是「切到此挡」曾经失效的真正原因。
        /// </summary>
        public const byte OpProfile = 0xA1;
        public const byte ProfileModeSelect = 0x01;

        /// <summary>M42 数据区里 2 个配置挡，只有第 1 个有出厂数据。</summary>
        public const int ProfileCount = 2;
        public const int FactoryProfile = 1;

        /// <summary>选配置挡：让固件把该挡的 30 字节整块重载进挡位表。</summary>
        public static byte[] ProfileSelectFrame(int profile)
        {
            if (profile < 1) profile = 1;
            if (profile > ProfileCount) profile = ProfileCount;
            byte[] frame = new byte[ReportLength];
            frame[0] = ReportId;
            frame[1] = OpProfile;
            frame[2] = ProfileModeSelect;
            frame[3] = (byte)profile;
            return frame;
        }

        // =================================================================
        // A0 = 在线读写「配置块」：一帧就生效，不刷固件、不重启
        //
        // 这三条都是真机上验证过的（官方 Infinity one 驱动写得快，走的就是这条路）：
        //   读：04 A0 01 01 00 *60
        //       设备随即主动回 1~2 帧：
        //       04 A0 01 01 01 02 A5 <生效挡> <掩码> <8 组三元组> <02 02 00> …
        //       30 字节 profile 从 report[6] 起。
        //   写：04 A0 01 02 01 02 <30 字节 profile> 00 *28
        //       设备原样 echo，并立即应用（0x0A72C 拷进 RAM 0x200009EC → 0x0A164 应用 CPI）。
        //   坑：report[36..63] 里除 report[40]（方案号，必须填 1）外必须全 0。
        //       以前带非零尾巴（03 1A 04 A5 …）时，
        //       固件会把尾巴当成「按动作码表分发 4 字节参数」，整帧被丢弃，
        //       连回包都没有——这也是历史上「改了没反应」的真正原因。
        //
        // 固件侧（0x0A6CE 起）：
        //   report[2] 必须 == 1；report[3]=0 回版本 / =1 置状态位并推上报 / =2 写数据块
        //   数据块分支要求 report[4]（块号）== 1 且 ≤ report[5]（上限），
        //   然后把 report[6..35] 这 30 字节逐字节拷进 RAM，再按 profile[1] 切挡并应用。
        //   掩码 profile[2] 是「哪几挡可用」的位图（CPI 键按它上下跳，见 0x9AF4 / 0x9B42），
        //   所以必须 0xFF；否则按键会跳过挡位、甚至原地不动。
        // =================================================================
        public const byte OpConfig = 0xA0;
        public const byte ConfigFamily = 0x01;
        public const byte ConfigData = 0x02;
        public const byte ConfigBlockIndex = 0x01;
        public const byte ConfigLimit = 0x02;
        public const byte ConfigMagic = 0xA5;
        public const int ConfigBlockLength = 30;
        public const byte ConfigAllSlots = 0xFF;

        // profile[27..29]：原厂 OemDrv SetCFG 调试串明确标为
        // Report / Angle&Lod / Line&Ripple&Debounce。
        public const int ReportByteOffset = 27;
        public const int AngleLodByteOffset = 28;
        public const int MiscDebounceByteOffset = 29;

        // Infinity Cfg.ini: LodNum=3, LodUI=1,2,3, LodHW=2,3,4；text.xml 为低/中/高。
        // 原厂 SetCFG 从 LodHW 表取值后还有 AND 3，因此线上两位编码为 2/3/0（4 回绕为 0）。
        public const byte LodMask = 0x03;
        public const byte LodLowCode = 0x02;
        public const byte LodMidCode = 0x03;
        public const byte LodHighCode = 0x00;

        // 反汇编中 profile[29] = (responseLevel << 2) | lineFlag | rippleFlag。
        // 原厂鼠标页显示公式为 2*level+2 ms；Cfg.ini DM=7 表示 0..7 共 8 档。
        // 本机块 0x14 => level=5 => 12ms，与旧版驱动截图一致。
        public const byte LineCorrectionMask = 0x01; // 直线修正
        public const byte RippleControlMask = 0x02;  // 平滑控制
        public const byte MiscFlagMask = 0x03;
        public const int DebounceShift = 2;
        public const int ResponseLevelMax = 7;

        // profile[28] 高 6 位为角度调整编码：code = 6 + 角度/5，覆盖 -30°..+30°（步进 5°）。
        // 原厂 OemDrv 保存取证：-30°→0x02、0°→0x1A、+15°→0x26。
        public const int AngleMin = -30;
        public const int AngleMax = 30;
        public const int AngleStep = 5;
        public const int AngleCodeCenter = 6;

        /// <summary>请求设备把当前 30 字节配置块推上来（回包用 TryParseConfigBlock 解）。</summary>
        public static byte[] ConfigReadFrame()
        {
            byte[] frame = new byte[ReportLength];
            frame[0] = ReportId;
            frame[1] = OpConfig;
            frame[2] = ConfigFamily;
            frame[3] = 0x01;
            return frame;
        }

        /// <summary>
        /// 读取芯片 PSD 参数（U 盘式握手识别用）：04 A0 01 00 00。
        /// 原厂 OemDrv 在打开配置接口后发送该帧，回包为 04 A0 01 00 00 &lt;PSD0&gt; &lt;PSD1&gt; ...
        /// </summary>
        public static byte[] PsdReadFrame()
        {
            byte[] frame = new byte[ReportLength];
            frame[0] = ReportId;
            frame[1] = OpConfig;
            frame[2] = ConfigFamily;
            frame[3] = 0x00;
            frame[4] = 0x00;
            return frame;
        }

        /// <summary>解析 A0 01 00 00 的 PSD 回包；兼容第一字节是否带报告 ID 4。</summary>
        public static bool TryParsePsd(byte[] report, out byte psd0, out byte psd1)
        {
            psd0 = 0;
            psd1 = 0;
            if (report == null) return false;
            int i = report.Length > 0 && report[0] == ReportId ? 1 : 0;
            if (report.Length < i + 7) return false;
            if (report[i] != OpConfig || report[i + 1] != ConfigFamily ||
                report[i + 2] != 0x00 || report[i + 3] != 0x00) return false;
            psd0 = report[i + 4];
            psd1 = report[i + 5];
            return true;
        }

        /// <summary>按界面上的 8 个 CPI 生成 30 字节配置块（A5 + 生效挡 + 掩码 + 8 三元组 + 02 02 00）。</summary>
        public static byte[] BuildProfileBlock(int[] cpis, int activeSlot)
        {
            return BuildProfileBlock(cpis, activeSlot, ConfigAllSlots);
        }

        /// <summary>
        /// 同上，但可指定位图 mask：哪一挡的位是 0，CPI 键就会跳过那一挡。
        /// 掩码全 0 会让按键原地不动，调用方负责至少留一挡。
        /// </summary>
        public static byte[] BuildProfileBlock(int[] cpis, int activeSlot, byte mask)
        {
            if (activeSlot < 0) activeSlot = 0;
            if (activeSlot > 7) activeSlot = 7;
            if ((mask & ConfigAllSlots) == 0) mask = ConfigAllSlots;
            byte[] b = new byte[ConfigBlockLength];
            b[0] = ConfigMagic;             // profile 标记
            b[1] = (byte)activeSlot;        // 生效挡
            b[2] = (byte)(mask & ConfigAllSlots);   // 位图：bit0..bit7 对应第 1..8 挡
            for (int i = 0; i < SlotCount; i++)
            {
                int raw = RawFromCpi(cpis == null || i >= cpis.Length ? MinCpi : cpis[i]);
                b[3 + i * 3] = FlagFromRaw(raw);
                b[4 + i * 3] = (byte)(raw & 0xFF);
                b[5 + i * 3] = (byte)(raw & 0xFF);
            }
            b[27] = 0x02;                   // 传感器字节（官方出厂值）
            b[28] = 0x02;
            b[29] = 0x00;
            return b;
        }

        /// <summary>
        /// 在线写配置块的帧：发出去就生效。
        /// report[40] 是「方案号」：固件把 30 字节搬进 RAM 后，直接把 report[40] 存为当前方案号
        /// （0x0A74A–0x0A75C）。它不能是 0——方案号为 0 时，按键功能表的偏移算出负数，
        /// 读表失败，灯效键会被当成「未分配功能」而退回默认动作（发 04 A1 02 并红蓝闪）。
        /// 出厂只有第 1 套方案有数据，所以固定填 1。其余尾巴字节仍保持全 0。
        /// </summary>
        public static byte[] ProfileCommitFrame(byte[] block)
        {
            byte[] frame = new byte[ReportLength];
            frame[0] = ReportId;
            frame[1] = OpConfig;
            frame[2] = ConfigFamily;
            frame[3] = ConfigData;
            frame[4] = ConfigBlockIndex;
            frame[5] = ConfigLimit;         // report[4] 不得超过 report[5]
            if (block != null)
                Array.Copy(block, 0, frame, 6, Math.Min(block.Length, ConfigBlockLength));
            frame[ProfileIndexOffset] = FactoryProfile;
            return frame;
        }

        /// <summary>A0 写配置块报文里「方案号」所在的字节偏移。</summary>
        public const int ProfileIndexOffset = 40;

        /// <summary>SetCFG1 中第二段灯效结构在 HID 帧内的起始偏移（前面是 30 字节 CPI/profile）。</summary>
        public const int LedConfigOffset = 36;

        /// <summary>灯效结构在去掉 6 字节报告头后的 57 字节数据区内的起始偏移。</summary>
        public const int LedDataOffset = LedConfigOffset - 6;

        /// <summary>
        /// 原厂保存键位前的完整 SetCFG1 帧：30 字节 CPI/传感器块 + A5 灯效结构。
        /// 固件 A0 block1 会从 report[40] 取当前方案号；若只发 CPI 而把灯效段清零，
        /// 会把当前灯效亮度/颜色一起改掉，因此宏保存路径必须带上当前灯效状态。
        /// </summary>
        public static byte[] ProfileAndLedCommitFrame(byte[] config30, int effect, int speed, int brightness, byte[] palette)
        {
            byte[] frame = ProfileCommitFrame(config30);

            frame[LedConfigOffset] = ConfigMagic;
            frame[LedConfigOffset + 1] = (byte)Math.Max(0, Math.Min(LedEffectCount - 1, effect));

            int sp = speed;
            if (sp < 0 || sp > LedSpeedMax) sp = 0;
            frame[LedConfigOffset + 2] = (byte)sp;

            int br = ClampBrightness(brightness);
            if (effect == LedOffIndex) br = 0;
            frame[LedConfigOffset + 3] = (byte)br;

            // LedConfigOffset+4 = report[40]，ProfileCommitFrame 已固定为出厂方案 1。
            frame[LedConfigOffset + 5] = 0x01; // 原厂 ColorFlag=1。

            byte[] pal = !IsBlankPalette(palette) ? palette : FactoryPalette();
            Array.Copy(pal, 0, frame, LedConfigOffset + 6, LedPaletteLength);
            return frame;
        }

        /// <summary>把 A4 灯效写入后的状态同步进 A0 block1 的 57 字节数据区缓存。</summary>
        public static void WriteLedStateIntoData57(byte[] data57, int effect, int speed,
            int brightness, byte[] palette)
        {
            if (data57 == null || data57.Length != 57)
                throw new ArgumentException("SetCFG1 数据区必须为 57 字节。");

            data57[LedDataOffset] = ConfigMagic;
            data57[LedDataOffset + 1] =
                (byte)Math.Max(0, Math.Min(LedEffectCount - 1, effect));

            int sp = speed;
            if (sp < 0 || sp > LedSpeedMax) sp = 0;
            data57[LedDataOffset + 2] = (byte)sp;

            int br = ClampBrightness(brightness);
            if (effect == LedOffIndex) br = 0;
            data57[LedDataOffset + 3] = (byte)br;

            // data57[34] 是方案号，必须保留；data57[35] 是原厂 ColorFlag。
            data57[LedDataOffset + 5] = 0x01;

            byte[] pal = !IsBlankPalette(palette) ? palette : FactoryPalette();
            Array.Copy(pal, 0, data57, LedDataOffset + 6, LedPaletteLength);
        }

        /// <summary>原样回写 A0 block1 的 57 字节数据区（30 字节 CPI/参数 + 27 字节灯效结构）。</summary>
        public static byte[] ProfileAndLedCommitFrameFromData57(byte[] data57)
        {
            if (data57 == null || data57.Length != 57)
                throw new ArgumentException("SetCFG1 数据区必须为 57 字节。");

            byte[] frame = new byte[ReportLength];
            frame[0] = ReportId;
            frame[1] = OpConfig;
            frame[2] = ConfigFamily;
            frame[3] = ConfigData;
            frame[4] = 0x01;
            frame[5] = ConfigLimit;
            Array.Copy(data57, 0, frame, 6, 57);
            frame[ProfileIndexOffset] = FactoryProfile;
            return frame;
        }

        /// <summary>从设备上报的帧里取出 30 字节配置块。</summary>
        public static bool TryParseConfigBlock(byte[] report, out byte[] block, out int activeSlot)
        {
            block = null;
            activeSlot = 0;
            if (report == null || report.Length < 36) return false;
            if (report[0] != ReportId || report[1] != OpConfig) return false;
            if (report[6] != ConfigMagic) return false;
            block = new byte[ConfigBlockLength];
            Array.Copy(report, 6, block, 0, ConfigBlockLength);
            activeSlot = block[1];
            return true;
        }

        public static int GetReportCode(byte[] block)
        {
            if (block == null || block.Length <= ReportByteOffset) return 0;
            return block[ReportByteOffset];
        }

        public static int GetLodCode(byte[] block)
        {
            if (block == null || block.Length <= AngleLodByteOffset) return 0;
            return block[AngleLodByteOffset] & LodMask;
        }

        public static int GetDebounceLevel(byte[] block)
        {
            if (block == null || block.Length <= MiscDebounceByteOffset) return 0;
            return block[MiscDebounceByteOffset] >> DebounceShift;
        }

        public static int ResponseLevelToMs(int level)
        {
            return 2 * Math.Max(0, Math.Min(ResponseLevelMax, level)) + 2;
        }

        public static int MsToResponseLevel(int ms)
        {
            int level = (ms - 2) / 2;
            return Math.Max(0, Math.Min(ResponseLevelMax, level));
        }

        public static void SetReportCode(byte[] block, int code)
        {
            if (block == null || block.Length != ConfigBlockLength)
                throw new ArgumentException("profile 必须是 30 字节。");
            block[ReportByteOffset] = (byte)(code & 0xFF);
        }

        /// <summary>只改 LOD 低两位，保留同字节里的角度/传感器高 6 位。</summary>
        public static void SetLodCode(byte[] block, int lodHardwareCode)
        {
            if (block == null || block.Length != ConfigBlockLength)
                throw new ArgumentException("profile 必须是 30 字节。");
            byte preserve = (byte)(block[AngleLodByteOffset] & ~LodMask);
            block[AngleLodByteOffset] = (byte)(preserve | (lodHardwareCode & LodMask));
        }

        /// <summary>只改消抖等级高 6 位，保留同字节的直线修正/波纹开关低两位。</summary>
        public static void SetDebounceLevel(byte[] block, int level)
        {
            if (block == null || block.Length != ConfigBlockLength)
                throw new ArgumentException("profile 必须是 30 字节。");
            if (level < 0 || level > 0x3F) throw new ArgumentOutOfRangeException("level");
            byte preserve = (byte)(block[MiscDebounceByteOffset] & MiscFlagMask);
            block[MiscDebounceByteOffset] = (byte)(preserve | (level << DebounceShift));
        }

        public static int GetAngleCode(byte[] block)
        {
            if (block == null || block.Length <= AngleLodByteOffset) return AngleCodeCenter;
            return (block[AngleLodByteOffset] >> 2) & 0x3F;
        }

        /// <summary>读角度调整（度），按原厂编码 0°=6、每 5° 一档换算并夹在 -30..+30。</summary>
        public static int GetAngleDeg(byte[] block)
        {
            int deg = (GetAngleCode(block) - AngleCodeCenter) * AngleStep;
            if (deg < AngleMin) deg = AngleMin;
            if (deg > AngleMax) deg = AngleMax;
            return deg;
        }

        /// <summary>只改 profile[28] 高 6 位的角度编码，保留同字节低 2 位的静默高度。</summary>
        public static void SetAngleDeg(byte[] block, int degrees)
        {
            if (block == null || block.Length != ConfigBlockLength)
                throw new ArgumentException("profile 必须是 30 字节。");
            int d = (int)Math.Round(degrees / (double)AngleStep) * AngleStep;
            if (d < AngleMin) d = AngleMin;
            if (d > AngleMax) d = AngleMax;
            int code = AngleCodeCenter + d / AngleStep;
            byte preserve = (byte)(block[AngleLodByteOffset] & LodMask);
            block[AngleLodByteOffset] = (byte)(((code & 0x3F) << 2) | preserve);
        }

        public static bool GetLineCorrection(byte[] block)
        {
            if (block == null || block.Length <= MiscDebounceByteOffset) return false;
            return (block[MiscDebounceByteOffset] & LineCorrectionMask) != 0;
        }

        /// <summary>只改 profile[29] bit0（直线修正），保留消抖等级与平滑控制位。</summary>
        public static void SetLineCorrection(byte[] block, bool enabled)
        {
            if (block == null || block.Length != ConfigBlockLength)
                throw new ArgumentException("profile 必须是 30 字节。");
            byte b = block[MiscDebounceByteOffset];
            block[MiscDebounceByteOffset] = enabled
                ? (byte)(b | LineCorrectionMask)
                : (byte)(b & ~LineCorrectionMask);
        }

        public static bool GetRippleControl(byte[] block)
        {
            if (block == null || block.Length <= MiscDebounceByteOffset) return false;
            return (block[MiscDebounceByteOffset] & RippleControlMask) != 0;
        }

        /// <summary>只改 profile[29] bit1（平滑控制），保留消抖等级与直线修正位。</summary>
        public static void SetRippleControl(byte[] block, bool enabled)
        {
            if (block == null || block.Length != ConfigBlockLength)
                throw new ArgumentException("profile 必须是 30 字节。");
            byte b = block[MiscDebounceByteOffset];
            block[MiscDebounceByteOffset] = enabled
                ? (byte)(b | RippleControlMask)
                : (byte)(b & ~RippleControlMask);
        }

        /// <summary>把任意 CPI 规范成协议能表达的值（50 的整数倍，且不超范围）。</summary>
        public static int Normalize(int cpi)
        {
            if (cpi < MinCpi) cpi = MinCpi;
            if (cpi > MaxCpi) cpi = MaxCpi;
            int steps = (int)Math.Round(cpi / (double)CpiUnit, MidpointRounding.AwayFromZero);
            if (steps < 1) steps = 1;
            if (steps > MaxRaw) steps = MaxRaw;
            return steps * CpiUnit;
        }

        /// <summary>CPI → 原始值（1..320），这是 9 bit 的数，不是 byte。</summary>
        public static int RawFromCpi(int cpi)
        {
            int steps = Normalize(cpi) / CpiUnit;
            if (steps < 1) steps = 1;
            if (steps > MaxRaw) steps = MaxRaw;
            return steps;
        }

        /// <summary>原始值 → CPI。</summary>
        public static int CpiFromRaw(int raw)
        {
            if (raw <= 0) return 0;
            return raw * CpiUnit;
        }

        /// <summary>由原始值算出 flag 字节：超过 8 bit 时把高字节塞进低半字节并置 0x10。</summary>
        public static byte FlagFromRaw(int raw)
        {
            if (raw <= 0xFF) return 0x00;
            return (byte)(FlagExtended | ((raw >> 8) & 0x0F));
        }

        /// <summary>由 (flag, x) 还原原始值。</summary>
        public static int RawFromFrame(byte flag, byte x)
        {
            return ((flag & 0x0F) << 8) | x;
        }

        /// <summary>构造一帧 64 字节的厂商报告（含报告 ID）。</summary>
        public static byte[] BuildFrame(byte mode, int index, int cpi)
        {
            byte[] frame = new byte[ReportLength];
            frame[0] = ReportId;
            frame[1] = OpCpi;
            frame[2] = mode;
            frame[3] = (byte)(index & 0x07);
            int raw = RawFromCpi(cpi);
            frame[4] = FlagFromRaw(raw);     // 超过 12750 时这里不是 0，见类注释
            frame[5] = (byte)(raw & 0xFF);   // X 轴
            frame[6] = (byte)(raw & 0xFF);   // Y 轴（出厂 X/Y 恒等，此处保持一致）
            return frame;
        }

        /// <summary>写挡位表：把第 index 挡设为 cpi。不改变当前生效挡位。</summary>
        public static byte[] WriteFrame(int index, int cpi)
        {
            return BuildFrame(ModeWrite, index, cpi);
        }

        /// <summary>切换挡位：立即让鼠标用第 index 挡的 cpi。这是真正改硬件 CPI 的那一步。</summary>
        public static byte[] SwitchFrame(int index, int cpi)
        {
            return BuildFrame(ModeSwitch, index, cpi);
        }

        /// <summary>
        /// 解析设备主动上报：04 A2 02 idx flag x y ...
        /// 表示当前生效挡位已变成 idx。
        /// </summary>
        public static bool TryParseNotify(byte[] report, out int index, out int cpi)
        {
            index = -1;
            cpi = 0;
            if (report == null || report.Length < 7) return false;
            if (report[0] != ReportId) return false;
            if (report[1] != OpCpi) return false;
            if (report[2] != ModeNotify) return false;
            index = report[3];
            if (index >= SlotCount) return false;
            cpi = CpiFromRaw(RawFromFrame(report[4], report[5]));
            return true;
        }

        // ---------------------------------------------------------------
        // 灯效（A4 命令族）
        //
        // 两个子命令，report[2] 区分：
        //   0x03  设备主动上报 —— 04 A4 03 <序号> <槽0> <槽1> 00 <槽3> <21字节调色板>
        //   0x01  主机写状态   —— 04 A4 01 <序号> <槽0> <槽1> 00 <槽3> <21字节调色板>
        //
        // 反汇编依据（A4 处理函数 0x0B790）：
        //   report[2]==1 时
        //     strb report[3] → 0x20000661           ← 灯效序号，就是「第几种灯效」
        //     r3 = 0x200002A8[序号*2]               ← 序号映射成 2..11 的字段组号
        //     bl 0xF068                             ← 按组号跳到该效果的参数槽
        //     槽[0] = report[4]、槽[1] = report[5]、槽[3] = report[7]
        //     report[8..0x1C] 共 21 字节 → 0x2000068E（7 组 RGB 调色板）
        //   （槽[2] 写入器不碰；序号 9 的槽是 00 00 00 00，灯全灭）
        //
        // 关键结论：这项是**主机能写的**。此前一直只发 A4 01 且序号写 00，
        // 等于原样回写，所以看起来「改了没反应」。真机实测把序号 0→9 逐个写，
        // 灯跟着换了 10 种状态。
        //
        // 于是「按下灯效键不换灯」不需要改固件：固件换灯后会推 04 A4 03，
        // 驱动收到后立刻补发一帧 A4 01 把序号写回锁定值即可。
        //
        // 各序号出厂参数槽（真机日志逐帧抄下来的，s1 恒为 0x0A）：
        //   0:01 0A 00 00   1:00 0A 00 10   2:00 0A 00 04   3:00 0A 00 00
        //   4:01 0A 00 10   5:01 0A 00 7F   6:00 0A 00 10   7:00 0A 00 7F
        //   8:01 0A 00 04   9:00 00 00 00（灭灯）
        // ---------------------------------------------------------------
        public const byte OpLed = 0xA4;
        public const byte LedNotify = 0x03;
        public const byte LedSet = 0x01;
        /// <summary>主机查询灯效现状的子命令：发 <c>04 A4 02</c>，回的也是 <c>04 A4 02</c>。</summary>
        public const byte LedQuery = 0x02;
        public const int LedEffectCount = 10;
        public const int LedOffIndex = 9;

        /// <summary>灯效序号 0–9 对应的界面显示名称。</summary>
        public static readonly string[] LedEffectNames =
        {
            "幻彩", "自定义呼吸", "常亮", "光谱循环", "单色拖尾",
            "单色换色拖尾", "多彩流光", "按键触发", "心跳波动", "关闭"
        };

        /// <summary>取灯效显示名称，越界时夹到合法区间。</summary>
        public static string LedEffectName(int index)
        {
            if (index < 0) index = 0;
            if (index >= LedEffectNames.Length) index = LedEffectNames.Length - 1;
            return LedEffectNames[index];
        }

        /// <summary>各序号参数槽的第 0 字节（report[4]）。</summary>
        private static readonly byte[] LedSlot0 = { 0x01, 0x00, 0x00, 0x00, 0x01, 0x01, 0x00, 0x00, 0x01, 0x00 };

        /// <summary>各序号参数槽的第 1 字节（report[5]），出厂恒 0x0A，灭灯挡是 0。</summary>
        private static readonly byte[] LedSlot1 = { 0x0A, 0x0A, 0x0A, 0x0A, 0x0A, 0x0A, 0x0A, 0x0A, 0x0A, 0x00 };

        /// <summary>各序号参数槽的第 3 字节（report[7]）。</summary>
        private static readonly byte[] LedSlot3 = { 0x00, 0x10, 0x04, 0x00, 0x10, 0x7F, 0x10, 0x7F, 0x04, 0x00 };

        /// <summary>
        /// 出厂调色板（21 字节 = 7 组 RGB）：
        /// 红 FA0000 / 绿 00FA00 / 蓝 0000FA / 白 FAFAFA / 金 ECCD00 / 青 00FAFA / 紫 FA00FA
        /// </summary>
        public static byte[] FactoryPalette()
        {
            return new byte[]
            {
                0xFA, 0x00, 0x00,
                0x00, 0xFA, 0x00,
                0x00, 0x00, 0xFA,
                0xFA, 0xFA, 0xFA,
                0xEC, 0xCD, 0x00,
                0x00, 0xFA, 0xFA,
                0xFA, 0x00, 0xFA
            };
        }

        public const int LedPaletteLength = 21;

        /// <summary>灯效动画速度的最大档值；实际范围 0–2，0 最快、2 最慢。</summary>
        public const int LedSpeedMax = 2;

        // ---------------------------------------------------------------
        // 灯效亮度：就是 report[5]（槽 1）。
        //
        // 官方固件在鼠标上提供的「按住灯效键 + 前进侧键调亮 / 后退侧键调暗」
        // 改的就是这个字段，范围 0–10，10 = 最亮（出厂值 0x0A），0 = 全灭。
        // 实测依据（官方固件，2026-12-11）：
        //   发 04 A4 01 03 00 <亮度> 00 00 + 21 字节调色板，
        //   亮度 10 → 9 → … → 0 逐级下探，人眼看到灯一级级变暗，0 时全灭。
        // 所以亮度完全由主机写，不需要改固件。
        // ---------------------------------------------------------------

        /// <summary>灯效亮度上限（report[5]）：0 = 全灭，10 = 最亮。</summary>
        public const int LedBrightnessMax = 10;

        /// <summary>灯效亮度出厂值（固件里每种灯效的槽 1 都是 0x0A）。</summary>
        public const int LedBrightnessDefault = 10;

        /// <summary>把亮度夹到合法区间。</summary>
        public static int ClampBrightness(int v)
        {
            if (v < 0) return 0;
            if (v > LedBrightnessMax) return LedBrightnessMax;
            return v;
        }

        /// <summary>灯效速度的出厂值（就是固件里每种灯效的槽字节 0）。</summary>
        public static int[] FactoryLedSpeeds()
        {
            int[] r = new int[LedEffectCount];
            for (int i = 0; i < LedEffectCount; i++) r[i] = LedSlot0[i];
            return r;
        }

        // ---------------------------------------------------------------
        // 灯效颜色：第 3 种（序号 2）和第 5 种（序号 4）是单色灯效，
        // 亮起来的颜色取自 21 字节调色板里的第 5 组（偏移 12，出厂 ECCD00 金色）。
        //
        // 实测依据（官方固件，2026-12-11，逐次人眼确认）：
        //   1) 7 组全写成同一个颜色 → 灯就变成那个颜色（证明颜色来自调色板）
        //   2) 7 组写成 7 种区分色 → 第 3 种、第 5 种亮起来的都是第 5 组（黄）
        //   3) 只把第 5 组改成薄荷绿 → 灯就是薄荷绿（定位确认）
        //
        // 所以改色 = 在这一帧里把第 5 组换成用户选的颜色：立即生效，不写 Flash 固件。
        // ---------------------------------------------------------------

        /// <summary>单色灯效取色用的调色板组下标（0 起，即第 5 组）。</summary>
        public const int LedColorPaletteIndex = 4;

        /// <summary>出厂单色（第 5 组）颜色 0xRRGGBB。</summary>
        public const int LedColorDefault = 0xECCD00;

        /// <summary>该灯效能不能改颜色：第 2、3、5、9 种（序号 1、2、4、8）。</summary>
        public static bool IsColorEffect(int index)
        {
            return index == 1 || index == 2 || index == 4 || index == 8;
        }

        /// <summary>把颜色分量压到固件能表达的范围：单通道 0–250。</summary>
        public static byte LedChannel(int v)
        {
            if (v < 0) v = 0;
            if (v > 250) v = 250;
            return (byte)v;
        }

        /// <summary>把 0xRRGGBB 写进调色板第 LedColorPaletteIndex 组，返回新数组（不改原数组）。</summary>
        public static byte[] PaletteWithColor(byte[] basePalette, int rgb)
        {
            byte[] pal = basePalette != null && basePalette.Length >= LedPaletteLength && !IsBlankPalette(basePalette)
                ? (byte[])basePalette.Clone()
                : FactoryPalette();
            int off = LedColorPaletteIndex * 3;
            pal[off] = LedChannel((rgb >> 16) & 0xFF);
            pal[off + 1] = LedChannel((rgb >> 8) & 0xFF);
            pal[off + 2] = LedChannel(rgb & 0xFF);
            return pal;
        }

        /// <summary>
        /// 构造「切换到第 index 种灯效」的帧。
        /// palette 为 21 字节调色板；传 null 用出厂调色板。
        /// </summary>
        public static byte[] LedSetFrame(int index, byte[] palette)
        {
            return LedSetFrame(index, -1, palette);
        }

        /// <summary>
        /// 构造「切换到第 index 种灯效 + 指定动画速度」的帧。
        /// speed 传 -1 表示用该灯效的出厂值；合法范围 0–2（0 最快、2 最慢）。
        /// 这个字节就是 report[4]，固件写进 RAM 当前灯效的槽字节 0，动画每一拍都读它。
        /// </summary>
        public static byte[] LedSetFrame(int index, int speed, byte[] palette)
        {
            return LedSetFrame(index, speed, -1, palette);
        }

        /// <summary>
        /// 构造「切换到第 index 种灯效 + 指定动画速度 + 指定亮度」的帧。
        /// brightness 传 -1 用该灯效出厂亮度（0x0A）；0 = 全灭，10 = 最亮。
        /// 这个字节就是 report[5]（槽 1），也就是鼠标上「灯效键 + 侧键」调的那个亮度。
        /// </summary>
        public static byte[] LedSetFrame(int index, int speed, int brightness, byte[] palette)
        {
            if (index < 0) index = 0;
            if (index >= LedEffectCount) index = LedEffectCount - 1;
            byte[] frame = new byte[ReportLength];
            frame[0] = ReportId;
            frame[1] = OpLed;
            frame[2] = LedSet;
            frame[3] = (byte)index;
            int sp = speed < 0 ? LedSlot0[index] : speed;
            if (sp > LedSpeedMax) sp = LedSpeedMax;
            frame[4] = (byte)sp;
            // 灭灯挡（序号 9）的槽 1 本来就是 0：不管亮度设多少都保持灭灯
            int br = brightness < 0 ? LedSlot1[index] : ClampBrightness(brightness);
            if (index == LedOffIndex) br = 0;
            frame[5] = (byte)br;
            frame[6] = 0x00;
            frame[7] = LedSlot3[index];
            byte[] pal = palette != null && palette.Length >= LedPaletteLength && !IsBlankPalette(palette) ? palette : FactoryPalette();
            Array.Copy(pal, 0, frame, 8, LedPaletteLength);
            return frame;
        }

        /// <summary>
        /// 调色板是否「空白」（全 0）。全 0 的调色板写进鼠标会让依赖调色板的多色灯效直接灭灯，
        /// 所以写灯效时遇到空白调色板一律换成出厂调色板。
        /// </summary>
        public static bool IsBlankPalette(byte[] palette)
        {
            if (palette == null) return true;
            int n = Math.Min(palette.Length, LedPaletteLength);
            for (int i = 0; i < n; i++)
                if (palette[i] != 0) return false;
            return true;
        }

        /// <summary>
        /// 读当前灯效状态：发 <c>04 A4 02</c>。真机实测设备会立刻回一帧
        ///   <c>04 A4 02 &lt;序号&gt; &lt;速度&gt; &lt;亮度&gt; 00 00 + 21 字节调色板</c>，
        /// 也就是「当前第几种灯效 / 速度 / 亮度」，开局驱动就是靠它把灯效页填对的。
        /// </summary>
        public static byte[] LedReadFrame()
        {
            byte[] frame = new byte[ReportLength];
            frame[0] = ReportId;
            frame[1] = OpLed;
            frame[2] = LedQuery;
            return frame;
        }

        /// <summary>
        /// 判断一帧会不会去动配置区 Flash。整个 A0–AD 家族里只有下面这几条会写 Flash，
        /// 其它命令只碰 RAM。
        ///
        /// 反汇编依据（官方 ER_IROM1，基址 0，文件偏移＝代码地址）：
        ///   · <c>A0 01 02 &lt;块号≥2&gt; A5 …</c>：0x0A978 → 0x1ECE(offset, buf, 55) 页编程，
        ///     写 <c>0x18000 + (档-1)*0x50</c>，写完立刻 0xC53A 从 Flash 重读键位。
        ///   · <c>A3 01 &lt;值&gt;</c>：0x0B768 → 0x0CB0C 把 <c>0x18000</c> 整页 512 字节重拼再编程。
        ///   · <c>A8</c>：0x0AB70，记录分块上传，尾部 0xCA58 → 0x2202（页读-改-写，页 3..0x12）。
        ///   · <c>AA</c>：0x0ACB4，删记录/清表，0xC76C → 0x2202 写回 5 字节头。
        ///   · <c>AB</c>：0x0C290，按 key 找到记录后 0xCA1A → 0x2202 写 30 字节负载。
        ///   · <c>AC</c>：0x0ADAE，扫描并作废坏记录，内部 0xC620 → 0x23A8 页编程。
        /// A7（0x0A9EE）/ A9（0x0AE62）只改游标状态 <c>0x20000A4A</c>，不落 Flash，放行。
        /// </summary>
        public static bool WouldWriteFlash(byte[] frame)
        {
            if (frame == null || frame.Length < 3) return false;
            if (frame[0] != ReportId) return false;
            int op = frame[1];
            if (op == 0xA3) return true;                                   // 提交配置页整页重编程
            if (op == 0xA8) return true;                                   // 记录分块上传（0xCA58 → 0x2202 页编程）
            if (op == 0xAA) return true;                                   // 删/清记录（0xC76C → 0x2202）
            if (op == 0xAB) return true;                                   // 写 30 字节进记录（0xCA1A → 0x2202）
            if (op == 0xAC) return true;                                   // 整理记录表（0xC620 → 0x23A8）
            if (op == 0xA0 && frame.Length > 5 && frame[2] == 0x01 && frame[3] == 0x02 && frame[4] >= 2)
                return true;                                               // 块号≥2 = 按键记录整块写入
            return false;
        }

        /// <summary>解析 <c>04 A4 02</c> 的回包，取出序号 / 速度 / 亮度。</summary>
        public static bool TryParseLedState(byte[] report, out int effect, out int speed, out int brightness)
        {
            effect = -1;
            speed = -1;
            brightness = -1;
            if (report == null || report.Length < 8) return false;
            if (report[0] != ReportId || report[1] != OpLed || report[2] != LedQuery) return false;
            if (report[3] >= LedEffectCount) return false;
            effect = report[3];
            speed = report[4];
            brightness = report[5];
            return true;
        }

        /// <summary>解析灯效上报，同时取出它带的调色板（用来原样回写）。</summary>
        public static bool TryParseLedNotify(byte[] report, out int effect, out byte[] palette)
        {
            effect = -1;
            palette = null;
            if (report == null || report.Length < 8 + LedPaletteLength) return false;
            if (report[0] != ReportId) return false;
            if (report[1] != OpLed) return false;
            if (report[2] != LedNotify) return false;
            int idx = report[3];
            if (idx >= LedEffectCount) return false;
            effect = idx;
            palette = new byte[LedPaletteLength];
            Array.Copy(report, 8, palette, 0, LedPaletteLength);
            return true;
        }

        public static bool TryParseLedNotify(byte[] report, out int effect)
        {
            byte[] pal;
            return TryParseLedNotify(report, out effect, out pal);
        }
    }
}
