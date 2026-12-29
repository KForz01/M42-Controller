using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace M42Tool
{
    /// <summary>
    /// V2 风格宏列表里的一条原始事件。DelayBefore 是距上一条事件的毫秒间隔，
    /// 编码时会变成原厂事件流里的 0x01 延时操作码。
    /// </summary>
    public class MacroEventItem
    {
        // K=键盘，M=鼠标；Phase=down/up；Arg=HID 键名或 L/R/M。
        public string Device;
        public string Phase;
        public string Arg;
        public int DelayBefore;

        public MacroEventItem()
        {
            Device = "K";
            Phase = "down";
            Arg = "";
        }

        public MacroEventItem(string device, string phase, string arg, int delayBefore)
        {
            Device = device;
            Phase = phase;
            Arg = arg;
            DelayBefore = Math.Max(0, Math.Min(65535, delayBefore));
        }

        public string Display
        {
            get
            {
                if (Device == "D" || Phase == "delay")
                {
                    int manual;
                    int ms = int.TryParse(Arg, out manual) ? manual : DelayBefore;
                    return string.Format("{0,5} ms   延时", ms);
                }

                string action;
                if (Device == "M")
                {
                    string btn = Arg == "L" ? "左键" : (Arg == "R" ? "右键" : "中键");
                    action = (Phase == "down" ? "按下 " : "弹起 ") + btn;
                }
                else
                {
                    action = (Phase == "down" ? "按下 " : "弹起 ") + MacroFriendly.KeyName(Arg);
                }
                return DelayBefore > 0
                    ? string.Format("{0,5} ms   {1}", DelayBefore, action)
                    : "  立即   " + action;
            }
        }

        public string Serialize()
        {
            return string.Format("E={0}|{1}|{2}|{3}", Device, Phase, Arg, DelayBefore);
        }

        public static MacroEventItem Deserialize(string line)
        {
            if (!line.StartsWith("E=", StringComparison.OrdinalIgnoreCase)) return null;
            string[] p = line.Substring(2).Split('|');
            if (p.Length < 4) return null;
            int d;
            int.TryParse(p[3], out d);
            return new MacroEventItem(p[0], p[1], p[2], d);
        }
    }

    /// <summary>一个本地宏库条目。文件是简单 UTF-8 文本，方便备份和手工编辑。</summary>
    public class MacroDocument
    {
        // 设备宏 ID（A7/A8 与 F0 键记录使用）。0 表示旧文件尚未分配，加载后统一分配并回写。
        public int Id;
        public string Name = "新宏";
        public bool AutoDelay = true;

        // count=指定次数；release=循环直到按键松开；again=循环直到再次按下。
        // 后两种是触发层语义；在未抓到对应 F1/F3 键槽参数前，只保存 UI 状态，不伪造固件循环码。
        public string Trigger = "count";
        public int Count = 1;
        public List<MacroEventItem> Events = new List<MacroEventItem>();

        public static MacroDocument Load(string path)
        {
            MacroDocument doc = new MacroDocument();
            doc.Name = Path.GetFileNameWithoutExtension(path);
            string[] lines = File.ReadAllLines(path, Encoding.UTF8);
            foreach (string raw in lines)
            {
                string line = raw == null ? "" : raw.Trim();
                if (line.Length == 0 || line.StartsWith("#")) continue;

                if (line.StartsWith("Id=", StringComparison.OrdinalIgnoreCase))
                {
                    int id;
                    if (int.TryParse(line.Substring(3), out id)) doc.Id = Math.Max(1, Math.Min(254, id));
                }
                else if (line.StartsWith("Name=", StringComparison.OrdinalIgnoreCase))
                    doc.Name = line.Substring(5);
                else if (line.StartsWith("AutoDelay=", StringComparison.OrdinalIgnoreCase))
                    doc.AutoDelay = line.Substring(10) == "1";
                else if (line.StartsWith("Trigger=", StringComparison.OrdinalIgnoreCase))
                    doc.Trigger = line.Substring(8).ToLowerInvariant();
                else if (line.StartsWith("Count=", StringComparison.OrdinalIgnoreCase))
                {
                    int n;
                    if (int.TryParse(line.Substring(6), out n)) doc.Count = Math.Max(1, Math.Min(65535, n));
                }
                else
                {
                    MacroEventItem ev = MacroEventItem.Deserialize(line);
                    if (ev != null) doc.Events.Add(ev);
                }
            }
            if (doc.Trigger != "count" && doc.Trigger != "release" && doc.Trigger != "again")
                doc.Trigger = "count";
            return doc;
        }

        public void Save(string path)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("# M42 Controller V2.3.4 macro library");
            sb.AppendLine("Id=" + Id);
            sb.AppendLine("Name=" + Name);
            sb.AppendLine("AutoDelay=" + (AutoDelay ? "1" : "0"));
            sb.AppendLine("Trigger=" + Trigger);
            sb.AppendLine("Count=" + Count);
            foreach (MacroEventItem ev in Events)
                sb.AppendLine(ev.Serialize());
            File.WriteAllText(path, sb.ToString(), new UTF8Encoding(true));
        }

        /// <summary>
        /// 真机标定：界面填写的是期望保持时间。实测下发 38ms 时，鼠标端约为 50ms，
        /// 即鼠标按下到弹起链路存在约 12ms 的固定开销。只补偿匹配的鼠标 down→up
        /// 保持延时；动作之间的间隔延时不扣减。
        /// </summary>
        public const int MeasuredMouseHoldOverheadMs = 12;

        public static int CompensateMouseHoldDelay(int requestedMs)
        {
            if (requestedMs <= 0) return 0;
            int wireMs = requestedMs - MeasuredMouseHoldOverheadMs;
            return Math.Max(1, Math.Min(65535, wireMs));
        }

        /// <summary>
        /// 转成 KeyMacroProto 能解析的脚本。指定次数在编码期 repeat 展开；
        /// 松开/再按模式当前只展开一次动作流，避免把未验证的触发状态机写成设备循环。
        /// </summary>
        public string ToScript()
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("# " + Name);
            bool wrap = Trigger == "count" && Count > 1;
            if (wrap) sb.AppendLine("repeat " + Math.Min(999, Count));

            MacroEventItem lastAction = null;
            int pendingDelayMs = 0;
            bool hasExplicitDelay = false;

            foreach (MacroEventItem ev in Events)
            {
                if (ev.Device == "D" || ev.Phase == "delay")
                {
                    int manual;
                    if (!int.TryParse(ev.Arg, out manual)) manual = ev.DelayBefore;
                    if (manual > 0)
                    {
                        pendingDelayMs += Math.Max(0, Math.Min(65535, manual));
                        hasExplicitDelay = true;
                    }
                    continue;
                }

                if (ev.DelayBefore > 0)
                {
                    pendingDelayMs += Math.Max(0, Math.Min(65535, ev.DelayBefore));
                    hasExplicitDelay = true;
                }

                bool matchedRelease =
                    ev.Phase == "up" &&
                    lastAction != null && lastAction.Phase == "down" &&
                    string.Equals(lastAction.Device, ev.Device, StringComparison.OrdinalIgnoreCase) &&
                    string.Equals(lastAction.Arg, ev.Arg, StringComparison.OrdinalIgnoreCase);

                int wireDelayMs = Math.Min(65535, pendingDelayMs);

                if (matchedRelease)
                {
                    bool mouseHold = string.Equals(ev.Device, "M", StringComparison.OrdinalIgnoreCase);
                    if (wireDelayMs > 0)
                    {
                        if (mouseHold)
                            wireDelayMs = CompensateMouseHoldDelay(wireDelayMs);
                    }
                    else if (!hasExplicitDelay)
                    {
                        // 录制文件可能保存成 0ms；直接发裸 down/up 会让固件把它当成无效/过快动作流。
                        // 该值是设备线协议兜底值，不是用户填写的目标保持时间，因此不再扣标定开销。
                        wireDelayMs = 40;
                    }
                }

                if (wireDelayMs > 0)
                    sb.AppendLine("delay " + wireDelayMs);

                sb.AppendLine((ev.Phase == "up" ? "up " : "down ") + ev.Arg);
                lastAction = ev;
                pendingDelayMs = 0;
                hasExplicitDelay = false;
            }
            if (wrap) sb.AppendLine("end");
            return sb.ToString();
        }
    }

    internal static class MacroFriendly
    {
        public static string KeyName(string arg)
        {
            if (string.IsNullOrEmpty(arg)) return "?";
            switch (arg.ToUpperInvariant())
            {
                case "L": return "鼠标左键";
                case "R": return "鼠标右键";
                case "M": return "鼠标中键";
                case "CTRL": return "Ctrl";
                case "SHIFT": return "Shift";
                case "ALT": return "Alt";
                case "WIN": return "Win";
                case "ENTER": return "回车";
                case "ESC": return "Esc";
                case "SPACE": return "空格";
                case "TAB": return "Tab";
                case "BACKSPACE": return "退格";
                default: return arg;
            }
        }

        public static string VirtualKeyToHidName(int vk)
        {
            // 鼠标 VK 由录制器单独处理。
            if (vk == 1 || vk == 2 || vk == 4 || vk == 5 || vk == 6) return null;

            Keys k = (Keys)vk;
            switch (k)
            {
                case Keys.LControlKey:
                case Keys.RControlKey:
                case Keys.Control: return "CTRL";
                case Keys.LShiftKey:
                case Keys.RShiftKey:
                case Keys.Shift: return "SHIFT";
                case Keys.LMenu:
                case Keys.RMenu:
                case Keys.Menu: return "ALT";
                case Keys.LWin:
                case Keys.RWin: return "WIN";
                case Keys.Return: return "ENTER";
                case Keys.Escape: return "ESC";
                case Keys.Space: return "SPACE";
                case Keys.Back: return "BACKSPACE";
                case Keys.Tab: return "TAB";
                default:
                    break;
            }

            string s = k.ToString();
            if (s.Length == 2 && s[0] == 'D' && s[1] >= '0' && s[1] <= '9')
                return s.Substring(1);
            if (s.Length >= 2 && s[0] == 'O')
                return null; // OEM 标点随键盘布局变化，未在当前 HID 名称表中完整映射时不猜。
            if (HidUsage.FromName(s) != 0) return s;
            return null;
        }
    }

    /// <summary>
    /// 轻量全局状态轮询录制器。不安装全局钩子，避免被杀软/驱动层拦截；
    /// 10ms 轮询 GetAsyncKeyState 对点击和普通按键足够，极快连点可能合并。
    /// </summary>
    public class MacroRecorder : IDisposable
    {
        [DllImport("user32.dll")]
        private static extern short GetAsyncKeyState(int vKey);

        private readonly Timer _timer;
        private readonly HashSet<int> _down = new HashSet<int>();
        private readonly Stopwatch _clock = new Stopwatch();
        private long _lastMs;
        private bool _running;
        private bool _suppressLeftClick;

        public event Action<MacroEventItem> EventRecorded;
        public event EventHandler StateChanged;

        public bool IsRunning { get { return _running; } }

        public MacroRecorder()
        {
            _timer = new Timer();
            _timer.Interval = 10;
            _timer.Tick += Poll;
        }

        /// <summary>
        /// 忽略接下来这一次左键按下/弹起，用于录制过程中点击“停止录制宏”时
        /// 不把停止按钮本身的点击写成宏事件。键盘和其他按键不受影响。
        /// </summary>
        public void SuppressLeftClick()
        {
            _suppressLeftClick = true;
        }

        public void Start()
        {
            if (_running) return;
            _down.Clear();
            _suppressLeftClick = false;
            _running = true;
            _lastMs = 0;
            _clock.Restart();
            _timer.Start();
            if (StateChanged != null) StateChanged(this, EventArgs.Empty);
        }

        public void Stop()
        {
            if (!_running) return;
            _running = false;
            _suppressLeftClick = false;
            _timer.Stop();
            _clock.Stop();
            _down.Clear();
            if (StateChanged != null) StateChanged(this, EventArgs.Empty);
        }

        private void Poll(object sender, EventArgs e)
        {
            long now = _clock.ElapsedMilliseconds;

            // 只轮询鼠标三键和标准键盘 VK 区间。
            for (int vk = 1; vk <= 254; vk++)
            {
                if (vk == 3 || vk == 5 || vk == 6) continue; // 取消键和 X1/X2，当前设备事件未验证。
                bool pressed = (GetAsyncKeyState(vk) & 0x8000) != 0;

                // 停止录制按钮本身的那一次左键点击不写入宏。
                if (vk == 1 && _suppressLeftClick)
                {
                    if (pressed) _down.Add(vk);
                    else { _down.Remove(vk); _suppressLeftClick = false; }
                    continue;
                }

                bool was = _down.Contains(vk);
                if (pressed == was) continue;

                if (pressed) _down.Add(vk);
                else _down.Remove(vk);

                int delay = _lastMs == 0 ? 0 : (int)Math.Max(0, Math.Min(65535, now - _lastMs));
                _lastMs = now;

                MacroEventItem item = BuildEvent(vk, pressed ? "down" : "up", delay);
                if (item != null && EventRecorded != null)
                    EventRecorded(item);
            }
        }

        private static MacroEventItem BuildEvent(int vk, string phase, int delay)
        {
            if (vk == 1 || vk == 2 || vk == 4)
            {
                string btn = vk == 1 ? "L" : (vk == 2 ? "R" : "M");
                return new MacroEventItem("M", phase, btn, delay);
            }

            string name = MacroFriendly.VirtualKeyToHidName(vk);
            if (string.IsNullOrEmpty(name)) return null;
            return new MacroEventItem("K", phase, name, delay);
        }

        public void Dispose()
        {
            Stop();
            _timer.Dispose();
        }
    }
}
