using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using Microsoft.Win32;

namespace M42Tool
{
    public sealed class AppSettings
    {
        public bool ReadOnStart = true;
        public bool MinimizeToTray = true;
        public string Theme = "frost";
        public int SlotBright = 100;
        public int[] SlotColors = DefaultSlotColors();

        private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string RunValue = "M42ControllerV225";

        public static int[] DefaultSlotColors()
        {
            // 与 FirmwareV2\ER_IROM1 偏移 0xF428 的 8 组 RGB 一致。
            return new[]
            {
                0xFA0000, // 红
                0xECCD00, // 黄
                0xFA6400, // 橙
                0x0000FA, // 蓝
                0xFA00FA, // 紫
                0x00FAFA, // 青
                0x00FA00, // 绿
                0xFAFAFA  // 白
            };
        }

        public static int ClampBright(int value)
        {
            return Math.Max(10, Math.Min(100, value));
        }

        public static int ScaleColor(int rgb, int percent)
        {
            percent = ClampBright(percent);
            int r = ScaleChannel((rgb >> 16) & 0xFF, percent);
            int g = ScaleChannel((rgb >> 8) & 0xFF, percent);
            int b = ScaleChannel(rgb & 0xFF, percent);
            return (r << 16) | (g << 8) | b;
        }

        private static int ScaleChannel(int channel, int percent)
        {
            // 固件单通道上限为 0xFA；先在 UI 原色上缩放，再压到 250，避免 0xFF 占空比异常。
            int v = (int)Math.Round(channel * percent / 100.0);
            return Math.Max(0, Math.Min(CpiColorFirmware.ChannelMax, v));
        }

        public static string SettingsPath
        {
            get { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "settings.ini"); }
        }

        public static AppSettings Load()
        {
            AppSettings s = new AppSettings();
            try
            {
                if (File.Exists(SettingsPath))
                {
                    foreach (string raw in File.ReadAllLines(SettingsPath))
                    {
                        string line = raw == null ? "" : raw.Trim();
                        if (line.Length == 0 || line.StartsWith("#")) continue;
                        int eq = line.IndexOf('=');
                        if (eq <= 0) continue;
                        string key = line.Substring(0, eq).Trim();
                        string val = line.Substring(eq + 1).Trim();
                        bool on = val == "1" || val.Equals("true", StringComparison.OrdinalIgnoreCase) ||
                                  val.Equals("yes", StringComparison.OrdinalIgnoreCase);
                        if (key == "ReadOnStart") s.ReadOnStart = on;
                        else if (key == "MinimizeToTray") s.MinimizeToTray = on;
                        else if (key == "Theme")
                        {
                            // 这里不依赖 UI 侧的 ThemeCatalog，保证 m42probe 等纯协议工具也能编译；
                            // 真正应用主题时由 ThemeCatalog.Find 做白名单校验和回退。
                            s.Theme = string.IsNullOrEmpty(val) ? "frost" : val.Trim().ToLowerInvariant();
                        }
                        else if (key == "SlotBright")
                        {
                            int b;
                            if (int.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out b))
                                s.SlotBright = ClampBright(b);
                        }
                        else if (key.StartsWith("SlotColor", StringComparison.OrdinalIgnoreCase))
                        {
                            int index;
                            string digits = key.Substring("SlotColor".Length);
                            if (int.TryParse(digits, NumberStyles.Integer, CultureInfo.InvariantCulture, out index)
                                && index >= 1 && index <= 8)
                            {
                                int rgb;
                                string hex = val.TrimStart('#');
                                if (hex.Length == 6 &&
                                    int.TryParse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out rgb))
                                    s.SlotColors[index - 1] = rgb;
                            }
                        }
                    }
                }
            }
            catch { }
            return s;
        }

        public void Save()
        {
            try
            {
                StringBuilder sb = new StringBuilder();
                sb.AppendLine("# M42 Controller V2.3.4 settings");
                sb.AppendLine("ReadOnStart=" + (ReadOnStart ? "1" : "0"));
                sb.AppendLine("MinimizeToTray=" + (MinimizeToTray ? "1" : "0"));
                sb.AppendLine("Theme=" + (string.IsNullOrEmpty(Theme) ? "frost" : Theme));
                sb.AppendLine("SlotBright=" + ClampBright(SlotBright).ToString(CultureInfo.InvariantCulture));
                for (int i = 0; i < 8; i++)
                {
                    int rgb = SlotColors != null && i < SlotColors.Length ? SlotColors[i] : DefaultSlotColors()[i];
                    sb.AppendLine("SlotColor" + (i + 1) + "=" + rgb.ToString("X6", CultureInfo.InvariantCulture));
                }
                File.WriteAllText(SettingsPath, sb.ToString(), System.Text.Encoding.UTF8);
            }
            catch { }
        }

        private static string ExecutablePath
        {
            get
            {
                try
                {
                    string path = Process.GetCurrentProcess().MainModule.FileName;
                    if (!string.IsNullOrEmpty(path)) return path;
                }
                catch { }
                try
                {
                    Assembly asm = Assembly.GetEntryAssembly();
                    if (asm != null && !string.IsNullOrEmpty(asm.Location)) return asm.Location;
                }
                catch { }
                return "";
            }
        }

        public static bool IsAutoStartEnabled()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKey, false))
                {
                    if (key == null) return false;
                    object value = key.GetValue(RunValue);
                    return value != null && !string.IsNullOrEmpty(Convert.ToString(value));
                }
            }
            catch { return false; }
        }

        public static bool SetAutoStart(bool enabled)
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKey, true))
                {
                    if (key == null) return false;
                    if (enabled)
                    {
                        string exe = ExecutablePath;
                        key.SetValue(RunValue, "\"" + exe + "\" --tray");
                    }
                    else if (key.GetValue(RunValue) != null)
                    {
                        key.DeleteValue(RunValue, false);
                    }
                }
                return true;
            }
            catch { return false; }
        }
    }
}
