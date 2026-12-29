using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace M42Tool
{
    /// <summary>
    /// 设备宏槽号由 A7 申请顺序决定（AA 清链后通常从 1 开始），它和本地宏文件的稳定 Id
    /// 不是同一个编号。键位 Flash 里只能保存设备槽号，因此成功写入后必须持久化
    /// “设备槽 → 本地宏 Id”，重启读取键位页时才能显示正确的宏名称。
    /// </summary>
    public static class MacroSlotMap
    {
        public const string FileName = "macro-device-map.ini";
        private const int CurrentVersion = 1;

        public static string MapPath
        {
            get { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, FileName); }
        }

        public static string DeviceKey(HidInfo info)
        {
            // 当前只有 VID/PID 固定的一款鼠标；不使用 USB 端口实例，避免换口后映射失效。
            return DeviceSession.Vid.ToString("X4", CultureInfo.InvariantCulture) + "_" +
                   DeviceSession.Pid.ToString("X4", CultureInfo.InvariantCulture);
        }

        public static Dictionary<int, int> Load(string deviceKey)
        {
            Dictionary<int, int> result = new Dictionary<int, int>();
            if (string.IsNullOrEmpty(deviceKey) || !File.Exists(MapPath)) return result;

            try
            {
                string section = "[Device_" + deviceKey + "]";
                bool inside = false;
                foreach (string raw in File.ReadAllLines(MapPath, Encoding.UTF8))
                {
                    string line = raw == null ? "" : raw.Trim();
                    if (line.Length == 0 || line.StartsWith("#") || line.StartsWith(";")) continue;

                    if (line.StartsWith("[", StringComparison.Ordinal) &&
                        line.EndsWith("]", StringComparison.Ordinal))
                    {
                        inside = string.Equals(line, section, StringComparison.OrdinalIgnoreCase);
                        continue;
                    }
                    if (!inside) continue;

                    int eq = line.IndexOf('=');
                    if (eq <= 0) continue;

                    string key = line.Substring(0, eq).Trim();
                    string value = line.Substring(eq + 1).Trim();
                    if (key.Length == 0 || !IsIntegerKey(key)) continue;

                    int deviceId;
                    int localId;
                    if (int.TryParse(key, NumberStyles.Integer, CultureInfo.InvariantCulture, out deviceId) &&
                        int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out localId) &&
                        deviceId > 0 && localId > 0 && deviceId <= 255 && localId <= 255)
                    {
                        result[deviceId] = localId;
                    }
                }
            }
            catch
            {
                // 映射文件损坏不应影响键位读取；调用方按“未知设备宏槽”显示。
            }
            return result;
        }

        public static void Save(string deviceKey, Dictionary<int, int> deviceToLocal,
            Dictionary<int, string> deviceNames)
        {
            if (string.IsNullOrEmpty(deviceKey) || deviceToLocal == null) return;

            try
            {
                List<string> kept = new List<string>();
                string targetHeader = "[Device_" + deviceKey + "]";
                bool skipping = false;

                if (File.Exists(MapPath))
                {
                    foreach (string raw in File.ReadAllLines(MapPath, Encoding.UTF8))
                    {
                        string line = raw == null ? "" : raw.TrimEnd();
                        string trimmed = line.Trim();
                        if (trimmed.StartsWith("[", StringComparison.Ordinal) &&
                            trimmed.EndsWith("]", StringComparison.Ordinal))
                        {
                            skipping = string.Equals(trimmed, targetHeader, StringComparison.OrdinalIgnoreCase);
                            if (!skipping) kept.Add(line);
                            continue;
                        }
                        if (!skipping) kept.Add(line);
                    }
                }

                while (kept.Count > 0 && kept[kept.Count - 1].Trim().Length == 0)
                    kept.RemoveAt(kept.Count - 1);

                StringBuilder sb = new StringBuilder();
                if (kept.Count == 0)
                {
                    sb.AppendLine("# M42 Controller V2.3.4 device macro slot mapping");
                    sb.AppendLine("# 格式：设备宏槽号=本地宏稳定 Id。由“保存到鼠标”成功后自动更新。");
                }
                else
                {
                    foreach (string line in kept)
                        sb.AppendLine(line);
                    sb.AppendLine();
                }

                sb.AppendLine(targetHeader);
                sb.AppendLine("Version=" + CurrentVersion.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("Updated=" + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture));

                List<int> deviceIds = new List<int>(deviceToLocal.Keys);
                deviceIds.Sort();
                foreach (int deviceId in deviceIds)
                {
                    int localId = deviceToLocal[deviceId];
                    sb.AppendLine(deviceId.ToString(CultureInfo.InvariantCulture) + "=" +
                                 localId.ToString(CultureInfo.InvariantCulture));
                    string name;
                    if (deviceNames != null && deviceNames.TryGetValue(deviceId, out name) &&
                        !string.IsNullOrEmpty(name))
                    {
                        sb.AppendLine("Name" + deviceId.ToString(CultureInfo.InvariantCulture) + "=" +
                                      name.Replace("\r", " ").Replace("\n", " "));
                    }
                }

                File.WriteAllText(MapPath, sb.ToString(), new UTF8Encoding(true));
            }
            catch
            {
                // 映射缓存写入失败不能回滚已经成功的鼠标写入；下次保存会再次尝试。
            }
        }

        private static bool IsIntegerKey(string key)
        {
            // Name1、Updated、Version 等非纯数字键不作为槽号映射。
            int ignored;
            return int.TryParse(key, NumberStyles.Integer, CultureInfo.InvariantCulture, out ignored);
        }
    }
}
