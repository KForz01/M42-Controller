using System;
using System.Collections.Generic;
using System.Text;

namespace M42Tool
{
    /// <summary>
    /// 键位表 Flash 页 2（协议块号 2）与设备宏（A7/A8）协议。
    /// 这些帧形状来自前几轮对 OemDrv / 固件反汇编和真机回读，V2.1.1 不再经过 OemDrv。
    /// </summary>
    public static class KeyMacroProto
    {
        public const int SlotSize = 5;
        public const int SlotsPerFrame = 11;
        public const int PayloadLength = SlotSize * SlotsPerFrame; // 55
        public const int LedSlot = 9;

        public const byte TypeKeyboard = 0xFC;
        public const byte TypeLed = 0xC8;
        public const byte TypeMacro = 0xF0;

        public const byte MouseLeft = 0xB0;
        public const byte MouseRight = 0xB1;
        public const byte MouseMiddle = 0xB2;
        public const byte MouseBack = 0xB3;
        public const byte MouseForward = 0xB4;
        public const byte MouseWheelUp = 0xB5;
        public const byte MouseWheelDown = 0xB6;

        public static readonly byte[] LedRecord = new byte[] { 0xC8, 0x02, 0x00, 0x00, 0x00 };

        public static readonly string[] SlotNames = new string[]
        {
            "左键", "右键", "中键", "后退侧键", "前进侧键", "滚轮上", "滚轮下",
            "保留槽 7", "保留槽 8", "灯效键", "保留槽 10"
        };

        public static byte[] ReadFrame()
        {
            // A0 读：设备会依次推块 1（CPI/灯效 profile）和块 2（键位表）。
            byte[] f = new byte[CpiProto.ReportLength];
            f[0] = CpiProto.ReportId;
            f[1] = CpiProto.OpConfig;
            f[2] = CpiProto.ConfigFamily;
            f[3] = 0x01;
            return f;
        }

        public static byte[] WriteKeyPageFrame(byte[] payload55)
        {
            byte[] f = new byte[CpiProto.ReportLength];
            f[0] = CpiProto.ReportId;
            f[1] = CpiProto.OpConfig;
            f[2] = CpiProto.ConfigFamily;
            f[3] = CpiProto.ConfigData;
            f[4] = 0x02;                         // 块 2 = 键位表
            f[5] = 0x02;                         // 总块数必须 >= 块号
            f[6] = CpiProto.ConfigMagic;         // A5
            if (payload55 != null)
                Array.Copy(payload55, 0, f, 7, Math.Min(PayloadLength, payload55.Length));
            return f;
        }

        public static bool TryParseKeyPage(byte[] report, out byte[] payload)
        {
            payload = null;
            if (report == null || report.Length < 7 + PayloadLength) return false;
            if (report[0] != CpiProto.ReportId || report[1] != CpiProto.OpConfig) return false;
            if (report[4] != 0x02 || report[6] != CpiProto.ConfigMagic) return false;
            payload = new byte[PayloadLength];
            Array.Copy(report, 7, payload, 0, PayloadLength);
            return true;
        }

        public static int SlotOfMouseCode(string code)
        {
            if (string.IsNullOrEmpty(code)) return -1;
            switch (code.Trim().ToUpperInvariant())
            {
                case "MOUSE_L": return 0;
                case "MOUSE_R": return 1;
                case "MOUSE_M": return 2;
                case "MOUSE_X1": return 3;
                case "MOUSE_X2": return 4;
                case "MOUSE_WU": return 5;
                case "MOUSE_WD": return 6;
                case "LED": return LedSlot;
            }
            return -1;
        }

        public static byte MouseTypeOf(string code)
        {
            int slot = SlotOfMouseCode(code);
            if (slot < 0 || slot == LedSlot) return 0;
            return (byte)(MouseLeft + slot);
        }

        public static string DescribeRecord(byte[] p, int offset)
        {
            if (p == null || offset + SlotSize > p.Length) return "";
            bool allZero = true;
            for (int i = 0; i < SlotSize; i++) if (p[offset + i] != 0) allZero = false;
            if (allZero) return "原厂默认";

            byte t = p[offset];
            if (t >= MouseLeft && t <= MouseWheelDown)
            {
                int idx = t - MouseLeft;
                return idx < SlotNames.Length ? SlotNames[idx] : ("鼠标键 0x" + t.ToString("X2"));
            }
            if (t == TypeLed) return "灯效切换";
            if (t == TypeMacro) return "宏 #" + p[offset + 1];
            if (t == TypeKeyboard)
            {
                StringBuilder sb = new StringBuilder();
                byte mods = p[offset + 1];
                if ((mods & 0x01) != 0) sb.Append("Ctrl+");
                if ((mods & 0x02) != 0) sb.Append("Shift+");
                if ((mods & 0x04) != 0) sb.Append("Alt+");
                if ((mods & 0x08) != 0) sb.Append("Win+");
                for (int i = 0; i < 3; i++)
                {
                    byte u = p[offset + 2 + i];
                    if (u == 0) continue;
                    sb.Append(HidUsage.Name(u));
                }
                return "键盘 " + sb.ToString().TrimEnd('+');
            }
            return "原始 " + HidDevice.ToHex(new byte[]
            {
                p[offset], p[offset+1], p[offset+2], p[offset+3], p[offset+4]
            });
        }

        public static byte[] MouseRecord(string code)
        {
            byte t = MouseTypeOf(code);
            if (t == 0) return null;
            return new byte[] { t, 0, 0, 0, 0 };
        }

        public static byte[] KeyboardRecord(string spec, out string error)
        {
            error = "";
            if (string.IsNullOrWhiteSpace(spec)) { error = "空按键"; return null; }

            byte mods = 0;
            string key = spec.Trim().ToUpperInvariant();
            string[] parts = key.Split('+');
            if (parts.Length > 1)
            {
                key = parts[parts.Length - 1].Trim();
                for (int i = 0; i < parts.Length - 1; i++)
                {
                    string m = parts[i].Trim();
                    if (m == "CTRL" || m == "CONTROL") mods |= 0x01;
                    else if (m == "SHIFT") mods |= 0x02;
                    else if (m == "ALT") mods |= 0x04;
                    else if (m == "WIN" || m == "GUI") mods |= 0x08;
                    else { error = "不支持的修饰键：" + m; return null; }
                }
            }

            byte usage = HidUsage.FromName(key);
            if (usage == 0) { error = "不认识的键：" + key; return null; }
            return new byte[] { TypeKeyboard, mods, usage, 0, 0 };
        }

        // ---------------- 设备宏 ----------------

        /// <summary>
        /// A7 申请宏存储空间。Frida 抓 OemDrv 实测 38 字节宏体发送的是
        /// 04 A7 01 00 2B：report[3..4] 为大端“5 字节目录头 + 宏体长度”。
        /// 宏 ID 不由请求帧指定，固件在应答 report[3] 中返回顺序槽号（首个为 1）。
        /// </summary>
        public static byte[] MacroAllocFrame(int macroDataLength)
        {
            int totalLength = macroDataLength + 5;
            byte[] f = new byte[CpiProto.ReportLength];
            f[0] = CpiProto.ReportId;
            f[1] = 0xA7;
            f[2] = 0x01;
            f[3] = (byte)((totalLength >> 8) & 0xFF);
            f[4] = (byte)(totalLength & 0xFF);
            return f;
        }

        /// <summary>
        /// 原厂保存宏前的宏仓库初始化帧：04 AA 00 00 ...（Frida 直接拦截 WriteFile 实测）。
        /// 必须在 A7/A8 之前发送；AA 的 0 号子命令会重建宏记录链，随后由本次引用的宏全部重传。
        /// 注意：04 AA 00 01 00 是设备应答，不是主机请求。
        /// </summary>
        public static byte[] MacroResetFrame()
        {
            byte[] f = new byte[CpiProto.ReportLength];
            f[0] = CpiProto.ReportId;
            f[1] = 0xAA;
            f[2] = 0x00;
            return f;
        }

        public const int MacroChunkPayload = 57;
        public const int MacroMaxHdLength = 0x3FF; // 原厂编码缓冲 nSize 上限（含 31 字节头）

        public static byte[] MacroDataFrame(byte[] data)
        {
            return MacroDataFrame(1, 1, data, data == null ? 0 : data.Length);
        }

        /// <summary>
        /// A8 数据帧。固件 A8 处理函数（0x0AB70）按“当前块号 / 总块数 / 本块长度”校验：
        /// report[4]=block（从 1 开始），report[5]=total，report[6]=length，数据从 report[7] 开始。
        /// 宏 ID 由前一帧 A7 选择，不能填进 A8 的块号字段。
        /// </summary>
        public static byte[] MacroDataFrame(int block, int totalBlocks, byte[] chunk, int chunkLength)
        {
            byte[] f = new byte[CpiProto.ReportLength];
            f[0] = CpiProto.ReportId;
            f[1] = 0xA8;
            f[2] = 0x01;
            f[3] = 0x00;
            f[4] = (byte)(block & 0xFF);
            f[5] = (byte)(totalBlocks & 0xFF);
            f[6] = (byte)(chunkLength & 0xFF);
            if (chunk != null && chunkLength > 0)
                Array.Copy(chunk, 0, f, 7, Math.Min(chunkLength, MacroChunkPayload));
            return f;
        }

        public static byte[] MacroKeyRecord(int id)
        {
            return new byte[] { TypeMacro, (byte)(id & 0xFF), 0, 0, 0 };
        }

        public static byte[] EncodeSimpleClickMacro(int mouseButton, int holdMs)
        {
            // 31 字节头 + 按下/延时/抬起。延时编码：01 hi lo。
            if (mouseButton < 1 || mouseButton > 3) mouseButton = 1;
            holdMs = Math.Max(1, Math.Min(65535, holdMs));
            List<byte> b = new List<byte>(38);
            b.Add(0x01);
            for (int i = 1; i < 31; i++) b.Add(0x00);
            b.Add(0x04); b.Add((byte)mouseButton);
            b.Add(0x01); b.Add((byte)((holdMs >> 8) & 0xFF)); b.Add((byte)(holdMs & 0xFF));
            b.Add(0x05); b.Add((byte)mouseButton);
            return b.ToArray();
        }

        // ---------------- 文本宏脚本 ----------------
        //
        // 支持的行（不区分大小写，# 或 // 开头为注释）：
        //   delay 50
        //   click L [按住ms]
        //   down L / up L
        //   key CTRL+S
        //   down SHIFT / up CTRL
        //   repeat N ... end
        //
        // 这里的循环是在主机编码期展开成设备事件流（固件 HdData 本身没有在已逆向的
        // A7/A8 编码器里发现循环操作码）。“按住循环 / 松开停止 / 再按停止”属于触发层
        // 状态机，不能伪装成一次性下载的设备脚本。

        private sealed class MacroIrLine
        {
            public string Code;
            public string Arg;
            public int HoldMs = 40;
        }

        public static byte[] EncodeScript(string script, int globalRepeat, out string error)
        {
            error = "";
            if (string.IsNullOrWhiteSpace(script))
            {
                error = "宏为空，请添加事件。";
                return null;
            }
            if (globalRepeat < 1 || globalRepeat > 999)
            {
                error = "整套循环次数需在 1..999 之间。";
                return null;
            }

            string[] rawLines = script.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
            int pos = 0;
            List<MacroIrLine> ir = ParseBlock(rawLines, ref pos, 0, out error);
            if (ir == null) return null;
            if (pos < rawLines.Length)
            {
                error = "第 " + (pos + 1) + " 行有多余的 end。";
                return null;
            }

            List<MacroIrLine> expanded = new List<MacroIrLine>(ir.Count * globalRepeat);
            for (int r = 0; r < globalRepeat; r++)
            {
                foreach (MacroIrLine line in ir) expanded.Add(line);
            }
            if (expanded.Count == 0)
            {
                error = "宏没有可用事件，请检查设置。";
                return null;
            }

            List<byte> events = new List<byte>(128);
            foreach (MacroIrLine line in expanded)
            {
                if (line.Code == "delay")
                {
                    int d;
                    if (!int.TryParse(line.Arg, out d))
                    {
                        error = "延时必须是整数：" + line.Arg;
                        return null;
                    }

                    // 固件延时操作码跟在前一个动作之后（原厂样本：04 01 01 00 32 05 01）。
                    // 宏开头没有可挂载的前序动作，保留该延时没有已验证语义，直接忽略。
                    if (events.Count > 0) AddDelay(events, d);
                    continue;
                }

                List<byte> one = EncodeAction(line, 0, out error);
                if (one == null) return null;
                events.AddRange(one);
            }

            if (events.Count == 0)
            {
                error = "宏没有可用事件，请检查设置。";
                return null;
            }

            byte[] hd = new byte[31 + events.Count];
            hd[0] = 0x01;
            events.CopyTo(hd, 31);
            if (hd.Length > MacroMaxHdLength)
            {
                error = "内容过长，请减少动作或循环次数。";
                return null;
            }
            return hd;
        }

        private static List<MacroIrLine> ParseBlock(string[] lines, ref int pos, int depth, out string error)
        {
            error = "";
            List<MacroIrLine> result = new List<MacroIrLine>();
            if (depth > 16)
            {
                error = "repeat 嵌套最多 16 层。";
                return null;
            }

            while (pos < lines.Length)
            {
                int lineNo = pos + 1;
                string text = lines[pos] == null ? "" : lines[pos].Trim();
                pos++;

                if (text.Length == 0 || text.StartsWith("#") || text.StartsWith("//")) continue;

                string[] parts = Tokenize(text);
                string cmd = parts[0].ToLowerInvariant();

                if (cmd == "end")
                {
                    if (depth == 0)
                    {
                        error = "第 " + lineNo + " 行的 end 没有对应的 repeat。";
                        return null;
                    }
                    return result;
                }

                if (cmd == "repeat" || cmd == "loop")
                {
                    int count;
                    if (parts.Length < 2 || !int.TryParse(parts[1], out count) || count < 1 || count > 999)
                    {
                        error = "第 " + lineNo + " 行 repeat 后需要 1..999 的次数。";
                        return null;
                    }
                    List<MacroIrLine> body = ParseBlock(lines, ref pos, depth + 1, out error);
                    if (body == null) return null;
                    for (int i = 0; i < count; i++)
                        foreach (MacroIrLine x in body) result.Add(x);
                    continue;
                }

                MacroIrLine ir = new MacroIrLine();
                ir.Code = cmd;
                ir.Arg = parts.Length > 1 ? parts[1] : "";
                if ((cmd == "click" || cmd == "tap") && parts.Length > 2)
                {
                    int hold;
                    if (!int.TryParse(parts[2], out hold) || hold < 1 || hold > 65535)
                    {
                        error = "第 " + lineNo + " 行按住毫秒需为 1..65535。";
                        return null;
                    }
                    ir.HoldMs = hold;
                }
                result.Add(ir);
            }

            if (depth > 0)
            {
                error = "缺少与 repeat 对应的 end。";
                return null;
            }
            return result;
        }

        private static string[] Tokenize(string text)
        {
            List<string> tokens = new List<string>();
            StringBuilder cur = new StringBuilder();
            bool quote = false;
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (c == '"') { quote = !quote; continue; }
                if (!quote && char.IsWhiteSpace(c))
                {
                    if (cur.Length > 0) { tokens.Add(cur.ToString()); cur.Length = 0; }
                }
                else cur.Append(c);
            }
            if (cur.Length > 0) tokens.Add(cur.ToString());
            return tokens.ToArray();
        }

        private static List<byte> EncodeAction(MacroIrLine line, int delayBefore, out string error)
        {
            error = "";
            List<byte> bytes = new List<byte>(16);
            switch (line.Code)
            {
                case "delay":
                    // 连续 delay 已在调用前合并；走到这里说明它是首行，作为前置延时挂到当前动作。
                    int d0;
                    if (!int.TryParse(line.Arg, out d0))
                    {
                        error = "延时必须是整数：" + line.Arg;
                        return null;
                    }
                    delayBefore += Math.Max(0, Math.Min(65535, d0));
                    break;

                case "click":
                case "tap":
                {
                    int btn = MouseMacroButton(line.Arg);
                    if (btn == 0)
                    {
                        error = "鼠标按键只支持 L/R/M：" + line.Arg;
                        return null;
                    }
                    AddEventWithDelay(bytes, 0x04, (byte)btn, delayBefore);
                    AddEventWithDelay(bytes, 0x05, (byte)btn, line.HoldMs);
                    break;
                }

                case "down":
                case "up":
                {
                    byte code = (byte)(line.Code == "down" ? 0x02 : 0x03);
                    if (IsMouseButtonArg(line.Arg))
                    {
                        int btn = MouseMacroButton(line.Arg);
                        if (btn == 0)
                        {
                            error = "鼠标按键无法识别：" + line.Arg;
                            return null;
                        }
                        code = (byte)(line.Code == "down" ? 0x04 : 0x05);
                        AddEventWithDelay(bytes, code, (byte)btn, delayBefore);
                    }
                    else
                    {
                        List<byte> usages = KeyboardUsages(line.Arg, out error);
                        if (usages == null) return null;
                        for (int i = 0; i < usages.Count; i++)
                        {
                            int d = (i == 0) ? delayBefore : 0;
                            AddEventWithDelay(bytes, code, usages[i], d);
                        }
                    }
                    break;
                }

                case "key":
                case "press":
                {
                    List<byte> usages = KeyboardUsages(line.Arg, out error);
                    if (usages == null) return null;
                    for (int i = 0; i < usages.Count; i++)
                        AddEventWithDelay(bytes, 0x02, usages[i], i == 0 ? delayBefore : 0);
                    AddDelay(bytes, 40);
                    for (int i = usages.Count - 1; i >= 0; i--)
                        AddEventWithDelay(bytes, 0x03, usages[i], 0);
                    break;
                }

                default:
                    error = "不支持的宏指令：" + line.Code + "。支持 delay/click/down/up/key/repeat。";
                    return null;
            }
            return bytes;
        }

        private static void AddEventWithDelay(List<byte> buf, byte action, byte arg, int delayMs)
        {
            buf.Add(action);
            buf.Add(arg);
            AddDelay(buf, delayMs);
        }

        private static void AddDelay(List<byte> buf, int delayMs)
        {
            if (delayMs <= 0) return;
            delayMs = Math.Min(65535, delayMs);
            buf.Add(0x01);
            buf.Add((byte)((delayMs >> 8) & 0xFF));
            buf.Add((byte)(delayMs & 0xFF));
        }

        private static bool IsMouseButtonArg(string arg)
        {
            string a = (arg ?? "").Trim().ToUpperInvariant();
            return a == "L" || a == "R" || a == "M" ||
                   a == "MOUSE_L" || a == "MOUSE_R" || a == "MOUSE_M" ||
                   a == "LEFT" || a == "RIGHT" || a == "MIDDLE";
        }

        private static int MouseMacroButton(string arg)
        {
            string a = (arg ?? "").Trim().ToUpperInvariant();
            if (a == "L" || a == "MOUSE_L" || a == "LEFT" || a == "1") return 1;
            if (a == "R" || a == "MOUSE_R" || a == "RIGHT" || a == "2") return 2;
            if (a == "M" || a == "MOUSE_M" || a == "MIDDLE" || a == "3") return 3;
            return 0;
        }

        private static List<byte> KeyboardUsages(string spec, out string error)
        {
            error = "";
            if (string.IsNullOrWhiteSpace(spec))
            {
                error = "缺少按键名。";
                return null;
            }

            List<byte> result = new List<byte>();
            string[] parts = spec.Trim().ToUpperInvariant().Split('+');
            for (int i = 0; i < parts.Length; i++)
            {
                string p = parts[i].Trim();
                byte usage;
                switch (p)
                {
                    case "CTRL":
                    case "CONTROL":
                    case "LCTRL": usage = 0xE0; break;
                    case "SHIFT":
                    case "LSHIFT": usage = 0xE1; break;
                    case "ALT":
                    case "LALT": usage = 0xE2; break;
                    case "WIN":
                    case "GUI":
                    case "META": usage = 0xE3; break;
                    default:
                        usage = HidUsage.FromName(p);
                        break;
                }
                if (usage == 0)
                {
                    error = "不认识的按键：" + p;
                    return null;
                }
                result.Add(usage);
            }
            return result;
        }
    }

    /// <summary>USB HID Keyboard/Keypad page (0x07) 常用键码。</summary>
    public static class HidUsage
    {
        private static readonly Dictionary<string, byte> Map = Build();

        private static Dictionary<string, byte> Build()
        {
            Dictionary<string, byte> d = new Dictionary<string, byte>();
            for (int i = 0; i < 26; i++) d[((char)('A' + i)).ToString()] = (byte)(0x04 + i);
            string digits = "1234567890";
            byte[] digitCodes = { 0x1E, 0x1F, 0x20, 0x21, 0x22, 0x23, 0x24, 0x25, 0x26, 0x27 };
            for (int i = 0; i < 10; i++) d[digits[i].ToString()] = digitCodes[i];
            d["ENTER"] = 0x28; d["RETURN"] = 0x28;
            d["ESC"] = 0x29; d["ESCAPE"] = 0x29;
            d["BACKSPACE"] = 0x2A; d["TAB"] = 0x2B; d["SPACE"] = 0x2C;
            d["MINUS"] = 0x2D; d["EQUAL"] = 0x2E;
            d["LBRACKET"] = 0x2F; d["RBRACKET"] = 0x30; d["BACKSLASH"] = 0x31;
            d["SEMICOLON"] = 0x33; d["QUOTE"] = 0x34; d["GRAVE"] = 0x35;
            d["COMMA"] = 0x36; d["PERIOD"] = 0x37; d["SLASH"] = 0x38;
            d["CAPSLOCK"] = 0x39;
            for (int i = 1; i <= 12; i++) d["F" + i] = (byte)(0x3A + i - 1);
            d["PRINTSCREEN"] = 0x46; d["SCROLLLOCK"] = 0x47; d["PAUSE"] = 0x48;
            d["INSERT"] = 0x49; d["HOME"] = 0x4A; d["PAGEUP"] = 0x4B;
            d["DELETE"] = 0x4C; d["END"] = 0x4D; d["PAGEDOWN"] = 0x4E;
            d["RIGHT"] = 0x4F; d["LEFT"] = 0x50; d["DOWN"] = 0x51; d["UP"] = 0x52;
            return d;
        }

        public static byte FromName(string name)
        {
            if (string.IsNullOrEmpty(name)) return 0;
            byte u;
            return Map.TryGetValue(name.Trim().ToUpperInvariant(), out u) ? u : (byte)0;
        }

        public static string Name(byte usage)
        {
            foreach (KeyValuePair<string, byte> kv in Map)
                if (kv.Value == usage) return kv.Key;
            return "0x" + usage.ToString("X2");
        }
    }
}
