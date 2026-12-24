using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace PowerGuard.Daemon
{
    /// <summary>
    /// Extensible hardware abstraction for laptop keyboard backlights.
    /// Standard Windows APIs (HID Lighting & Illumination / Dynamic Lighting LampArray, Usage Page 0x59)
    /// are probed first, followed by cleanly isolated OEM ACPI fallbacks for laptops whose EC does not
    /// expose HID LampArray. Contributors can add OEM providers by implementing this interface.
    /// </summary>
    public interface IKeyboardBacklightProvider
    {
        string ProviderName { get; }
        bool IsSupported { get; }
        /// <summary>Returns current backlight level (0 = Off, >0 = On/Level), or -1 if unavailable.</summary>
        int GetLevel();
        /// <summary>Sets backlight level (0 = Off, >0 = On/Level).</summary>
        bool SetLevel(int level);
    }

    public static class KeyboardBacklightManager
    {
        private static readonly object InitLock = new object();
        private static bool _initialized;
        private static IKeyboardBacklightProvider _active;

        private static IKeyboardBacklightProvider Resolve()
        {
            if (_initialized) return _active;
            lock (InitLock)
            {
                if (_initialized) return _active;
                IKeyboardBacklightProvider[] candidates = new IKeyboardBacklightProvider[]
                {
                    new HidLampArrayBacklightProvider(), // 1. Standard Windows 11 HID LampArray (Usage Page 0x59)
                    new AsusAcpiBacklightProvider()      // 2. Pluggable OEM fallback (ASUS ACPI EC)
                };
                for (int i = 0; i < candidates.Length; i++)
                {
                    try
                    {
                        if (candidates[i].IsSupported)
                        {
                            _active = candidates[i];
                            break;
                        }
                    }
                    catch { }
                }
                _initialized = true;
                return _active;
            }
        }

        public static bool IsSupported { get { return Resolve() != null; } }
        public static string ActiveProviderName { get { IKeyboardBacklightProvider p = Resolve(); return p != null ? p.ProviderName : "None"; } }
        public static int GetLevel() { IKeyboardBacklightProvider p = Resolve(); return p != null ? p.GetLevel() : -1; }
        public static bool SetLevel(int level) { IKeyboardBacklightProvider p = Resolve(); return p != null && p.SetLevel(level); }
    }

    /// <summary>
    /// Standard Windows HID Lighting and Illumination (LampArray, USB HID Usage Page 0x59, Usage 0x01)
    /// provider — works across any Windows 11 Dynamic Lighting compatible keyboard or laptop without
    /// vendor-specific drivers or administrator privileges.
    /// </summary>
    internal sealed class HidLampArrayBacklightProvider : IKeyboardBacklightProvider
    {
        private const ushort UsagePageLighting = 0x0059;
        private const ushort UsageLampArray = 0x0001;
        private const ushort UsageLampRangeUpdateReport = 0x0060;
        private const ushort UsageLampArrayControlReport = 0x0070;

        [StructLayout(LayoutKind.Sequential)]
        private struct SP_DEVICE_INTERFACE_DATA
        {
            public uint cbSize;
            public Guid InterfaceClassGuid;
            public uint Flags;
            public IntPtr Reserved;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct HIDP_CAPS
        {
            public ushort Usage, UsagePage, InputReportByteLength, OutputReportByteLength, FeatureReportByteLength;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 17)] public ushort[] Reserved;
            public ushort NumberLinkCollectionNodes, NumberInputButtonCaps, NumberInputValueCaps, NumberInputDataIndices;
            public ushort NumberOutputButtonCaps, NumberOutputValueCaps, NumberOutputDataIndices;
            public ushort NumberFeatureButtonCaps, NumberFeatureValueCaps, NumberFeatureDataIndices;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct HIDP_VALUE_CAPS
        {
            public ushort UsagePage;
            public byte ReportID;
            [MarshalAs(UnmanagedType.U1)] public bool IsAlias;
            public ushort BitField, LinkCollection, LinkUsage, LinkUsagePage;
            [MarshalAs(UnmanagedType.U1)] public bool IsRange, IsStringRange, IsDesignatorRange, IsAbsolute, HasNull;
            public byte Reserved;
            public ushort BitSize, ReportCount;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 5)] public ushort[] Reserved2;
            public uint UnitsExp, Units;
            public int LogicalMin, LogicalMax, PhysicalMin, PhysicalMax;
            public ushort UsageMin, UsageMax, StringMin, StringMax, DesignatorMin, DesignatorMax, DataIndexMin, DataIndexMax;
        }

        [DllImport("hid.dll")] private static extern void HidD_GetHidGuid(out Guid hidGuid);
        [DllImport("hid.dll", SetLastError = true)][return: MarshalAs(UnmanagedType.Bool)] private static extern bool HidD_GetPreparsedData(IntPtr hDev, out IntPtr preparsed);
        [DllImport("hid.dll", SetLastError = true)][return: MarshalAs(UnmanagedType.Bool)] private static extern bool HidD_FreePreparsedData(IntPtr preparsed);
        [DllImport("hid.dll")] private static extern int HidP_GetCaps(IntPtr preparsed, out HIDP_CAPS caps);
        [DllImport("hid.dll")] private static extern int HidP_GetValueCaps(int reportType, [Out] HIDP_VALUE_CAPS[] valueCaps, ref ushort length, IntPtr preparsed);
        [DllImport("hid.dll", SetLastError = true)][return: MarshalAs(UnmanagedType.Bool)] private static extern bool HidD_SetFeature(IntPtr hDev, byte[] reportBuffer, uint reportBufferLength);

        [DllImport("setupapi.dll", CharSet = CharSet.Auto, SetLastError = true)] private static extern IntPtr SetupDiGetClassDevs(ref Guid cls, IntPtr en, IntPtr hwnd, uint flags);
        [DllImport("setupapi.dll", SetLastError = true)][return: MarshalAs(UnmanagedType.Bool)] private static extern bool SetupDiEnumDeviceInterfaces(IntPtr hDev, IntPtr info, ref Guid cls, uint idx, ref SP_DEVICE_INTERFACE_DATA data);
        [DllImport("setupapi.dll", CharSet = CharSet.Auto, SetLastError = true)][return: MarshalAs(UnmanagedType.Bool)] private static extern bool SetupDiGetDeviceInterfaceDetail(IntPtr hDev, ref SP_DEVICE_INTERFACE_DATA data, IntPtr detail, uint sz, out uint req, IntPtr info);
        [DllImport("setupapi.dll", SetLastError = true)][return: MarshalAs(UnmanagedType.Bool)] private static extern bool SetupDiDestroyDeviceInfoList(IntPtr hDev);

        [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)] private static extern IntPtr CreateFile(string name, uint access, uint share, IntPtr sa, uint disp, uint flags, IntPtr tmpl);
        [DllImport("kernel32.dll", SetLastError = true)][return: MarshalAs(UnmanagedType.Bool)] private static extern bool CloseHandle(IntPtr h);

        private sealed class LampDeviceInfo
        {
            public string DevicePath;
            public byte ControlReportId;
            public byte RangeUpdateReportId;
            public ushort FeatureLen;
        }

        private readonly List<LampDeviceInfo> _devices = new List<LampDeviceInfo>();
        private int _logicalLevel = 1; // 1 = Autonomous/OS controlled, 0 = Forced off

        public string ProviderName { get { return "Windows HID LampArray"; } }
        public bool IsSupported { get { return _devices.Count > 0; } }

        public HidLampArrayBacklightProvider()
        {
            DiscoverDevices();
        }

        private void DiscoverDevices()
        {
            Guid hidGuid;
            HidD_GetHidGuid(out hidGuid);
            IntPtr hInfo = SetupDiGetClassDevs(ref hidGuid, IntPtr.Zero, IntPtr.Zero, 0x12); // DIGCF_PRESENT | DIGCF_DEVICEINTERFACE
            if (hInfo == IntPtr.Zero || hInfo == new IntPtr(-1)) return;
            try
            {
                SP_DEVICE_INTERFACE_DATA did = new SP_DEVICE_INTERFACE_DATA { cbSize = (uint)Marshal.SizeOf(typeof(SP_DEVICE_INTERFACE_DATA)) };
                for (uint idx = 0; SetupDiEnumDeviceInterfaces(hInfo, IntPtr.Zero, ref hidGuid, idx, ref did); idx++)
                {
                    uint req;
                    SetupDiGetDeviceInterfaceDetail(hInfo, ref did, IntPtr.Zero, 0, out req, IntPtr.Zero);
                    if (req == 0) continue;
                    IntPtr detail = Marshal.AllocHGlobal((int)req);
                    try
                    {
                        Marshal.WriteInt32(detail, IntPtr.Size == 8 ? 8 : 6);
                        if (!SetupDiGetDeviceInterfaceDetail(hInfo, ref did, detail, req, out req, IntPtr.Zero)) continue;
                        string path = Marshal.PtrToStringAuto(IntPtr.Add(detail, 4));
                        InspectHidDevice(path);
                    }
                    finally { Marshal.FreeHGlobal(detail); }
                }
            }
            catch { }
            finally { SetupDiDestroyDeviceInfoList(hInfo); }
        }

        private void InspectHidDevice(string path)
        {
            IntPtr h = CreateFile(path, 0xC0000000u, 3u, IntPtr.Zero, 3u, 0u, IntPtr.Zero);
            if (h == IntPtr.Zero || h == new IntPtr(-1)) return;
            try
            {
                IntPtr pp;
                if (!HidD_GetPreparsedData(h, out pp) || pp == IntPtr.Zero) return;
                try
                {
                    HIDP_CAPS caps;
                    if (HidP_GetCaps(pp, out caps) != 0x00110000) return; // HIDP_STATUS_SUCCESS
                    if (caps.UsagePage != UsagePageLighting || caps.Usage != UsageLampArray) return;
                    if (caps.FeatureReportByteLength < 2 || caps.NumberFeatureValueCaps == 0) return;

                    ushort count = caps.NumberFeatureValueCaps;
                    HIDP_VALUE_CAPS[] vcaps = new HIDP_VALUE_CAPS[count];
                    if (HidP_GetValueCaps(2 /* HidP_Feature */, vcaps, ref count, pp) != 0x00110000) return;

                    byte ctrlId = 0, rangeId = 0;
                    for (int i = 0; i < count; i++)
                    {
                        if (vcaps[i].LinkUsage == UsageLampArrayControlReport) ctrlId = vcaps[i].ReportID;
                        else if (vcaps[i].LinkUsage == UsageLampRangeUpdateReport) rangeId = vcaps[i].ReportID;
                    }
                    if (ctrlId != 0 && rangeId != 0)
                    {
                        _devices.Add(new LampDeviceInfo
                        {
                            DevicePath = path,
                            ControlReportId = ctrlId,
                            RangeUpdateReportId = rangeId,
                            FeatureLen = caps.FeatureReportByteLength
                        });
                    }
                }
                finally { HidD_FreePreparsedData(pp); }
            }
            catch { }
            finally { CloseHandle(h); }
        }

        public int GetLevel() { return IsSupported ? _logicalLevel : -1; }

        public bool SetLevel(int level)
        {
            if (!IsSupported) return false;
            bool anyOk = false;
            for (int i = 0; i < _devices.Count; i++)
            {
                LampDeviceInfo dev = _devices[i];
                IntPtr h = CreateFile(dev.DevicePath, 0xC0000000u, 3u, IntPtr.Zero, 3u, 0u, IntPtr.Zero);
                if (h == IntPtr.Zero || h == new IntPtr(-1)) continue;
                try
                {
                    if (level <= 0)
                    {
                        // Take host control (AutonomousMode = 0) and black out all lamps (0..65535 -> RGBI 0,0,0,0)
                        byte[] ctrl = new byte[dev.FeatureLen];
                        ctrl[0] = dev.ControlReportId;
                        ctrl[1] = 0; // AutonomousMode = false
                        HidD_SetFeature(h, ctrl, (uint)ctrl.Length);

                        byte[] range = new byte[dev.FeatureLen];
                        range[0] = dev.RangeUpdateReportId;
                        if (range.Length >= 10)
                        {
                            range[1] = 0x01; // UpdateComplete
                            range[2] = 0x00; range[3] = 0x00; // LampIdStart = 0
                            range[4] = 0xFF; range[5] = 0xFF; // LampIdEnd = max
                            // Bytes 6..9 remain 0 (R=0, G=0, B=0, Intensity=0)
                        }
                        if (HidD_SetFeature(h, range, (uint)range.Length)) anyOk = true;
                    }
                    else
                    {
                        // Hand control back to Windows Dynamic Lighting / firmware (AutonomousMode = 1)
                        byte[] ctrl = new byte[dev.FeatureLen];
                        ctrl[0] = dev.ControlReportId;
                        ctrl[1] = 1; // AutonomousMode = true
                        if (HidD_SetFeature(h, ctrl, (uint)ctrl.Length)) anyOk = true;
                    }
                }
                catch { }
                finally { CloseHandle(h); }
            }
            if (anyOk) _logicalLevel = (level <= 0) ? 0 : 1;
            return anyOk;
        }
    }

    /// <summary>
    /// Optional OEM fallback for laptops exposing the standard ASUS System Control Interface (\\.\ATKACPI)
    /// when HID LampArray is not exposed by firmware.
    /// </summary>
    internal sealed class AsusAcpiBacklightProvider : IKeyboardBacklightProvider
    {
        private const string DevicePath = @"\\.\ATKACPI";
        private const uint IoctlCode = 0x0022240C;
        private const uint MethodDsts = 0x53545344u; // "DSTS"
        private const uint MethodDevs = 0x53564544u; // "DEVS"
        private const uint DevKbdBacklight = 0x00050021u;

        [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        private static extern IntPtr CreateFile(string name, uint access, uint share, IntPtr sa, uint disp, uint flags, IntPtr tmpl);
        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool DeviceIoControl(IntPtr hDev, uint code, byte[] inBuf, uint inSz, byte[] outBuf, uint outSz, out uint ret, IntPtr ov);
        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool CloseHandle(IntPtr h);

        private readonly bool _supported;

        public string ProviderName { get { return "OEM ACPI Backlight (ASUS)"; } }
        public bool IsSupported { get { return _supported; } }

        public AsusAcpiBacklightProvider()
        {
            _supported = GetLevel() >= 0;
        }

        public int GetLevel()
        {
            uint raw;
            if (!CallIoctl(MethodDsts, DevKbdBacklight, false, 0, out raw)) return -1;
            if ((raw & 0x00010000u) == 0) return -1;
            return (int)(raw & 0x03u);
        }

        public bool SetLevel(int level)
        {
            if (!_supported) return false;
            uint clamped = (uint)Math.Max(0, Math.Min(3, level));
            uint res;
            return CallIoctl(MethodDevs, DevKbdBacklight, true, 0x80u | clamped, out res);
        }

        private static bool CallIoctl(uint method, uint deviceId, bool hasArg, uint argVal, out uint result)
        {
            result = 0;
            IntPtr h = CreateFile(DevicePath, 0xC0000000u, 3u, IntPtr.Zero, 3u, 0u, IntPtr.Zero);
            if (h == IntPtr.Zero || h == new IntPtr(-1)) return false;
            try
            {
                byte[] inBuf = new byte[hasArg ? 16 : 12];
                BitConverter.GetBytes(method).CopyTo(inBuf, 0);
                BitConverter.GetBytes(hasArg ? 8u : 4u).CopyTo(inBuf, 4);
                BitConverter.GetBytes(deviceId).CopyTo(inBuf, 8);
                if (hasArg) BitConverter.GetBytes(argVal).CopyTo(inBuf, 12);

                byte[] outBuf = new byte[16];
                uint ret;
                if (!DeviceIoControl(h, IoctlCode, inBuf, (uint)inBuf.Length, outBuf, (uint)outBuf.Length, out ret, IntPtr.Zero))
                    return false;
                if (ret >= 4) result = BitConverter.ToUInt32(outBuf, 0);
                return true;
            }
            catch { return false; }
            finally { CloseHandle(h); }
        }
    }
}
