using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace M42Tool
{
    /// <summary>
    /// 与原厂 OemDrv.exe 一致的在位检测：
    /// 1. 用 SetupAPI 枚举当前在线的 HID 接口，路径必须包含 VID_2EA8&PID_2203；
    /// 2. 打开查询属性后要求 UsagePage=0xFF00、Usage=0x0000、输入/输出报告均为 64 字节；
    /// 3. 注册 USB 设备接口通知（GUID_DEVINTERFACE_USB_DEVICE）接收插拔事件。
    /// </summary>
    internal static class DevicePresence
    {
        private const ushort Vid = 0x2EA8;
        private const ushort Pid = 0x2203;
        private const int InputLength = 0x40;
        private const int OutputLength = 0x40;

        // 原厂 Cfg.ini 的 PSD / SensorM1 白名单：M42 自报 0x0A,0x13，映射到传感器 0x3389。
        // Infinity One（同方案）自报 0x0A,0x05，必须排除，否则会把另一只鼠标当成 M42。
        public const byte ExpectedPsd0 = 0x0A;
        public const byte ExpectedPsd1 = 0x13;
        public const ushort ExpectedSensor = 0x3389;

        public const string UsbFilter = "USB#VID_2EA8&PID_2203";
        public const string HidFilter = "VID_2EA8&PID_2203";

        private static readonly Guid HidInterfaceGuid =
            new Guid("4D1E55B2-F16F-11CF-88CB-001111000030");
        private static readonly Guid UsbDeviceInterfaceGuid =
            new Guid("A5DCBF10-6530-11D2-901F-00C04FB951ED");

        private const int DbtDevTypDeviceInterface = 5;
        private const int DeviceNotifyWindowHandle = 0;

        [StructLayout(LayoutKind.Sequential)]
        private struct DEV_BROADCAST_DEVICEINTERFACE_REG
        {
            public int dbcc_size;
            public int dbcc_devicetype;
            public int dbcc_reserved;
            public Guid dbcc_classguid;
            public short dbcc_name0;
            public short padding;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct DEV_BROADCAST_DEVICEINTERFACE_HDR
        {
            public int dbcc_size;
            public int dbcc_devicetype;
            public int dbcc_reserved;
            public Guid dbcc_classguid;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct SP_DEVICE_INTERFACE_DATA
        {
            public int cbSize;
            public Guid InterfaceClassGuid;
            public int Flags;
            public IntPtr Reserved;
        }

        [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern IntPtr RegisterDeviceNotificationW(
            IntPtr hRecipient, ref DEV_BROADCAST_DEVICEINTERFACE_REG filter, int flags);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool UnregisterDeviceNotification(IntPtr handle);

        [DllImport("setupapi.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern IntPtr SetupDiGetClassDevsW(
            ref Guid cls, IntPtr enumerator, IntPtr parent, int flags);

        [DllImport("setupapi.dll", SetLastError = true)]
        private static extern bool SetupDiDestroyDeviceInfoList(IntPtr devInfo);

        [DllImport("setupapi.dll", SetLastError = true)]
        private static extern bool SetupDiEnumDeviceInterfaces(
            IntPtr devInfo, IntPtr devInfoData, ref Guid cls, int index, ref SP_DEVICE_INTERFACE_DATA did);

        [DllImport("setupapi.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern bool SetupDiGetDeviceInterfaceDetailW(
            IntPtr devInfo, ref SP_DEVICE_INTERFACE_DATA did, IntPtr detail, int detailSize,
            ref int required, IntPtr devInfoData);

        /// <summary>原厂判定鼠标在位的完整条件。</summary>
        public static bool Matches(HidInfo info)
        {
            if (info == null) return false;
            if (info.VendorId != Vid || info.ProductId != Pid) return false;
            if (string.IsNullOrEmpty(info.Path) ||
                info.Path.IndexOf(HidFilter, StringComparison.OrdinalIgnoreCase) < 0) return false;
            if (info.UsagePage != 0xFF00 || info.Usage != 0x0000) return false;
            if (info.InputLength != InputLength || info.OutputLength != OutputLength) return false;
            return true;
        }

        /// <summary>当前是否插着可用的 M42 配置接口。</summary>
        public static bool IsConnected()
        {
            string detail;
            return IsConnected(out detail);
        }

        /// <summary>
        /// 原厂完整判定：VID/PID 路径 → HID UsagePage/Usage/64 字节 → 发 A0 01 00 00 读 PSD
        /// → 比对 M42 白名单 0x0A,0x13（Infinity One 的 0x0A,0x05 会被判定为未连接）。
        /// </summary>
        public static bool IsConnected(out string detail)
        {
            detail = "未检测到 VID_2EA8&PID_2203 HID 接口";
            try
            {
                // 原厂第一步：只在当前在线（DIGCF_PRESENT）的 HID 接口里按 VID/PID 路径筛选。
                if (FindHidPaths().Count == 0) return false;
                List<HidInfo> list = HidDevice.Enumerate(Vid, Pid);
                HidInfo candidate = null;
                for (int i = 0; i < list.Count; i++)
                {
                    if (Matches(list[i])) { candidate = list[i]; break; }
                }
                if (candidate == null)
                {
                    detail = "未检测到符合 UsagePage=FF00/Usage=0000、IN/OUT=64 的配置接口";
                    return false;
                }

                int psd;
                if (!TryReadPsd(candidate, out psd))
                {
                    detail = "找到 VID_2EA8&PID_2203 配置接口，但读取 PSD 失败";
                    return false;
                }
                int p0 = (psd >> 8) & 0xFF;
                int p1 = psd & 0xFF;
                if (p0 != ExpectedPsd0 || p1 != ExpectedPsd1)
                {
                    detail = string.Format(
                        "配置接口 VID_2EA8&PID_2203 的 PSD=0x{0:X2},0x{1:X2}，不是 Xtrfy M42（需要 0x{2:X2},0x{3:X2}）",
                        p0, p1, ExpectedPsd0, ExpectedPsd1);
                    return false;
                }
                detail = string.Format(
                    "检测到 Xtrfy M42：PSD=0x{0:X2},0x{1:X2}，Sensor=0x{2:X4}，UsagePage=FF00/Usage=0000，IN/OUT=64",
                    p0, p1, ExpectedSensor);
                return true;
            }
            catch (Exception ex)
            {
                detail = "检测设备失败：" + ex.Message;
                return false;
            }
        }

        /// <summary>发 A0 01 00 00 读取芯片 PSD 两个字节。只发送只读请求，不写配置。</summary>
        public static bool TryReadPsd(HidInfo info, out int psd)
        {
            psd = 0;
            if (info == null) return false;
            HidDevice dev = HidDevice.Open(info);
            if (dev == null) return false;
            try
            {
                byte[] frame = CpiProto.PsdReadFrame();
                dev.Write(frame);
                DateTime deadline = DateTime.Now.AddMilliseconds(900);
                while (DateTime.Now < deadline)
                {
                    int remain = (int)Math.Max(1, (deadline - DateTime.Now).TotalMilliseconds);
                    byte[] r = dev.ReadOnce(Math.Min(250, remain));
                    if (r == null) continue;
                    byte p0, p1;
                    if (!CpiProto.TryParsePsd(r, out p0, out p1)) continue;
                    // 有些路径会先回声请求帧（PSD 两位均为 0），不能把回声当成真实 PSD。
                    if (p0 == 0 && p1 == 0) continue;
                    psd = (p0 << 8) | p1;
                    return true;
                }
            }
            catch { }
            finally
            {
                try { dev.Dispose(); } catch { }
            }
            return false;
        }

        /// <summary>只枚举 HID 接口路径（不打开设备），用于和原厂同样先按路径筛选。</summary>
        public static List<string> FindHidPaths()
        {
            List<string> paths = new List<string>();
            Guid guid = HidInterfaceGuid;
            IntPtr devInfo = SetupDiGetClassDevsW(ref guid, IntPtr.Zero, IntPtr.Zero,
                HidNative.DIGCF_PRESENT | HidNative.DIGCF_DEVICEINTERFACE);
            if (devInfo == IntPtr.Zero || devInfo.ToInt64() == -1) return paths;
            try
            {
                SP_DEVICE_INTERFACE_DATA did = new SP_DEVICE_INTERFACE_DATA();
                did.cbSize = Marshal.SizeOf(typeof(SP_DEVICE_INTERFACE_DATA));
                int index = 0;
                while (SetupDiEnumDeviceInterfaces(devInfo, IntPtr.Zero, ref guid, index, ref did))
                {
                    index++;
                    int required = 0;
                    SetupDiGetDeviceInterfaceDetailW(devInfo, ref did, IntPtr.Zero, 0, ref required, IntPtr.Zero);
                    if (required <= 0) continue;
                    IntPtr buffer = Marshal.AllocHGlobal(required);
                    try
                    {
                        Marshal.WriteInt32(buffer, IntPtr.Size == 8 ? 8 : 6);
                        if (!SetupDiGetDeviceInterfaceDetailW(devInfo, ref did, buffer, required, ref required, IntPtr.Zero))
                            continue;
                        string path = Marshal.PtrToStringAuto(new IntPtr(buffer.ToInt64() + 4));
                        if (!string.IsNullOrEmpty(path) &&
                            path.IndexOf(HidFilter, StringComparison.OrdinalIgnoreCase) >= 0)
                            paths.Add(path);
                    }
                    finally
                    {
                        Marshal.FreeHGlobal(buffer);
                    }
                }
            }
            finally
            {
                SetupDiDestroyDeviceInfoList(devInfo);
            }
            return paths;
        }

        /// <summary>注册与原厂相同的 USB 设备接口插拔通知。</summary>
        public static IntPtr RegisterUsbNotifications(IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero) return IntPtr.Zero;
            DEV_BROADCAST_DEVICEINTERFACE_REG filter = new DEV_BROADCAST_DEVICEINTERFACE_REG();
            filter.dbcc_size = Marshal.SizeOf(typeof(DEV_BROADCAST_DEVICEINTERFACE_REG));
            filter.dbcc_devicetype = DbtDevTypDeviceInterface;
            filter.dbcc_reserved = 0;
            filter.dbcc_classguid = UsbDeviceInterfaceGuid;
            return RegisterDeviceNotificationW(hwnd, ref filter, DeviceNotifyWindowHandle);
        }

        public static void UnregisterNotifications(IntPtr handle)
        {
            if (handle == IntPtr.Zero) return;
            try { UnregisterDeviceNotification(handle); } catch { }
        }

        /// <summary>判断 WM_DEVICECHANGE 的 lParam 是否为本鼠标的 USB 设备路径。</summary>
        public static bool IsOurUsbEvent(IntPtr lParam)
        {
            if (lParam == IntPtr.Zero) return false;
            try
            {
                DEV_BROADCAST_DEVICEINTERFACE_HDR hdr =
                    (DEV_BROADCAST_DEVICEINTERFACE_HDR)Marshal.PtrToStructure(
                        lParam, typeof(DEV_BROADCAST_DEVICEINTERFACE_HDR));
                if (hdr.dbcc_devicetype != DbtDevTypDeviceInterface) return false;
                // DEV_BROADCAST_DEVICEINTERFACE 的 dbcc_name 紧跟在 28 字节头部之后。
                IntPtr namePtr = new IntPtr(lParam.ToInt64() + Marshal.SizeOf(typeof(DEV_BROADCAST_DEVICEINTERFACE_HDR)));
                string name = Marshal.PtrToStringUni(namePtr);
                return !string.IsNullOrEmpty(name) &&
                       name.IndexOf(UsbFilter, StringComparison.OrdinalIgnoreCase) >= 0;
            }
            catch { return false; }
        }
    }
}