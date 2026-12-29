using System;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Text;

namespace M42Tool
{
    /// <summary>
    /// CPI 指示灯颜色固件包生成。
    ///
    /// 颜色不是运行期 HID 配置，而是 ER_IROM1 中的 8 组 RGB 常量：
    /// 文件偏移 0xF428，每组 3 字节，单通道上限 0xFA。
    /// V2.1.6 的基准镜像来自随版本附带的 FirmwareV2（灯效键槽 9 修订 2），
    /// 本类只复制副本并修改颜色表，不写回源目录。
    /// </summary>
    public static class CpiColorFirmware
    {
        public const int SlotCount = 8;
        public const int ColorTableOffset = 0xF428;
        public const int ChannelMax = 250;
        public const string UpdaterName = "M42_firmware_update.exe";
        public const string UpdaterProcessName = "M42_firmware_update";
        public const string OtaDllName = "ota_usb_boot.dll";
        public const string ConfigName = "wtconfig.ini";
        public const string BaseDirName = "FirmwareV2";
        public const string OutDirName = "fw-color-v234";
        private const string MarkerName = ".m42-cpi-color-pack";

        public static Color[] StockColors()
        {
            return new[]
            {
                Color.FromArgb(0xFA, 0x00, 0x00),
                Color.FromArgb(0xEC, 0xCD, 0x00),
                Color.FromArgb(0xFA, 0x64, 0x00),
                Color.FromArgb(0x00, 0x00, 0xFA),
                Color.FromArgb(0xFA, 0x00, 0xFA),
                Color.FromArgb(0x00, 0xFA, 0xFA),
                Color.FromArgb(0x00, 0xFA, 0x00),
                Color.FromArgb(0xFA, 0xFA, 0xFA)
            };
        }

        public static string Hex(Color c)
        {
            return c.R.ToString("X2", CultureInfo.InvariantCulture)
                 + c.G.ToString("X2", CultureInfo.InvariantCulture)
                 + c.B.ToString("X2", CultureInfo.InvariantCulture);
        }

        public static byte ClampChannel(int v)
        {
            if (v < 0) return 0;
            if (v > ChannelMax) return ChannelMax;
            return (byte)v;
        }

        public static string AppDir
        {
            get { return AppDomain.CurrentDomain.BaseDirectory; }
        }

        public static string OutDir
        {
            get { return Path.Combine(AppDir, OutDirName); }
        }

        public static bool IsPack(string dir)
        {
            return !string.IsNullOrEmpty(dir) && Directory.Exists(dir)
                && File.Exists(Path.Combine(dir, "ER_IROM1"))
                && File.Exists(Path.Combine(dir, "ER_IROM2"))
                && File.Exists(Path.Combine(dir, OtaDllName))
                && File.Exists(Path.Combine(dir, ConfigName));
        }

        /// <summary>查找随版本复制的 FirmwareV2 完整更新包。</summary>
        public static string FindBaseDir()
        {
            string app = Path.GetFullPath(AppDir).TrimEnd('\\');
            string parent = Path.GetFullPath(Path.Combine(app, "..")).TrimEnd('\\');
            string[] candidates =
            {
                Path.Combine(app, "firmware", BaseDirName),
                Path.Combine(app, BaseDirName),
                Path.Combine(app, "Firmware"),
                Path.Combine(parent, "firmware", BaseDirName),
                Path.Combine(parent, BaseDirName),
                Path.Combine(parent, "FirmwareV2"),
                Path.Combine(parent, "Firmware")
            };

            foreach (string dir in candidates)
            {
                if (IsPack(dir)) return dir;
            }
            return null;
        }

        public static bool Build(string baseDir, string outDir, Color[] colors, out string error, int brightnessPercent = -1)
        {
            error = null;
            if (!IsPack(baseDir))
            {
                error = "固件文件不完整，请确认软件目录完整：" + baseDir;
                return false;
            }
            if (colors == null || colors.Length != SlotCount)
            {
                error = "颜色设置不完整。";
                return false;
            }

            try
            {
                if (Directory.Exists(outDir))
                {
                    bool generated = File.Exists(Path.Combine(outDir, MarkerName))
                        || File.Exists(Path.Combine(outDir, "CPI颜色刷写说明.txt"));
                    if (!generated)
                    {
                        error = "输出目录已存在且不是本工具生成的文件夹，请先手动处理：" + outDir;
                        return false;
                    }
                    if (!TryDeleteDir(outDir))
                    {
                        error = "输出目录被占用，请关闭相关程序后重试：" + outDir;
                        return false;
                    }
                }

                CopyDirectory(baseDir, outDir);

                string imagePath = Path.Combine(outDir, "ER_IROM1");
                byte[] image = File.ReadAllBytes(imagePath);
                int tableLength = SlotCount * 3;
                if (image.Length < ColorTableOffset + tableLength)
                {
                    error = "固件文件不完整，无法生成。";
                    return false;
                }

                StringBuilder summary = new StringBuilder();
                for (int i = 0; i < SlotCount; i++)
                {
                    Color c = colors[i];
                    int at = ColorTableOffset + i * 3;
                    image[at] = ClampChannel(c.R);
                    image[at + 1] = ClampChannel(c.G);
                    image[at + 2] = ClampChannel(c.B);
                    if (i > 0) summary.Append(" / ");
                    summary.Append("第").Append(i + 1).Append("挡 #").Append(Hex(c));
                }
                File.WriteAllBytes(imagePath, image);

                File.WriteAllText(Path.Combine(outDir, MarkerName),
                    "M42 Controller V2.3.4 generated CPI color package\r\n", Encoding.UTF8);

                StringBuilder readme = new StringBuilder();
                readme.AppendLine("【M42 Controller V2.3.4 CPI 指示灯颜色固件包】");
                readme.AppendLine();
                readme.AppendLine("配色（已包含亮度缩放）：" + summary);
                if (brightnessPercent >= 0)
                    readme.AppendLine("亮度系数：" + brightnessPercent.ToString(CultureInfo.InvariantCulture) + "%");
                readme.AppendLine();
                readme.AppendLine("使用：打开 M42 Controller 的“CPI 挡位”页，点击“生成固件并刷写”。");
                readme.AppendLine("刷写期间请保持鼠标连接，完成后等待鼠标重新连接。");
                readme.AppendLine("恢复默认颜色：在“CPI 指示灯颜色”中恢复默认配色后重新生成并刷写。");
                File.WriteAllText(Path.Combine(outDir, "CPI颜色刷写说明.txt"), readme.ToString(), Encoding.UTF8);
                return true;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }
        }

        private static bool TryDeleteDir(string dir)
        {
            for (int i = 0; i < 6; i++)
            {
                try
                {
                    if (!Directory.Exists(dir)) return true;
                    Directory.Delete(dir, true);
                    if (!Directory.Exists(dir)) return true;
                }
                catch { }
                System.Threading.Thread.Sleep(300);
            }
            return !Directory.Exists(dir);
        }

        private static void CopyDirectory(string src, string dst)
        {
            Directory.CreateDirectory(dst);
            foreach (string file in Directory.GetFiles(src))
                File.Copy(file, Path.Combine(dst, Path.GetFileName(file)), true);
            foreach (string dir in Directory.GetDirectories(src))
                CopyDirectory(dir, Path.Combine(dst, Path.GetFileName(dir)));
        }
    }
}
