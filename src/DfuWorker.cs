using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace M42Tool
{
    // V2.3.4 直接刷写辅助进程。
    //
    // 原厂 ota_usb_boot.dll 是 32 位 PE，而主程序按 AnyCPU 在 64 位系统上运行；
    // 因此用独立 x86 无窗口进程加载 DLL。主程序只读取 stdout 中的进度协议，
    // 不再启动或显示 M42_firmware_update.exe。
    internal static class DfuWorker
    {
        private const uint LoadWithAlteredSearchPath = 0x00000008;

        private const ushort Vid = 0x2EA8;
        private const ushort AppPid = 0x2203;
        private const ushort BootPid = 0x0001;

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate void DfuCallback(IntPtr state, IntPtr progress);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate int DfuUpdataFirmwareDelegate(DfuCallback callback);

        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern IntPtr LoadLibraryEx(string fileName, IntPtr fileHandle, uint flags);

        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Ansi)]
        private static extern IntPtr GetProcAddress(IntPtr module, string procName);

        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern bool SetDllDirectory(string path);

        private static int Main(string[] args)
        {
            try
            {
                TrySetOutputEncoding();
                string dir = ParseDir(args);
                if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir))
                {
                    EmitError("固件目录无效：" + (dir ?? "(空)"));
                    return 2;
                }

                Directory.SetCurrentDirectory(dir);
                try { SetDllDirectory(dir); } catch { }

                string dllPath = Path.Combine(dir, CpiColorFirmware.OtaDllName);
                if (!File.Exists(dllPath))
                {
                    EmitError("找不到 " + CpiColorFirmware.OtaDllName + "：" + dllPath);
                    return 2;
                }

                IntPtr module = LoadLibraryEx(dllPath, IntPtr.Zero, LoadWithAlteredSearchPath);
                if (module == IntPtr.Zero)
                {
                    EmitError("刷写模块文件缺失，请确认软件目录完整。");
                    return 3;
                }

                IntPtr proc = GetProcAddress(module, "DfuUpdataFirmware");
                if (proc == IntPtr.Zero)
                {
                    EmitError("刷写模块不可用，请确认软件目录完整。");
                    return 3;
                }

                DfuUpdataFirmwareDelegate flash =
                    (DfuUpdataFirmwareDelegate)Marshal.GetDelegateForFunctionPointer(
                        proc, typeof(DfuUpdataFirmwareDelegate));

                // ota_usb_boot.dll 只枚举 Bootloader（VID_2EA8&PID_0001），不会把应用模式
                // 复位进 Bootloader。04 A5 00 是固件已验证的“保存配置并软复位”命令；
                // 应用重启后 RAM 中的跳转魔数失效，Bootloader 会停留在升级模式。
                if (!TryEnterBootloader())
                    return 5;

                // 原厂回调签名为 void __stdcall(int* state, int* progress)；
                // 两个参数都指向 DLL 内部的状态/进度全局变量。
                DfuCallback callback = new DfuCallback(OnCallback);
                GC.KeepAlive(callback);

                EmitLine("READY");
                int result = flash(callback);
                GC.KeepAlive(callback);
                EmitLine("RESULT " + result.ToString(CultureInfo.InvariantCulture));
                return result;
            }
            catch (Exception ex)
            {
                EmitError("刷写失败：" + ex.Message);
                return 1;
            }
        }

        private static bool TryEnterBootloader()
        {
            if (BootloaderPresent())
            {
                EmitLine("BOOTLOADER 0");
                return true;
            }

            HidInfo channel = FindVendorChannel();
            if (channel == null)
            {
                EmitError("未找到鼠标，请重新连接后重试。");
                return false;
            }

            try
            {
                using (HidDevice device = HidDevice.Open(channel))
                {
                    if (device == null)
                    {
                        EmitError("无法连接鼠标，请重试。");
                        return false;
                    }

                    byte[] reset = new byte[64];
                    reset[0] = 0x04;
                    reset[1] = 0xA5;
                    reset[2] = 0x00;
                    device.Write(reset);
                }
            }
            catch (Exception ex)
            {
                // 设备收到复位命令后可能在 WriteFile 完成前掉线；若随后能枚举到 Bootloader，仍算成功。
                EmitLine("RESET_WRITE_EXCEPTION " + ex.GetType().Name);
            }

            EmitLine("RESET SENT");
            Stopwatch sw = Stopwatch.StartNew();
            while (sw.ElapsedMilliseconds < 12000)
            {
                Thread.Sleep(100);
                if (BootloaderPresent())
                {
                    EmitLine("BOOTLOADER " + sw.ElapsedMilliseconds.ToString(CultureInfo.InvariantCulture));
                    return true;
                }
            }

            EmitError("等待鼠标进入刷写模式超时，请重试。");
            return false;
        }

        private static bool BootloaderPresent()
        {
            try
            {
                List<HidInfo> devices = HidDevice.Enumerate(Vid, BootPid);
                return devices != null && devices.Count > 0;
            }
            catch
            {
                return false;
            }
        }

        private static HidInfo FindVendorChannel()
        {
            List<HidInfo> devices = HidDevice.Enumerate(Vid, AppPid);
            if (devices == null) return null;
            for (int i = 0; i < devices.Count; i++)
            {
                if (devices[i] != null && devices[i].IsVendorChannel)
                    return devices[i];
            }
            return null;
        }

        private static void OnCallback(IntPtr statePtr, IntPtr progressPtr)
        {
            int state = 0;
            int progress = 0;
            try
            {
                if (statePtr != IntPtr.Zero) state = Marshal.ReadInt32(statePtr);
                if (progressPtr != IntPtr.Zero) progress = Marshal.ReadInt32(progressPtr);
            }
            catch { }
            EmitLine("CALLBACK " + state.ToString(CultureInfo.InvariantCulture) +
                " " + progress.ToString(CultureInfo.InvariantCulture));
        }

        private static string ParseDir(string[] args)
        {
            if (args == null) return null;
            for (int i = 0; i < args.Length; i++)
            {
                string a = args[i] ?? "";
                if ((a == "--dir" || a == "-dir" || a == "/dir") && i + 1 < args.Length)
                    return args[i + 1];
                if (a.StartsWith("--dir=", StringComparison.OrdinalIgnoreCase))
                    return a.Substring("--dir=".Length);
            }
            return args.Length > 0 ? args[0] : null;
        }

        private static void TrySetOutputEncoding()
        {
            try { Console.OutputEncoding = Encoding.UTF8; } catch { }
        }

        private static void EmitLine(string line)
        {
            try
            {
                Console.Out.WriteLine(line);
                Console.Out.Flush();
            }
            catch { }
        }

        private static void EmitError(string message)
        {
            EmitLine("ERROR " + message.Replace('\r', ' ').Replace('\n', ' '));
        }
    }
}
