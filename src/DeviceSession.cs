using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;

namespace M42Tool
{
    internal static class PacketTrace
    {
        private static readonly object Gate = new object();
        private static string _path;

        public static string Path
        {
            get
            {
                lock (Gate)
                {
                    if (_path != null) return _path;
                    string dir = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "logs");
                    try { Directory.CreateDirectory(dir); } catch { }
                    _path = System.IO.Path.Combine(dir, "hid-trace-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".log");
                    return _path;
                }
            }
        }

        public static void Event(string text)
        {
            Write("EV", null, text);
        }

        public static void Tx(byte[] data, string tag)
        {
            Write("TX", data, tag);
        }

        public static void Rx(byte[] data)
        {
            Write("RX", data, "");
        }

        private static void Write(string dir, byte[] data, string tag)
        {
            try
            {
                StringBuilder sb = new StringBuilder();
                sb.Append(DateTime.Now.ToString("HH:mm:ss.fff"));
                sb.Append(' ').Append(dir);
                if (!string.IsNullOrEmpty(tag)) { sb.Append(' ').Append(tag); }
                if (data != null)
                {
                    int n = Math.Min(64, data.Length);
                    sb.Append(' ');
                    for (int i = 0; i < n; i++)
                    {
                        if (i > 0) sb.Append(' ');
                        sb.Append(data[i].ToString("X2"));
                    }
                    if (data.Length > n) sb.Append(" ...");
                }
                sb.AppendLine();
                lock (Gate) { File.AppendAllText(Path, sb.ToString(), Encoding.UTF8); }
            }
            catch { }
        }
    }

    public sealed class M42Snapshot
    {
        public bool HasConfig;
        public int ActiveSlot;
        public byte SlotMask;
        public readonly int[] Cpi = new int[CpiProto.SlotCount];
        public byte[] ConfigBlock;
        public byte[] ConfigData57;

        public bool HasKeys;
        public byte[] KeyPayload;

        public bool HasLed;
        public int LedEffect;
        public int LedSpeed;
        public int LedBrightness;
        public byte[] LedPalette;

        public readonly List<string> RawReports = new List<string>();
    }

    /// <summary>
    /// 对 M42 厂商 HID 通道的唯一访问入口。所有写操作串行化，避免两个页面同时抢报告。
    /// 这里不引用 OemDrv.exe / MenuEx.dll，也不做 SetParent 注入。
    /// </summary>
    public sealed class DeviceSession : IDisposable
    {
        public const ushort Vid = 0x2EA8;
        public const ushort Pid = 0x2203;
        public const string NotInsertedMessage = "未插入鼠标。";

        private readonly object _ioLock = new object();
        private readonly Queue<byte[]> _rx = new Queue<byte[]>();
        private HidDevice _dev;
        public HidInfo Info { get; private set; }
        public bool IsOpen { get { return _dev != null; } }

        public event Action<string> Log;

        private void Emit(string text)
        {
            PacketTrace.Event(text);
            Action<string> h = Log;
            if (h != null) { try { h(text); } catch { } }
        }

        public static List<HidInfo> FindChannels()
        {
            List<HidInfo> all = HidDevice.Enumerate(Vid, Pid);
            List<HidInfo> vendor = all.FindAll(delegate(HidInfo x) { return x.IsVendorChannel && x.OutputLength >= 64; });
            return vendor.Count > 0 ? vendor : all;
        }

        public string Connect()
        {
            Close();
            List<HidInfo> list = FindChannels();
            if (list.Count == 0)
                throw new InvalidOperationException(NotInsertedMessage);

            HidInfo chosen = list[0];
            HidDevice dev = HidDevice.Open(chosen);
            if (dev == null)
            {
                int err = HidDevice.LastOpenError;
                throw new InvalidOperationException("打开配置通道失败，Win32 错误 " + err + "。请确认鼠标已连接，或关闭其它正在独占该接口的程序后重试。");
            }
            _dev = dev;
            Info = chosen;
            lock (_rx) { _rx.Clear(); }
            // 全程序只允许这一个线程读 HID 流；旧探针“每次 ReadOnce 开线程”的做法
            // 会在超时后留下多个阻塞读者并随机吃掉回包。
            _dev.StartListener(OnReport);
            try
            {
                ValidateM42Identity();
            }
            catch (Exception ex)
            {
                try { Emit("设备校验未通过：" + ex.Message); } catch { }
                Close();
                throw new InvalidOperationException(NotInsertedMessage);
            }
            Emit("已连接 " + chosen.Summary);
            return chosen.Summary;
        }

        /// <summary>
        /// 与原厂一致的握手校验：发 A0 01 00 00 读 PSD，必须是 M42 的 0x0A,0x13。
        /// Infinity One 虽然 VID/PID 和接口描述符相同，但 PSD=0x0A,0x05，会被拒绝。
        /// </summary>
        private void ValidateM42Identity()
        {
            byte[] frame = CpiProto.PsdReadFrame();
            List<byte[]> rs = Request(frame, CpiProto.OpConfig, 900, delegate(List<byte[]> list)
            {
                byte p0, p1;
                return ExtractPsd(list, out p0, out p1);
            });
            byte psd0, psd1;
            if (!ExtractPsd(rs, out psd0, out psd1))
                throw new InvalidOperationException("已打开 M42 配置接口，但读取芯片 PSD 失败。");
            if (psd0 != DevicePresence.ExpectedPsd0 || psd1 != DevicePresence.ExpectedPsd1)
            {
                throw new InvalidOperationException(string.Format(
                    "检测到同类鼠标，但芯片 PSD=0x{0:X2},0x{1:X2}，不是 Xtrfy M42（需要 0x{2:X2},0x{3:X2}）。",
                    psd0, psd1, DevicePresence.ExpectedPsd0, DevicePresence.ExpectedPsd1));
            }
        }

        private static bool ExtractPsd(List<byte[]> reports, out byte psd0, out byte psd1)
        {
            psd0 = 0;
            psd1 = 0;
            if (reports == null) return false;
            for (int i = 0; i < reports.Count; i++)
            {
                byte p0, p1;
                if (CpiProto.TryParsePsd(reports[i], out p0, out p1) && (p0 != 0 || p1 != 0))
                {
                    psd0 = p0;
                    psd1 = p1;
                    return true;
                }
            }
            return false;
        }

        private void OnReport(byte[] report)
        {
            if (report == null) return;
            PacketTrace.Rx(report);
            lock (_rx)
            {
                _rx.Enqueue(report);
                if (_rx.Count > 512) _rx.Dequeue();
                Monitor.PulseAll(_rx);
            }
        }

        public void Close()
        {
            lock (_ioLock)
            {
                if (_dev != null)
                {
                    try { _dev.Dispose(); } catch { }
                    _dev = null;
                }
                lock (_rx) { _rx.Clear(); Monitor.PulseAll(_rx); }
            }
        }

        private void EnsureOpen()
        {
            if (_dev == null) throw new InvalidOperationException("设备尚未连接。");
        }

        /// <summary>发送一帧并收集指定操作码的回包。设备可能先回声，也可能分多帧上报。</summary>
        public List<byte[]> Request(byte[] frame, byte op, int waitMs,
            Func<List<byte[]>, bool> completion = null, int minSettleMs = 0)
        {
            lock (_ioLock)
            {
                EnsureOpen();

                // 丢掉上一条命令残留的回声/通知，避免把旧帧当成本次响应。
                lock (_rx) { _rx.Clear(); }

                DateTime start = DateTime.Now;
                try
                {
                    PacketTrace.Tx(frame, "REQ op=" + op.ToString("X2"));
                    _dev.Write(frame);
                }
                catch (Exception ex)
                {
                    PacketTrace.Event("HID 写失败：" + ex.Message);
                    throw new InvalidOperationException("HID 写失败：" + ex.Message, ex);
                }

                List<byte[]> matched = new List<byte[]>();
                int total = waitMs <= 0 ? 450 : waitMs;
                DateTime deadline = start.AddMilliseconds(total);
                while (DateTime.Now < deadline)
                {
                    if (completion != null && completion(matched) &&
                        (DateTime.Now - start).TotalMilliseconds >= minSettleMs)
                    {
                        break;
                    }

                    byte[] r = null;
                    int remain = (int)Math.Max(1, (deadline - DateTime.Now).TotalMilliseconds);
                    lock (_rx)
                    {
                        if (_rx.Count > 0) r = _rx.Dequeue();
                        else Monitor.Wait(_rx, Math.Min(remain, 100));
                    }
                    if (r == null) continue;
                    if (MatchesOp(r, op)) matched.Add(r);
                }
                return matched;
            }
        }

        private static bool MatchesOp(byte[] r, byte op)
        {
            if (r == null || r.Length < 2) return false;
            if (r[0] == CpiProto.ReportId && r[1] == op) return true;
            if (r[0] == op) return true;
            return false;
        }

        public void SendOnly(byte[] frame, int settleMs)
        {
            lock (_ioLock)
            {
                EnsureOpen();
                PacketTrace.Tx(frame, "SEND");
                _dev.Write(frame);
                if (settleMs > 0) Thread.Sleep(settleMs);
            }
        }

        public M42Snapshot ReadAll()
        {
            M42Snapshot snap = new M42Snapshot();
            List<byte[]> a0 = Request(KeyMacroProto.ReadFrame(), CpiProto.OpConfig, 750);
            foreach (byte[] r in a0)
            {
                snap.RawReports.Add(HidDevice.ToHex(TrimTo64(r)));
                byte[] block;
                int active;
                if (CpiProto.TryParseConfigBlock(r, out block, out active) && r.Length > 6 && r[4] == 0x01)
                {
                    snap.HasConfig = true;
                    snap.ConfigBlock = block;
                        if (r.Length >= 63 && r[6] == CpiProto.ConfigMagic && r[36] == CpiProto.ConfigMagic)
                        {
                            snap.ConfigData57 = new byte[57];
                            Array.Copy(r, 6, snap.ConfigData57, 0, 57);
                        }
                        snap.ActiveSlot = active;
                    snap.SlotMask = block[2];
                    for (int i = 0; i < CpiProto.SlotCount; i++)
                    {
                        int raw = CpiProto.RawFromFrame(block[3 + i * 3], block[4 + i * 3]);
                        snap.Cpi[i] = CpiProto.CpiFromRaw(raw);
                    }
                }

                byte[] keys;
                if (KeyMacroProto.TryParseKeyPage(r, out keys))
                {
                    snap.HasKeys = true;
                    snap.KeyPayload = keys;
                }
            }

            List<byte[]> a4 = Request(CpiProto.LedReadFrame(), CpiProto.OpLed, 450);
            foreach (byte[] r in a4)
            {
                int effect, speed, brightness;
                if (CpiProto.TryParseLedState(r, out effect, out speed, out brightness))
                {
                    snap.HasLed = true;
                    snap.LedEffect = effect;
                    snap.LedSpeed = speed;
                    snap.LedBrightness = brightness;
                    if (r.Length >= 8 + CpiProto.LedPaletteLength)
                    {
                        snap.LedPalette = new byte[CpiProto.LedPaletteLength];
                        Array.Copy(r, 8, snap.LedPalette, 0, CpiProto.LedPaletteLength);
                    }
                }
            }

            // 旧版 CPI/参数即时写入可能已把 A0 尾部灯效区清零。A4 是当前运行灯效状态，
            // 用它补齐 57 字节 SetCFG1 缓存，避免后续宏保存或 CPI 提交继续写零。
            if (snap.HasConfig && snap.ConfigBlock != null &&
                snap.ConfigBlock.Length == CpiProto.ConfigBlockLength && snap.HasLed)
            {
                if (snap.ConfigData57 == null || snap.ConfigData57.Length != 57)
                {
                    snap.ConfigData57 = new byte[57];
                    Array.Copy(snap.ConfigBlock, 0, snap.ConfigData57, 0,
                        CpiProto.ConfigBlockLength);
                }
                CpiProto.WriteLedStateIntoData57(snap.ConfigData57,
                    snap.LedEffect, snap.LedSpeed, snap.LedBrightness, snap.LedPalette);
            }
            return snap;
        }

        private static byte[] TrimTo64(byte[] r)
        {
            if (r == null) return new byte[0];
            int n = Math.Min(64, r.Length);
            byte[] b = new byte[n];
            Array.Copy(r, b, n);
            return b;
        }

        /// <summary>
        /// 立即应用 8 挡 CPI（A0 写 RAM profile + A2 切当前挡触发传感器应用）。
        /// 注意：这不是 A3 配置 Flash 整页提交；A3 会重拼并擦写配置页，历史上有误伤键位的风险，
        /// 在没有完整 Flash 镜像备份/回读前不放进“保存”按钮。
        /// </summary>
        public M42Snapshot ApplyCpi(int[] cpis, int activeSlot, byte mask, byte[] originalBlock,
            byte[] originalData57 = null, int ledEffect = -1, int ledSpeed = -1,
            int ledBrightness = -1, byte[] ledPalette = null)
        {
            if (cpis == null || cpis.Length != CpiProto.SlotCount)
                throw new ArgumentException("必须正好提供 8 个 CPI。");
            activeSlot = Math.Max(0, Math.Min(CpiProto.SlotCount - 1, activeSlot));
            if (mask == 0) mask = CpiProto.ConfigAllSlots;

            // 关键：profile 最后 3 字节是传感器参数（不同机器/驱动版本可能是 03 1A 14，
            // 不是出厂镜像里的 02 02 00）；禁用挡也可能合法地保存为 raw=0。
            // 因此必须基于读回的 30 字节做局部修改，不能用模板整块覆盖。
            byte[] block;
            if (originalBlock != null && originalBlock.Length == CpiProto.ConfigBlockLength)
            {
                block = (byte[])originalBlock.Clone();
                block[0] = CpiProto.ConfigMagic;
            }
            else
            {
                int[] norm0 = new int[CpiProto.SlotCount];
                for (int i = 0; i < CpiProto.SlotCount; i++) norm0[i] = CpiProto.Normalize(cpis[i]);
                block = CpiProto.BuildProfileBlock(norm0, activeSlot, mask);
            }

            block[1] = (byte)activeSlot;
            block[2] = mask;
            for (int i = 0; i < CpiProto.SlotCount; i++)
            {
                bool enabled = (mask & (1 << i)) != 0;
                if (enabled)
                {
                    int raw = CpiProto.RawFromCpi(cpis[i]);
                    block[3 + i * 3] = CpiProto.FlagFromRaw(raw);
                    block[4 + i * 3] = (byte)(raw & 0xFF);
                    block[5 + i * 3] = (byte)(raw & 0xFF);
                }
                else if (originalBlock == null)
                {
                    // 没有原表可保留时，禁用挡写 0，而不是塞一个 50 CPI 的有效三元组。
                    block[3 + i * 3] = 0;
                    block[4 + i * 3] = 0;
                    block[5 + i * 3] = 0;
                }
            }

            int switchCpi = CpiProto.CpiFromRaw(CpiProto.RawFromFrame(
                block[3 + activeSlot * 3], block[4 + activeSlot * 3]));
            byte[] committedData57 = CommitProfileBlock(block, activeSlot, switchCpi,
                originalData57, ledEffect, ledSpeed, ledBrightness, ledPalette);
            Emit("CPI 已写入 RAM 并切换到第 " + (activeSlot + 1) + " 挡。");
            M42Snapshot snapshot = SnapshotFromConfigBlock(block, activeSlot);
            AttachCommittedLedContext(snapshot, committedData57,
                ledEffect, ledSpeed, ledBrightness, ledPalette);
            return snapshot;
        }

        private static M42Snapshot SnapshotFromConfigBlock(byte[] block, int activeSlot)
        {
            M42Snapshot snap = new M42Snapshot();
            if (block == null || block.Length != CpiProto.ConfigBlockLength) return snap;
            snap.HasConfig = true;
            snap.ConfigBlock = (byte[])block.Clone();
            snap.ActiveSlot = Math.Max(0, Math.Min(CpiProto.SlotCount - 1, activeSlot));
            snap.SlotMask = block[2];
            for (int i = 0; i < CpiProto.SlotCount; i++)
            {
                int raw = CpiProto.RawFromFrame(block[3 + i * 3], block[4 + i * 3]);
                snap.Cpi[i] = CpiProto.CpiFromRaw(raw);
            }
            return snap;
        }

        /// <summary>
        /// 提交 30 字节 profile，并补 A2 切挡。CPI/参数即时写入也必须保留 SetCFG1 后 27 字节
        /// 灯效结构；只发 30 字节模板会让固件把亮度、速度和调色板当成 0。
        /// 返回实际提交的 57 字节数据区；没有可用灯效上下文时返回 null。
        /// </summary>
        public byte[] CommitProfileBlock(byte[] block30, int activeSlot, int switchCpi,
            byte[] originalData57 = null, int ledEffect = -1, int ledSpeed = -1,
            int ledBrightness = -1, byte[] ledPalette = null)
        {
            if (block30 == null || block30.Length != CpiProto.ConfigBlockLength)
                throw new ArgumentException("profile 必须是 30 字节。");
            activeSlot = Math.Max(0, Math.Min(CpiProto.SlotCount - 1, activeSlot));

            byte[] data57 = null;
            byte[] frame;
            if (originalData57 != null && originalData57.Length == 57 &&
                originalData57[CpiProto.LedDataOffset] == CpiProto.ConfigMagic)
            {
                data57 = (byte[])originalData57.Clone();
                Array.Copy(block30, 0, data57, 0, CpiProto.ConfigBlockLength);
                frame = CpiProto.ProfileAndLedCommitFrameFromData57(data57);
            }
            else if (ledBrightness >= 0)
            {
                int effect = ledEffect >= 0 ? ledEffect : 0;
                int speed = ledSpeed >= 0 ? ledSpeed : 0;
                frame = CpiProto.ProfileAndLedCommitFrame(
                    block30, effect, speed, ledBrightness, ledPalette);
                data57 = new byte[57];
                Array.Copy(frame, 6, data57, 0, 57);
            }
            else
            {
                frame = CpiProto.ProfileCommitFrame(block30);
            }

            lock (_ioLock)
            {
                EnsureOpen();
                _dev.Write(frame);
                Thread.Sleep(70);
                if (switchCpi > 0)
                    _dev.Write(CpiProto.SwitchFrame(activeSlot, switchCpi));
                Thread.Sleep(120);
            }
            return data57;
        }

        private static void AttachCommittedLedContext(M42Snapshot snapshot, byte[] data57,
            int fallbackEffect, int fallbackSpeed, int fallbackBrightness, byte[] fallbackPalette)
        {
            if (snapshot == null) return;

            if (data57 != null && data57.Length == 57 &&
                data57[CpiProto.LedDataOffset] == CpiProto.ConfigMagic)
            {
                snapshot.ConfigData57 = (byte[])data57.Clone();
                snapshot.HasLed = true;
                snapshot.LedEffect = data57[CpiProto.LedDataOffset + 1];
                snapshot.LedSpeed = data57[CpiProto.LedDataOffset + 2];
                snapshot.LedBrightness = data57[CpiProto.LedDataOffset + 3];
                snapshot.LedPalette = new byte[CpiProto.LedPaletteLength];
                Array.Copy(data57, CpiProto.LedDataOffset + 6,
                    snapshot.LedPalette, 0, CpiProto.LedPaletteLength);
                return;
            }

            if (fallbackBrightness >= 0)
            {
                snapshot.HasLed = true;
                snapshot.LedEffect = fallbackEffect >= 0 ? fallbackEffect : 0;
                snapshot.LedSpeed = fallbackSpeed >= 0 ? fallbackSpeed : 0;
                snapshot.LedBrightness = fallbackBrightness;
                if (fallbackPalette != null && fallbackPalette.Length == CpiProto.LedPaletteLength)
                    snapshot.LedPalette = (byte[])fallbackPalette.Clone();
            }
        }

        public void ApplyLed(int effect, int speed, int brightness, int rgb)
        {
            byte[] pal = CpiProto.PaletteWithColor(CpiProto.FactoryPalette(), rgb);
            byte[] frame = CpiProto.LedSetFrame(effect, speed, brightness, pal);
            SendOnly(frame, 80);
            Emit("灯效 #" + effect + " 已应用。");
        }

        /// <summary>修改一个 5 字节键槽并写回 Flash 页 2。调用方负责持有完整 55 字节页镜像。</summary>
        public void WriteKeySlot(byte[] currentPayload, int slot, byte[] record)
        {
            if (slot < 0 || slot >= KeyMacroProto.SlotsPerFrame) throw new ArgumentOutOfRangeException("slot");
            if (record == null || record.Length != KeyMacroProto.SlotSize) throw new ArgumentException("键记录必须是 5 字节。");

            byte[] payload;
            if (currentPayload != null && currentPayload.Length == KeyMacroProto.PayloadLength)
                payload = (byte[])currentPayload.Clone();
            else
            {
                M42Snapshot s = ReadAll();
                if (!s.HasKeys) throw new InvalidOperationException("读不到键位页，已中止写入，避免用空表覆盖其它槽。");
                payload = s.KeyPayload;
            }

            // 读-改-写会保留其它槽；是否允许改灯效槽由 UI 明确提示，通信层不偷偷覆盖用户选择。
            Array.Copy(record, 0, payload, slot * KeyMacroProto.SlotSize, KeyMacroProto.SlotSize);

            lock (_ioLock)
            {
                EnsureOpen();
                _dev.Write(KeyMacroProto.WriteKeyPageFrame(payload));
                Thread.Sleep(180);
            }

            Emit("键位槽 " + slot + " 已写入。");
        }

        /// <summary>宏保存前的 SetCFG1 提交：CPI/传感器块 + 当前灯效结构，并设置固件当前方案号。</summary>
        public bool CommitConfig1ForMacro(byte[] config30, int effect, int speed, int brightness, byte[] palette)
        {
            if (config30 == null || config30.Length != CpiProto.ConfigBlockLength)
                throw new ArgumentException("缺少 30 字节 CPI/profile 块。");

            lock (_ioLock)
            {
                EnsureOpen();
                byte[] frame = CpiProto.ProfileAndLedCommitFrame(config30, effect, speed, brightness, palette);
                List<byte[]> reports = Request(frame, CpiProto.OpConfig, 700);
                Thread.Sleep(80);
                if (!ConfigBlockAck(reports, 1))
                {
                    Emit("A0 block1（SetCFG1）未收到确认。");
                    return false;
                }
            }

            Emit("SetCFG1 配置上下文已提交。");
            return true;
        }

        /// <summary>按读取到的原始 57 字节数据区提交 SetCFG1，避免用 A4 灯效状态误重建 A0 尾段。</summary>
        public bool CommitFullConfig1(byte[] data57)
        {
            if (data57 == null || data57.Length != 57)
                throw new ArgumentException("缺少 57 字节 SetCFG1 数据区。");

            lock (_ioLock)
            {
                EnsureOpen();
                List<byte[]> reports = Request(
                    CpiProto.ProfileAndLedCommitFrameFromData57(data57),
                    CpiProto.OpConfig,
                    700,
                    rs => ConfigBlockAck(rs, 1),
                    80);
                if (!ConfigBlockAck(reports, 1))
                {
                    Emit("A0 block1（SetCFG1）未收到确认。");
                    return false;
                }
            }

            Emit("SetCFG1 原始配置上下文已提交。");
            return true;
        }

        /// <summary>整页写入 11 个键槽（一帧 55 字节），等待 A0 block2 确认。</summary>
        public bool SaveKeyPage(byte[] payload55)
        {
            if (payload55 == null || payload55.Length != KeyMacroProto.PayloadLength)
                throw new ArgumentException("键位页必须是 55 字节。");

            lock (_ioLock)
            {
                EnsureOpen();
                List<byte[]> reports = Request(
                    KeyMacroProto.WriteKeyPageFrame(payload55),
                    CpiProto.OpConfig,
                    800,
                    rs => ConfigBlockAck(rs, 2),
                    120);
                if (!ConfigBlockAck(reports, 2))
                {
                    Emit("A0 block2（SetCFG2）未收到确认。");
                    return false;
                }
            }

            Emit("键位表已写入 Flash 页 2。");
            return true;
        }

        /// <summary>重建鼠标宏记录链。仅在本次会重传当前键位页引用的全部宏时调用。</summary>
        public bool ResetMacroStore()
        {
            lock (_ioLock)
            {
                EnsureOpen();
                List<byte[]> resetReports = Request(
                    KeyMacroProto.MacroResetFrame(),
                    0xAA,
                    700,
                    rs => MacroFrameSucceeded(rs, 0xAA, false),
                    150);
                if (!MacroFrameSucceeded(resetReports, 0xAA, false))
                {
                    Emit("AA 宏仓库初始化未确认。");
                    return false;
                }
            }

            Emit("鼠标宏记录链已初始化。");
            return true;
        }

        public bool UploadMacro(int id, byte[] hd)
        {
            if (hd == null || hd.Length == 0 || hd.Length > KeyMacroProto.MacroMaxHdLength)
                throw new ArgumentException("宏体长度必须为 1.." + KeyMacroProto.MacroMaxHdLength + " 字节。");

            int totalChunks = (hd.Length + KeyMacroProto.MacroChunkPayload - 1) /
                              KeyMacroProto.MacroChunkPayload;

            lock (_ioLock)
            {
                EnsureOpen();
                List<byte[]> mallocReports = Request(
                    KeyMacroProto.MacroAllocFrame(hd.Length),
                    0xA7,
                    500,
                    rs => MacroFrameSucceeded(rs, 0xA7),
                    100);
                if (!MacroFrameSucceeded(mallocReports, 0xA7))
                {
                    Emit("宏 #" + id + " 的 A7 宏槽申请被固件拒绝。");
                    return false;
                }

                int offset = 0;
                int block = 1;
                while (offset < hd.Length)
                {
                    int len = Math.Min(KeyMacroProto.MacroChunkPayload, hd.Length - offset);
                    bool lastChunk = offset + len >= hd.Length;
                    byte[] chunk = new byte[len];
                    Array.Copy(hd, offset, chunk, 0, len);

                    byte[] frame = KeyMacroProto.MacroDataFrame(block, totalChunks, chunk, len);
                    List<byte[]> dataReports = Request(
                        frame,
                        0xA8,
                        500,
                        rs => MacroFrameSucceeded(rs, 0xA8),
                        lastChunk ? 50 : 15);
                    if (!MacroFrameSucceeded(dataReports, 0xA8))
                    {
                        Emit("宏 #" + id + " 第 " + block + "/" + totalChunks + " 个 A8 数据块被固件拒绝。");
                        return false;
                    }

                    offset += len;
                    block++;
                }
            }

            Emit("宏 #" + id + " 已上传（" + hd.Length + " 字节，" + totalChunks + " 个 A8 数据块）。");
            return true;
        }

        /// <summary>
        /// 只改 profile 尾部报告率/LOD/角度/消抖/直线修正/平滑控制字段，其余 CPI、掩码等全部保留，
        /// 然后走与 CPI 相同的 A0 RAM 提交 + A2 当前挡应用路径。
        /// </summary>
        public M42Snapshot ApplyMouseParameters(byte[] originalBlock, int activeSlot, int switchCpi,
            int? reportCode, int? lodCode, int? debounceLevel,
            byte[] originalData57 = null, int ledEffect = -1, int ledSpeed = -1,
            int ledBrightness = -1, byte[] ledPalette = null,
            int? angleDeg = null, bool? lineCorrection = null, bool? rippleControl = null)
        {
            if (originalBlock == null || originalBlock.Length != CpiProto.ConfigBlockLength)
                throw new InvalidOperationException("缺少 30 字节原始 profile，拒绝写入传感器参数。");

            byte[] block = (byte[])originalBlock.Clone();
            block[0] = CpiProto.ConfigMagic;
            if (reportCode.HasValue) CpiProto.SetReportCode(block, reportCode.Value);
            if (lodCode.HasValue) CpiProto.SetLodCode(block, lodCode.Value);
            if (debounceLevel.HasValue) CpiProto.SetDebounceLevel(block, debounceLevel.Value);
            if (angleDeg.HasValue) CpiProto.SetAngleDeg(block, angleDeg.Value);
            if (lineCorrection.HasValue) CpiProto.SetLineCorrection(block, lineCorrection.Value);
            if (rippleControl.HasValue) CpiProto.SetRippleControl(block, rippleControl.Value);

            byte[] committedData57 = CommitProfileBlock(block, activeSlot, switchCpi,
                originalData57, ledEffect, ledSpeed, ledBrightness, ledPalette);
            Emit("传感器与按键参数已写入 RAM 并触发当前挡应用。");
            M42Snapshot snapshot = SnapshotFromConfigBlock(block, activeSlot);
            AttachCommittedLedContext(snapshot, committedData57,
                ledEffect, ledSpeed, ledBrightness, ledPalette);
            return snapshot;
        }

        /// <summary>
        /// A7/A8 处理完成后，固件状态帧为“操作码、01、状态”。USB 回显或失败帧的状态字节为 0，
        /// 不能只匹配操作码和 family，否则会把被丢弃的 A8 块误判为上传成功。
        /// </summary>
        private static bool MacroFrameSucceeded(List<byte[]> reports, byte op)
        {
            return MacroFrameSucceeded(reports, op, true);
        }

        private static bool MacroFrameSucceeded(List<byte[]> reports, byte op, bool expectFamilyOne)
        {
            if (reports == null) return false;
            foreach (byte[] r in reports)
            {
                if (r == null || r.Length < 4) continue;

                int i = r[0] == CpiProto.ReportId ? 1 : 0;
                if (i + 2 < r.Length &&
                    r[i] == op &&
                    (!expectFamilyOne || r[i + 1] == 0x01) &&
                    r[i + 2] == 0x01)
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>A0 写配置应答为 A0 01 02 &lt;块号&gt;。USB 回显也有同样头部，因此这里只做协议应答匹配。</summary>
        private static bool ConfigBlockAck(List<byte[]> reports, int block)
        {
            if (reports == null) return false;
            foreach (byte[] r in reports)
            {
                if (r == null || r.Length < 4) continue;

                int i = r[0] == CpiProto.ReportId ? 1 : 0;
                if (i + 3 < r.Length &&
                    r[i] == CpiProto.OpConfig &&
                    r[i + 1] == CpiProto.ConfigFamily &&
                    r[i + 2] == CpiProto.ConfigData &&
                    r[i + 3] == block)
                {
                    return true;
                }
            }
            return false;
        }

        public void Dispose()
        {
            Close();
        }
    }
}
