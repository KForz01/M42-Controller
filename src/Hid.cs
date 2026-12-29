using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using Microsoft.Win32.SafeHandles;

namespace M42Tool
{
    [StructLayout(LayoutKind.Sequential)]
    public struct SP_DEVICE_INTERFACE_DATA
    {
        public int cbSize;
        public Guid InterfaceClassGuid;
        public int Flags;
        public IntPtr Reserved;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct HIDD_ATTRIBUTES
    {
        public int Size;
        public ushort VendorID;
        public ushort ProductID;
        public ushort VersionNumber;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct HIDP_CAPS
    {
        public ushort Usage;
        public ushort UsagePage;
        public ushort InputReportByteLength;
        public ushort OutputReportByteLength;
        public ushort FeatureReportByteLength;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 17)]
        public ushort[] Reserved;
        public ushort NumberLinkCollectionNodes;
        public ushort NumberInputButtonCaps;
        public ushort NumberInputValueCaps;
        public ushort NumberInputDataIndices;
        public ushort NumberOutputButtonCaps;
        public ushort NumberOutputValueCaps;
        public ushort NumberOutputDataIndices;
        public ushort NumberFeatureButtonCaps;
        public ushort NumberFeatureValueCaps;
        public ushort NumberFeatureDataIndices;
    }

    internal static class HidNative
    {
        public const uint GENERIC_READ = 0x80000000;
        public const uint GENERIC_WRITE = 0x40000000;
        public const uint FILE_SHARE_READ = 0x00000001;
        public const uint FILE_SHARE_WRITE = 0x00000002;
        public const uint OPEN_EXISTING = 3;
        public const uint FILE_FLAG_OVERLAPPED = 0x40000000;
        public const int DIGCF_PRESENT = 0x02;
        public const int DIGCF_DEVICEINTERFACE = 0x10;

        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        public static extern SafeFileHandle CreateFile(string name, uint access, uint share,
            IntPtr security, uint disposition, uint flags, IntPtr template);

        [DllImport("hid.dll", SetLastError = true)]
        public static extern bool HidD_GetAttributes(SafeFileHandle h, ref HIDD_ATTRIBUTES attr);

        [DllImport("hid.dll", SetLastError = true)]
        public static extern bool HidD_GetPreparsedData(SafeFileHandle h, ref IntPtr data);

        [DllImport("hid.dll", SetLastError = true)]
        public static extern bool HidD_FreePreparsedData(IntPtr data);

        [DllImport("hid.dll")]
        public static extern int HidP_GetCaps(IntPtr data, ref HIDP_CAPS caps);

        [DllImport("hid.dll", CharSet = CharSet.Unicode)]
        public static extern bool HidD_GetProductString(SafeFileHandle h, StringBuilder buffer, int length);

        [DllImport("hid.dll", CharSet = CharSet.Unicode)]
        public static extern bool HidD_GetManufacturerString(SafeFileHandle h, StringBuilder buffer, int length);

        [DllImport("hid.dll", CharSet = CharSet.Unicode)]
        public static extern bool HidD_GetSerialNumberString(SafeFileHandle h, StringBuilder buffer, int length);

        [DllImport("hid.dll", SetLastError = true)]
        public static extern bool HidD_GetFeature(SafeFileHandle h, byte[] buffer, int length);

        [DllImport("hid.dll", SetLastError = true)]
        public static extern bool HidD_SetFeature(SafeFileHandle h, byte[] buffer, int length);

        [DllImport("setupapi.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        public static extern IntPtr SetupDiGetClassDevs(ref Guid cls, IntPtr enumerator, IntPtr parent, int flags);

        [DllImport("setupapi.dll", SetLastError = true)]
        public static extern bool SetupDiDestroyDeviceInfoList(IntPtr devInfo);

        [DllImport("setupapi.dll", SetLastError = true)]
        public static extern bool SetupDiEnumDeviceInterfaces(IntPtr devInfo, IntPtr devInfoData,
            ref Guid cls, int index, ref SP_DEVICE_INTERFACE_DATA did);

        [DllImport("setupapi.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        public static extern bool SetupDiGetDeviceInterfaceDetail(IntPtr devInfo,
            ref SP_DEVICE_INTERFACE_DATA did, IntPtr detail, int detailSize, ref int required, IntPtr devInfoData);
    }

    public class HidInfo
    {
        public string Path;
        public ushort VendorId;
        public ushort ProductId;
        public ushort VersionNumber;
        public ushort UsagePage;
        public ushort Usage;
        public int InputLength;
        public int OutputLength;
        public int FeatureLength;
        public string Manufacturer = "";
        public string Product = "";
        public string SerialNumber = "";

        // 固件描述符里报告 ID 4 的厂商集合是 Usage Page 0xFF00 / Usage 0x00，
        // 对应 wtconfig.ini 中的 vid_2ea8&pid_2203&mi_01&col03 配置通道。
        public bool IsVendorChannel
        {
            get { return UsagePage == 0xFF00; }
        }

        public string InterfaceTag
        {
            get
            {
                string up = Path.ToUpperInvariant();
                int i = up.IndexOf("MI_");
                string mi = "-";
                if (i >= 0)
                {
                    int end = Path.IndexOf('\\', i);
                    if (end < 0) end = Path.Length;
                    mi = Path.Substring(i, end - i);
                }
                int c = up.IndexOf("&COL");
                if (c > 0 && c + 6 <= Path.Length)
                    return mi + " COL" + Path.Substring(c + 4, 2);
                return mi;
            }
        }

        public string Summary
        {
            get
            {
                return string.Format("VID_{0:X4}&PID_{1:X4}  {2}  UP={3:X4}/{4:X4}  IN={5} OUT={6} FEA={7}",
                    VendorId, ProductId, InterfaceTag, UsagePage, Usage, InputLength, OutputLength, FeatureLength);
            }
        }
    }

    public class HidDevice : IDisposable
    {
        private SafeFileHandle _handle;
        private System.IO.FileStream _stream;
        private Thread _listener;
        private volatile bool _running;
        private readonly object _writeLock = new object();

        public HidInfo Info { get; private set; }

        public static List<HidInfo> Enumerate(ushort? vid, ushort? pid)
        {
            List<HidInfo> list = new List<HidInfo>();
            Guid hidGuid = new Guid("4D1E55B2-F16F-11CF-88CB-001111000030");
            IntPtr devInfo = HidNative.SetupDiGetClassDevs(ref hidGuid, IntPtr.Zero, IntPtr.Zero,
                HidNative.DIGCF_PRESENT | HidNative.DIGCF_DEVICEINTERFACE);
            if (devInfo == IntPtr.Zero || devInfo.ToInt64() == -1) return list;

            try
            {
                SP_DEVICE_INTERFACE_DATA did = new SP_DEVICE_INTERFACE_DATA();
                did.cbSize = Marshal.SizeOf(typeof(SP_DEVICE_INTERFACE_DATA));
                int index = 0;
                while (HidNative.SetupDiEnumDeviceInterfaces(devInfo, IntPtr.Zero, ref hidGuid, index, ref did))
                {
                    index++;
                    int required = 0;
                    HidNative.SetupDiGetDeviceInterfaceDetail(devInfo, ref did, IntPtr.Zero, 0, ref required, IntPtr.Zero);
                    if (required <= 0) continue;

                    IntPtr buffer = Marshal.AllocHGlobal(required);
                    try
                    {
                        // cbSize：64 位下为 8，32 位下为 6（含结尾空字符的 TCHAR）
                        Marshal.WriteInt32(buffer, IntPtr.Size == 8 ? 8 : 6);
                        if (!HidNative.SetupDiGetDeviceInterfaceDetail(devInfo, ref did, buffer, required, ref required, IntPtr.Zero))
                            continue;
                        string path = Marshal.PtrToStringAuto(new IntPtr(buffer.ToInt64() + 4));
                        HidInfo info = ProbePath(path);
                        if (info == null) continue;
                        if (vid.HasValue && info.VendorId != vid.Value) continue;
                        if (pid.HasValue && info.ProductId != pid.Value) continue;
                        list.Add(info);
                    }
                    finally
                    {
                        Marshal.FreeHGlobal(buffer);
                    }
                }
            }
            finally
            {
                HidNative.SetupDiDestroyDeviceInfoList(devInfo);
            }
            return list;
        }

        private static string ReadString(SafeFileHandle h, int which)
        {
            StringBuilder sb = new StringBuilder(512);
            bool ok = false;
            if (which == 0) ok = HidNative.HidD_GetProductString(h, sb, sb.Capacity);
            else if (which == 1) ok = HidNative.HidD_GetManufacturerString(h, sb, sb.Capacity);
            else ok = HidNative.HidD_GetSerialNumberString(h, sb, sb.Capacity);
            return ok ? sb.ToString().Trim() : "";
        }

        private static HidInfo ProbePath(string path)
        {
            SafeFileHandle h = HidNative.CreateFile(path, 0,
                HidNative.FILE_SHARE_READ | HidNative.FILE_SHARE_WRITE,
                IntPtr.Zero, HidNative.OPEN_EXISTING, 0, IntPtr.Zero);
            if (h.IsInvalid)
            {
                h.Close();
                return null;
            }
            try
            {
                HidInfo info = new HidInfo();
                info.Path = path;

                HIDD_ATTRIBUTES attr = new HIDD_ATTRIBUTES();
                attr.Size = Marshal.SizeOf(typeof(HIDD_ATTRIBUTES));
                if (!HidNative.HidD_GetAttributes(h, ref attr)) return null;
                info.VendorId = attr.VendorID;
                info.ProductId = attr.ProductID;
                info.VersionNumber = attr.VersionNumber;

                IntPtr preparsed = IntPtr.Zero;
                if (HidNative.HidD_GetPreparsedData(h, ref preparsed) && preparsed != IntPtr.Zero)
                {
                    try
                    {
                        HIDP_CAPS caps = new HIDP_CAPS();
                        caps.Reserved = new ushort[17];
                        if (HidNative.HidP_GetCaps(preparsed, ref caps) == 0x00110000) // HIDP_STATUS_SUCCESS
                        {
                            info.Usage = caps.Usage;
                            info.UsagePage = caps.UsagePage;
                            info.InputLength = caps.InputReportByteLength;
                            info.OutputLength = caps.OutputReportByteLength;
                            info.FeatureLength = caps.FeatureReportByteLength;
                        }
                    }
                    finally
                    {
                        HidNative.HidD_FreePreparsedData(preparsed);
                    }
                }

                info.Product = ReadString(h, 0);
                info.Manufacturer = ReadString(h, 1);
                info.SerialNumber = ReadString(h, 2);
                return info;
            }
            finally
            {
                h.Close();
            }
        }

        public static HidDevice Open(HidInfo info)
        {
            return Open2(info, false);
        }

        /// <summary>只读打开：系统鼠标这类被独占写入的集合只能用 GENERIC_READ。</summary>
        public static HidDevice OpenRead(HidInfo info)
        {
            return Open2(info, true);
        }

        public static int LastOpenError;

        private static HidDevice Open2(HidInfo info, bool readOnly)
        {
            LastOpenError = 0;
            uint access = readOnly ? HidNative.GENERIC_READ
                                   : (HidNative.GENERIC_READ | HidNative.GENERIC_WRITE);
            SafeFileHandle h = HidNative.CreateFile(info.Path,
                access,
                HidNative.FILE_SHARE_READ | HidNative.FILE_SHARE_WRITE,
                IntPtr.Zero, HidNative.OPEN_EXISTING, HidNative.FILE_FLAG_OVERLAPPED, IntPtr.Zero);
            if (h.IsInvalid)
            {
                LastOpenError = System.Runtime.InteropServices.Marshal.GetLastWin32Error();
                h.Close();
                return null;
            }
            HidDevice dev = new HidDevice();
            dev._handle = h;
            dev.Info = info;
            dev._stream = new System.IO.FileStream(h,
                readOnly ? System.IO.FileAccess.Read : System.IO.FileAccess.ReadWrite, 64, true);
            return dev;
        }

        public void Write(byte[] report)
        {
            lock (_writeLock)
            {
                _stream.Write(report, 0, report.Length);
                _stream.Flush();
            }
        }

        public bool GetFeature(byte[] report)
        {
            return HidNative.HidD_GetFeature(_handle, report, report.Length);
        }

        public bool SetFeature(byte[] report)
        {
            return HidNative.HidD_SetFeature(_handle, report, report.Length);
        }

        /// <summary>
        /// 同步收一帧：最多等 timeoutMs 毫秒，没回包返回 null。
        /// （常驻监听线程读到异常就会退出，之后再也收不到东西，所以按需读一律走这里。）
        /// </summary>
        public byte[] ReadOnce(int timeoutMs)
        {
            byte[] result = null;
            Thread th = new Thread(delegate()
            {
                try
                {
                    int len = Info.InputLength > 0 ? Info.InputLength : 64;
                    byte[] buf = new byte[len];
                    int n = _stream.Read(buf, 0, len);
                    if (n > 0)
                    {
                        byte[] copy = new byte[n];
                        Array.Copy(buf, copy, n);
                        result = copy;
                    }
                }
                catch (Exception) { }
            });
            th.IsBackground = true;
            th.Start();
            th.Join(timeoutMs);
            return result;
        }

        public void StartListener(Action<byte[]> onReport)
        {
            if (_running) return;
            _running = true;
            int len = Info.InputLength > 0 ? Info.InputLength : 64;
            _listener = new Thread(delegate()
            {
                byte[] buf = new byte[len];
                while (_running)
                {
                    try
                    {
                        int n = _stream.Read(buf, 0, buf.Length);
                        if (n > 0)
                        {
                            byte[] copy = new byte[n];
                            Array.Copy(buf, copy, n);
                            if (onReport != null) onReport(copy);
                        }
                    }
                    catch (Exception)
                    {
                        break;
                    }
                }
            });
            _listener.IsBackground = true;
            _listener.Start();
        }

        public static string ToHex(byte[] data)
        {
            if (data == null) return "";
            StringBuilder sb = new StringBuilder(data.Length * 3);
            for (int i = 0; i < data.Length; i++)
            {
                if (i > 0) sb.Append(' ');
                sb.Append(data[i].ToString("X2"));
            }
            return sb.ToString();
        }

        public static byte[] FromHex(string text)
        {
            if (text == null) text = "";
            StringBuilder clean = new StringBuilder();
            foreach (char c in text)
            {
                if (Uri.IsHexDigit(c)) clean.Append(c);
                else if (c == 'x' || c == 'X') { } // 允许 0x 前缀
                else if (char.IsWhiteSpace(c) || c == ',' || c == '-' || c == ':') { }
                else throw new FormatException("非法十六进制字符: " + c);
            }
            string s = clean.ToString();
            if (s.Length % 2 == 1) s = "0" + s;
            byte[] result = new byte[s.Length / 2];
            for (int i = 0; i < result.Length; i++)
                result[i] = Convert.ToByte(s.Substring(i * 2, 2), 16);
            return result;
        }

        public void Dispose()
        {
            _running = false;
            try { if (_stream != null) _stream.Close(); } catch (Exception) { }
            try { if (_handle != null && !_handle.IsInvalid) _handle.Close(); } catch (Exception) { }
            _stream = null;
            _handle = null;
        }
    }
}
