using System;
using System.Diagnostics;
using System.IO;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Security;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace PowerGuard
{
    public class BatteryTelemetry
    {
        public bool IsOnAC { get; set; }
        public bool IsUnplugged { get; set; }
        public bool HasBattery { get; set; }
        public bool Charging { get; set; }
        public bool Discharging { get; set; }
        public int Percent { get; set; }
        public double ExactPercent { get; set; }
        public uint MaxCapacityMwh { get; set; }
        public uint RemainingCapacityMwh { get; set; }
        public int RateMw { get; set; }
        public double Watts { get; set; }
        public uint EstimatedSeconds { get; set; }
        public int MinutesToThreshold { get; set; }
        public string StatusLabel { get; set; }
    }

    public class BatteryHardwareInfo
    {
        public bool Available { get; set; }
        public uint DesignedCapacityMwh { get; set; }
        public uint FullChargedCapacityMwh { get; set; }
        public double HealthPercent { get; set; }
        public double WearPercent { get; set; }
        public uint CycleCount { get; set; }
        public uint VoltageMv { get; set; }
        public string Chemistry { get; set; }
        public string DeviceName { get; set; }
        public string Manufacturer { get; set; }
    }

    public class WindowsPowerSettings
    {
        public int PowerMode { get; set; } // 0=Efficiency, 1=Balanced, 2=Performance
        public int LidActionAc { get; set; }
        public int LidActionDc { get; set; }
        public int PowerButtonAc { get; set; }
        public int PowerButtonDc { get; set; }
        public int DisplayTimeoutAcMin { get; set; }
        public int DisplayTimeoutDcMin { get; set; }
        public int SleepTimeoutAcMin { get; set; }
        public int SleepTimeoutDcMin { get; set; }
        public int HibernateTimeoutDcMin { get; set; }
        public int AcUnattendedSleepSec { get; set; }
        public int CriticalBatteryPercentDc { get; set; }
        public int CriticalBatteryActionDc { get; set; }
        public int LowBatteryPercentDc { get; set; }
        public bool RequirePasswordOnWake { get; set; }
    }

    public class SystemHealthReport
    {
        public bool IsModernStandby { get; set; }
        public bool WakeTaskEnabled { get; set; }
        public bool StartupTaskEnabled { get; set; }
        public int BatteryHibernateMinutes { get; set; }
        public int AcUnattendedSleepSeconds { get; set; }
        public bool RequirePasswordOnWake { get; set; }
    }

    public sealed class PowerNotificationRegistration : IDisposable
    {
        private IntPtr _hAcdc, _hBattery, _hDisplay, _hLid, _hSaver, _hSuspend;

        public PowerNotificationRegistration(IntPtr hwnd)
        {
            Guid gAcdc = PowerEngine.GUID_ACDC_POWER_SOURCE;
            Guid gBat = PowerEngine.GUID_BATTERY_PERCENTAGE_REMAINING;
            Guid gDisp = PowerEngine.GUID_CONSOLE_DISPLAY_STATE;
            Guid gLid = PowerEngine.GUID_LIDSWITCH_STATE_CHANGE;
            Guid gSaver = PowerEngine.GUID_POWER_SAVING_STATUS;

            _hAcdc = PowerEngine.RegisterPowerSettingNotification(hwnd, ref gAcdc, 0);
            _hBattery = PowerEngine.RegisterPowerSettingNotification(hwnd, ref gBat, 0);
            _hDisplay = PowerEngine.RegisterPowerSettingNotification(hwnd, ref gDisp, 0);
            _hLid = PowerEngine.RegisterPowerSettingNotification(hwnd, ref gLid, 0);
            _hSaver = PowerEngine.RegisterPowerSettingNotification(hwnd, ref gSaver, 0);
            _hSuspend = PowerEngine.RegisterSuspendResumeNotification(hwnd, 0);
        }

        public void Dispose()
        {
            if (_hAcdc != IntPtr.Zero) { PowerEngine.UnregisterPowerSettingNotification(_hAcdc); _hAcdc = IntPtr.Zero; }
            if (_hBattery != IntPtr.Zero) { PowerEngine.UnregisterPowerSettingNotification(_hBattery); _hBattery = IntPtr.Zero; }
            if (_hDisplay != IntPtr.Zero) { PowerEngine.UnregisterPowerSettingNotification(_hDisplay); _hDisplay = IntPtr.Zero; }
            if (_hLid != IntPtr.Zero) { PowerEngine.UnregisterPowerSettingNotification(_hLid); _hLid = IntPtr.Zero; }
            if (_hSaver != IntPtr.Zero) { PowerEngine.UnregisterPowerSettingNotification(_hSaver); _hSaver = IntPtr.Zero; }
            if (_hSuspend != IntPtr.Zero) { PowerEngine.UnregisterSuspendResumeNotification(_hSuspend); _hSuspend = IntPtr.Zero; }
        }
    }

    public static class PowerEngine
    {
        public const string MonitorTaskName = "BatteryAutoSleep_Monitor";
        public const string WakeTaskName = "BatteryAutoSleep_WakeOnAC";

        // Broadcast & Power Setting GUIDs
        public const int WM_POWERBROADCAST = 0x0218;
        public const int PBT_APMRESUMESUSPEND = 0x0007;
        public const int PBT_APMRESUMEAUTOMATIC = 0x0012;
        public const int PBT_POWERSETTINGCHANGE = 0x8013;

        public static readonly Guid GUID_ACDC_POWER_SOURCE = new Guid("5d3e9a59-e9d5-4b00-a6bd-ff34ff516548");
        public static readonly Guid GUID_BATTERY_PERCENTAGE_REMAINING = new Guid("a7ad8041-b45a-4cae-87a3-eecbb468a9e1");
        public static readonly Guid GUID_CONSOLE_DISPLAY_STATE = new Guid("6fe69556-704a-47a0-8f24-c28d936fda47");
        public static readonly Guid GUID_LIDSWITCH_STATE_CHANGE = new Guid("ba3e0f4d-b817-4094-a2d1-d56379e6a0f3");
        public static readonly Guid GUID_POWER_SAVING_STATUS = new Guid("e00958c0-c213-4ace-ac77-fecced2eeea5");

        // Windows 11 Power Mode Overlay GUIDs
        private static readonly Guid OVERLAY_BETTER_BATTERY = new Guid("961cc777-2547-4f9d-8174-7d86181b8a7a");
        private static readonly Guid OVERLAY_BALANCED = Guid.Empty;
        private static readonly Guid OVERLAY_BEST_PERFORMANCE = new Guid("ded574b5-45a0-4f42-8737-46345c09c238");

        // Power Subgroup & Setting GUIDs
        private static readonly Guid GUID_SUB_NONE = new Guid("fea3413e-7e05-4911-9a71-700331f1c294");
        private static readonly Guid GUID_CONSOLELOCK = new Guid("0e796bdb-100d-47d6-a2d5-f7d2daa51f51");
        private static readonly Guid GUID_SUB_VIDEO = new Guid("7516b95f-f776-4464-8c53-06167f40cc99");
        private static readonly Guid GUID_VIDEOIDLE = new Guid("3c0bc021-c8a8-4e07-a973-6b14cbcb2b7e");
        private static readonly Guid GUID_SUB_SLEEP = new Guid("238c9fa8-0aad-41ed-83f4-97be242c8f20");
        private static readonly Guid GUID_STANDBYIDLE = new Guid("29f6c1db-86da-48c5-9fdb-f2b67b1f44da");
        private static readonly Guid GUID_HIBERNATEIDLE = new Guid("9d7815a6-7ee4-497e-8888-515a05f02364");
        private static readonly Guid GUID_UNATTENDSLEEP = new Guid("7bc4a2f9-d8fc-4469-b07b-33eb785aaca0");
        private static readonly Guid GUID_SUB_BUTTONS = new Guid("4f971e89-eebd-4455-a8de-9e59040e7347");
        private static readonly Guid GUID_LIDACTION = new Guid("5ca83367-6e45-459f-a27b-476b1d01c936");
        private static readonly Guid GUID_PBUTTONACTION = new Guid("7648efa3-dd9c-4e3e-b566-50f929386280");
        private static readonly Guid GUID_SUB_BATTERY = new Guid("e73a048d-bf27-4f12-9731-8b2076e8891f");
        private static readonly Guid GUID_BATLEVELCRIT = new Guid("9a66d8d7-4ff7-4ef9-b5a2-5a326ca2a469");
        private static readonly Guid GUID_BATACTIONCRIT = new Guid("637ea02f-bbcb-4015-8e2c-a1c7b9c0b546");
        private static readonly Guid GUID_BATLEVELLOW = new Guid("8183ba9a-e910-48da-8769-14ae6dc1170a");
        private static readonly Guid GUID_DEVCLASS_BATTERY = new Guid("72631e54-78a4-11d0-bcf7-00aa00b7b32a");

        private const int SystemBatteryStateLevel = 5;
        private const uint STATUS_SUCCESS = 0;
        private const int PowerRequestDisplayRequired = 0;
        private const int PowerRequestSystemRequired = 1;
        private const int PowerRequestExecutionRequired = 3;

        private const uint INPUT_MOUSE = 0;
        private const uint MOUSEEVENTF_MOVE = 0x0001;
        private const uint WM_SYSCOMMAND = 0x0112;
        private const int SC_MONITORPOWER = 0xF170;
        private const int MONITOR_OFF = 2;
        private const int MONITOR_ON = -1;
        private const uint SMTO_ABORTIFHUNG = 0x0002;
        private static readonly IntPtr HWND_BROADCAST = new IntPtr(0xFFFF);

        // Windows 11 DWM Liquid Glass Attributes
        private const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;
        private const int DWMWA_WINDOW_CORNER_PREFERENCE = 33;
        private const int DWMWA_BORDER_COLOR = 34;
        private const int DWMWA_SYSTEMBACKDROP_TYPE = 38;
        private const int GWL_STYLE = -16;
        private const int WS_SYSMENU = 0x00080000;
        private const uint SWP_NOSIZE = 0x0001;
        private const uint SWP_NOMOVE = 0x0002;
        private const uint SWP_NOZORDER = 0x0004;
        private const uint SWP_FRAMECHANGED = 0x0020;

        [StructLayout(LayoutKind.Sequential)]
        private struct MARGINS { public int Left, Right, Top, Bottom; }

        [StructLayout(LayoutKind.Sequential)]
        private struct SYSTEM_BATTERY_STATE
        {
            [MarshalAs(UnmanagedType.I1)] public bool AcOnLine;
            [MarshalAs(UnmanagedType.I1)] public bool BatteryPresent;
            [MarshalAs(UnmanagedType.I1)] public bool Charging;
            [MarshalAs(UnmanagedType.I1)] public bool Discharging;
            public byte Spare1, Spare2, Spare3, Spare4;
            public uint MaxCapacity;
            public uint RemainingCapacity;
            public int Rate;
            public uint EstimatedTime;
            public uint DefaultAlert1;
            public uint DefaultAlert2;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct SYSTEM_POWER_CAPABILITIES
        {
            [MarshalAs(UnmanagedType.U1)] public bool PowerButtonPresent, SleepButtonPresent, LidPresent;
            [MarshalAs(UnmanagedType.U1)] public bool SystemS1, SystemS2, SystemS3, SystemS4, SystemS5;
            [MarshalAs(UnmanagedType.U1)] public bool HiberFilePresent, FullWake, VideoDimPresent, ApmPresent, UpsPresent;
            [MarshalAs(UnmanagedType.U1)] public bool ThermalControl, ProcessorThrottle;
            public byte ProcessorMinThrottle, ProcessorMaxThrottle;
            [MarshalAs(UnmanagedType.U1)] public bool FastSystemS4, Hiberboot, WakeAlarmPresent, AoAc;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 128)] public byte[] Rest;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct REASON_CONTEXT
        {
            public uint Version;
            public uint Flags;
            [MarshalAs(UnmanagedType.LPWStr)] public string SimpleReasonString;
            public IntPtr Pad1, Pad2;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct POWERBROADCAST_SETTING_HEADER
        {
            public Guid PowerSetting;
            public uint DataLength;
            public int Data;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct SP_DEVICE_INTERFACE_DATA { public uint cbSize; public Guid InterfaceClassGuid; public uint Flags; public IntPtr Reserved; }

        [StructLayout(LayoutKind.Sequential)]
        private struct BATTERY_QUERY_INFORMATION { public uint BatteryTag; public int InformationLevel; public int AtRate; }

        [StructLayout(LayoutKind.Sequential)]
        private struct BATTERY_INFORMATION
        {
            public uint Capabilities;
            public byte Technology;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 3)] public byte[] Reserved;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 4)] public byte[] Chemistry;
            public uint DesignedCapacity, FullChargedCapacity, DefaultAlert1, DefaultAlert2, CriticalBias, CycleCount;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct BATTERY_WAIT_STATUS { public uint BatteryTag, Timeout, PowerState, LowCapacity, HighCapacity; }

        [StructLayout(LayoutKind.Sequential)]
        private struct BATTERY_STATUS { public uint PowerState, Capacity, Voltage; public int Rate; }

        [StructLayout(LayoutKind.Sequential)]
        private struct INPUT { public uint type; public MOUSEINPUT mi; }

        [StructLayout(LayoutKind.Sequential)]
        private struct MOUSEINPUT { public int dx, dy; public uint mouseData, dwFlags, time; public IntPtr dwExtraInfo; }

        [StructLayout(LayoutKind.Sequential)]
        private struct LASTINPUTINFO { public uint cbSize, dwTime; }

        [DllImport("kernel32.dll", SetLastError = true)] private static extern IntPtr PowerCreateRequest(ref REASON_CONTEXT Context);
        [DllImport("kernel32.dll", SetLastError = true)][return: MarshalAs(UnmanagedType.Bool)] private static extern bool PowerSetRequest(IntPtr h, int type);
        [DllImport("kernel32.dll", SetLastError = true)][return: MarshalAs(UnmanagedType.Bool)] private static extern bool PowerClearRequest(IntPtr h, int type);
        [DllImport("kernel32.dll", SetLastError = true)][return: MarshalAs(UnmanagedType.Bool)] private static extern bool CloseHandle(IntPtr h);
        [DllImport("kernel32.dll", SetLastError = true)] private static extern IntPtr LocalFree(IntPtr hMem);
        [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)] private static extern IntPtr CreateFile(string name, uint access, uint share, IntPtr sa, uint disp, uint flags, IntPtr tmpl);
        [DllImport("kernel32.dll", SetLastError = true)][return: MarshalAs(UnmanagedType.Bool)] private static extern bool DeviceIoControl(IntPtr hDev, uint code, IntPtr inBuf, uint inSz, IntPtr outBuf, uint outSz, out uint ret, IntPtr ov);
        [DllImport("psapi.dll", SetLastError = true)][return: MarshalAs(UnmanagedType.Bool)] private static extern bool EmptyWorkingSet(IntPtr hProcess);

        [DllImport("setupapi.dll", CharSet = CharSet.Auto, SetLastError = true)] private static extern IntPtr SetupDiGetClassDevs(ref Guid cls, IntPtr en, IntPtr hwnd, uint flags);
        [DllImport("setupapi.dll", SetLastError = true)][return: MarshalAs(UnmanagedType.Bool)] private static extern bool SetupDiEnumDeviceInterfaces(IntPtr hDev, IntPtr info, ref Guid cls, uint idx, ref SP_DEVICE_INTERFACE_DATA data);
        [DllImport("setupapi.dll", CharSet = CharSet.Auto, SetLastError = true)][return: MarshalAs(UnmanagedType.Bool)] private static extern bool SetupDiGetDeviceInterfaceDetail(IntPtr hDev, ref SP_DEVICE_INTERFACE_DATA data, IntPtr detail, uint sz, out uint req, IntPtr info);
        [DllImport("setupapi.dll", SetLastError = true)][return: MarshalAs(UnmanagedType.Bool)] private static extern bool SetupDiDestroyDeviceInfoList(IntPtr hDev);

        [DllImport("user32.dll", SetLastError = true)] public static extern IntPtr RegisterPowerSettingNotification(IntPtr hRecipient, ref Guid guid, int flags);
        [DllImport("user32.dll", SetLastError = true)][return: MarshalAs(UnmanagedType.Bool)] public static extern bool UnregisterPowerSettingNotification(IntPtr handle);
        [DllImport("user32.dll", SetLastError = true)] public static extern IntPtr RegisterSuspendResumeNotification(IntPtr hRecipient, int flags);
        [DllImport("user32.dll", SetLastError = true)][return: MarshalAs(UnmanagedType.Bool)] public static extern bool UnregisterSuspendResumeNotification(IntPtr handle);
        [DllImport("user32.dll", SetLastError = true)][return: MarshalAs(UnmanagedType.Bool)] private static extern bool GetLastInputInfo(ref LASTINPUTINFO plii);
        [DllImport("user32.dll", SetLastError = true)] private static extern uint SendInput(uint nInputs, INPUT[] pInputs, int cbSize);
        [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Auto)] private static extern IntPtr SendMessageTimeout(IntPtr hWnd, uint Msg, IntPtr wParam, IntPtr lParam, uint fuFlags, uint uTimeout, out IntPtr lpdwResult);
        [DllImport("user32.dll", SetLastError = true)][return: MarshalAs(UnmanagedType.Bool)] public static extern bool DestroyIcon(IntPtr hIcon);
        [DllImport("user32.dll", SetLastError = true)][return: MarshalAs(UnmanagedType.Bool)] public static extern bool LockWorkStation();
        [DllImport("user32.dll", SetLastError = true)] private static extern int GetWindowLong(IntPtr hWnd, int nIndex);
        [DllImport("user32.dll", SetLastError = true)] private static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);
        [DllImport("user32.dll", SetLastError = true)][return: MarshalAs(UnmanagedType.Bool)] private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);

        [DllImport("dwmapi.dll", PreserveSig = true)] private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);
        [DllImport("dwmapi.dll", PreserveSig = true)] private static extern int DwmExtendFrameIntoClientArea(IntPtr hwnd, ref MARGINS pMarInset);

        [DllImport("powrprof.dll", SetLastError = true)] private static extern uint CallNtPowerInformation(int level, IntPtr inBuf, uint inSz, IntPtr outBuf, uint outSz);
        [DllImport("powrprof.dll", SetLastError = true)][return: MarshalAs(UnmanagedType.Bool)] private static extern bool GetPwrCapabilities(out SYSTEM_POWER_CAPABILITIES caps);
        [DllImport("powrprof.dll")] private static extern uint PowerGetActiveScheme(IntPtr root, out IntPtr activeGuid);
        [DllImport("powrprof.dll")] private static extern uint PowerReadACValueIndex(IntPtr root, IntPtr scheme, ref Guid sub, ref Guid setting, out uint val);
        [DllImport("powrprof.dll")] private static extern uint PowerReadDCValueIndex(IntPtr root, IntPtr scheme, ref Guid sub, ref Guid setting, out uint val);
        [DllImport("powrprof.dll")] private static extern uint PowerGetEffectiveOverlayScheme(out Guid effectiveOverlay);
        [DllImport("powrprof.dll")] private static extern uint PowerSetActiveOverlayScheme(Guid overlayGuid);

        private static readonly object PowerReqLock = new object();
        private static IntPtr _powerReqHandle = IntPtr.Zero;
        private static bool _reqDisplayHeld, _reqSystemHeld, _reqExecHeld;
        private static string _activePowerReqMode = "None";

        public static string ActivePowerRequestMode
        {
            get { lock (PowerReqLock) { return _activePowerReqMode; } }
        }

        /// <summary>
        /// Applies native Windows 11 Liquid Glass (Acrylic / Mica / Solid) full-frame DWM backdrop.
        /// </summary>
        public static void ApplyLiquidGlassBackdrop(IntPtr hwnd, string style)
        {
            try
            {
                // Strip WS_SYSMENU so Windows 11 DWM never draws ghost native min/max/close glyphs behind our custom glass caption buttons
                int winStyle = GetWindowLong(hwnd, GWL_STYLE);
                if ((winStyle & WS_SYSMENU) != 0)
                {
                    SetWindowLong(hwnd, GWL_STYLE, winStyle & ~WS_SYSMENU);
                    SetWindowPos(hwnd, IntPtr.Zero, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOZORDER | SWP_FRAMECHANGED);
                }

                int dark = 1;
                DwmSetWindowAttribute(hwnd, DWMWA_USE_IMMERSIVE_DARK_MODE, ref dark, sizeof(int));

                int round = 2; // DWMWCP_ROUND
                DwmSetWindowAttribute(hwnd, DWMWA_WINDOW_CORNER_PREFERENCE, ref round, sizeof(int));

                // Luminous subtle glass border #475A78 -> 0x00785A47
                int borderColor = 0x00785A47;
                DwmSetWindowAttribute(hwnd, DWMWA_BORDER_COLOR, ref borderColor, sizeof(int));

                MARGINS margins = new MARGINS { Left = -1, Right = -1, Top = -1, Bottom = -1 };
                DwmExtendFrameIntoClientArea(hwnd, ref margins);

                int backdropType = 3; // DWMSBT_TRANSIENTWINDOW (Acrylic Liquid Glass Blur)
                if (style == "Mica") backdropType = 2; // DWMSBT_MAINWINDOW
                else if (style == "Solid") backdropType = 1; // DWMSBT_NONE
                DwmSetWindowAttribute(hwnd, DWMWA_SYSTEMBACKDROP_TYPE, ref backdropType, sizeof(int));
            }
            catch
            {
            }
        }

        public static void TrimMemory()
        {
            try
            {
                GC.Collect(GC.MaxGeneration, GCCollectionMode.Optimized);
                EmptyWorkingSet(Process.GetCurrentProcess().Handle);
            }
            catch { }
        }

        public static uint GetLastInputTick()
        {
            LASTINPUTINFO lii = new LASTINPUTINFO { cbSize = (uint)Marshal.SizeOf(typeof(LASTINPUTINFO)) };
            return GetLastInputInfo(ref lii) ? lii.dwTime : 0;
        }

        public static bool IsModernStandby()
        {
            try
            {
                SYSTEM_POWER_CAPABILITIES caps;
                if (GetPwrCapabilities(out caps)) return caps.AoAc && !caps.SystemS3;
            }
            catch { }
            return false;
        }

        public static BatteryTelemetry GetBatteryTelemetry(int sleepThresholdPercent)
        {
            BatteryTelemetry t = new BatteryTelemetry { MinutesToThreshold = -1 };
            int sz = Marshal.SizeOf(typeof(SYSTEM_BATTERY_STATE));
            IntPtr ptr = Marshal.AllocHGlobal(sz);
            try
            {
                if (CallNtPowerInformation(SystemBatteryStateLevel, IntPtr.Zero, 0, ptr, (uint)sz) == STATUS_SUCCESS)
                {
                    SYSTEM_BATTERY_STATE bs = (SYSTEM_BATTERY_STATE)Marshal.PtrToStructure(ptr, typeof(SYSTEM_BATTERY_STATE));
                    t.IsOnAC = bs.AcOnLine;
                    t.IsUnplugged = !bs.AcOnLine;
                    t.HasBattery = bs.BatteryPresent && bs.MaxCapacity > 0;
                    t.Charging = bs.Charging;
                    t.Discharging = bs.Discharging;
                    t.MaxCapacityMwh = bs.MaxCapacity;
                    t.RemainingCapacityMwh = bs.RemainingCapacity;
                    t.RateMw = bs.Rate;
                    t.Watts = bs.Rate / 1000.0;
                    t.EstimatedSeconds = bs.EstimatedTime;

                    if (t.HasBattery)
                    {
                        double exact = Math.Max(0.0, Math.Min(100.0, (100.0 * bs.RemainingCapacity) / bs.MaxCapacity));
                        t.ExactPercent = exact;
                        t.Percent = (int)Math.Round(exact);

                        if (t.IsUnplugged && bs.Rate < -300 && t.Percent > sleepThresholdPercent)
                        {
                            double targetMwh = bs.MaxCapacity * (sleepThresholdPercent / 100.0);
                            double usableMwh = Math.Max(0.0, bs.RemainingCapacity - targetMwh);
                            int mins = (int)Math.Round((usableMwh / Math.Abs((double)bs.Rate)) * 60.0);
                            if (mins >= 0 && mins < 48 * 60) t.MinutesToThreshold = mins;
                        }
                        else if (t.IsUnplugged && bs.EstimatedTime > 0 && bs.EstimatedTime < 48 * 3600 && t.Percent > sleepThresholdPercent)
                        {
                            double frac = (exact - sleepThresholdPercent) / Math.Max(1.0, exact);
                            if (frac > 0) t.MinutesToThreshold = (int)Math.Round((bs.EstimatedTime * frac) / 60.0);
                        }
                    }

                    if (t.IsOnAC)
                    {
                        if (!t.HasBattery) t.StatusLabel = "AC Power";
                        else if (t.Charging && t.RateMw > 300) t.StatusLabel = string.Format("Charging · +{0:0.0} W", t.Watts);
                        else if (t.Charging) t.StatusLabel = "Charging";
                        else if (t.Percent >= 99) t.StatusLabel = "Fully Charged";
                        else t.StatusLabel = "Plugged In · Holding";
                    }
                    else
                    {
                        t.StatusLabel = (t.RateMw < -300)
                            ? string.Format("On Battery · {0:0.0} W", t.Watts)
                            : "On Battery";
                    }
                    return t;
                }
            }
            catch { }
            finally { Marshal.FreeHGlobal(ptr); }

            PowerStatus ps = SystemInformation.PowerStatus;
            t.IsOnAC = (ps.PowerLineStatus == PowerLineStatus.Online);
            t.IsUnplugged = (ps.PowerLineStatus == PowerLineStatus.Offline);
            t.HasBattery = ps.BatteryLifePercent >= 0f && ps.BatteryLifePercent <= 1.0f;
            t.Percent = t.HasBattery ? (int)Math.Round(ps.BatteryLifePercent * 100.0) : -1;
            t.ExactPercent = t.Percent;
            t.StatusLabel = t.IsOnAC ? "Plugged In" : "On Battery";
            return t;
        }

        /// <summary>
        /// Direct kernel IOCTL battery probe (Design Capacity, Health %, Chemistry, Voltage, Cycle Count, Model) — no admin needed!
        /// </summary>
        public static BatteryHardwareInfo GetBatteryHardwareInfo()
        {
            BatteryHardwareInfo info = new BatteryHardwareInfo
            {
                Chemistry = "LIon",
                DeviceName = "System Battery",
                Manufacturer = "Unknown"
            };

            Guid g = GUID_DEVCLASS_BATTERY;
            IntPtr hDev = SetupDiGetClassDevs(ref g, IntPtr.Zero, IntPtr.Zero, 0x12);
            if (hDev == IntPtr.Zero || hDev == new IntPtr(-1)) return info;

            try
            {
                SP_DEVICE_INTERFACE_DATA did = new SP_DEVICE_INTERFACE_DATA { cbSize = (uint)Marshal.SizeOf(typeof(SP_DEVICE_INTERFACE_DATA)) };
                if (!SetupDiEnumDeviceInterfaces(hDev, IntPtr.Zero, ref g, 0, ref did)) return info;

                uint reqSize;
                SetupDiGetDeviceInterfaceDetail(hDev, ref did, IntPtr.Zero, 0, out reqSize, IntPtr.Zero);
                IntPtr detailBuf = Marshal.AllocHGlobal((int)reqSize);
                try
                {
                    Marshal.WriteInt32(detailBuf, IntPtr.Size == 8 ? 8 : 6);
                    if (!SetupDiGetDeviceInterfaceDetail(hDev, ref did, detailBuf, reqSize, out reqSize, IntPtr.Zero)) return info;
                    string devPath = Marshal.PtrToStringAuto(IntPtr.Add(detailBuf, 4));

                    IntPtr hBat = CreateFile(devPath, 0xC0000000, 3, IntPtr.Zero, 3, 0, IntPtr.Zero);
                    if (hBat == new IntPtr(-1)) return info;

                    try
                    {
                        uint ret;
                        IntPtr pIn = Marshal.AllocHGlobal(4); Marshal.WriteInt32(pIn, 0);
                        IntPtr pOut = Marshal.AllocHGlobal(4);
                        bool okTag = DeviceIoControl(hBat, 0x294040, pIn, 4, pOut, 4, out ret, IntPtr.Zero);
                        uint tag = (uint)Marshal.ReadInt32(pOut);
                        Marshal.FreeHGlobal(pIn); Marshal.FreeHGlobal(pOut);
                        if (!okTag || tag == 0) return info;

                        // Level 0 = BatteryInformation
                        BATTERY_QUERY_INFORMATION bqi = new BATTERY_QUERY_INFORMATION { BatteryTag = tag, InformationLevel = 0 };
                        int bqiSz = Marshal.SizeOf(typeof(BATTERY_QUERY_INFORMATION));
                        int biSz = Marshal.SizeOf(typeof(BATTERY_INFORMATION));
                        IntPtr pBqi = Marshal.AllocHGlobal(bqiSz); Marshal.StructureToPtr(bqi, pBqi, false);
                        IntPtr pBi = Marshal.AllocHGlobal(biSz);
                        if (DeviceIoControl(hBat, 0x294044, pBqi, (uint)bqiSz, pBi, (uint)biSz, out ret, IntPtr.Zero))
                        {
                            BATTERY_INFORMATION bi = (BATTERY_INFORMATION)Marshal.PtrToStructure(pBi, typeof(BATTERY_INFORMATION));
                            info.Available = true;
                            info.DesignedCapacityMwh = bi.DesignedCapacity;
                            info.FullChargedCapacityMwh = bi.FullChargedCapacity;
                            info.CycleCount = bi.CycleCount;
                            if (bi.DesignedCapacity > 0)
                            {
                                info.HealthPercent = Math.Min(100.0, (100.0 * bi.FullChargedCapacity) / bi.DesignedCapacity);
                                info.WearPercent = Math.Max(0.0, 100.0 - info.HealthPercent);
                            }
                            string chem = Encoding.ASCII.GetString(bi.Chemistry).Trim('\0').Trim();
                            if (!string.IsNullOrEmpty(chem)) info.Chemistry = chem;
                        }
                        Marshal.FreeHGlobal(pBqi); Marshal.FreeHGlobal(pBi);

                        // Device Name (Level 4) & Manufacturer (Level 6)
                        string devName = QueryBatteryString(hBat, tag, 4);
                        if (!string.IsNullOrEmpty(devName)) info.DeviceName = devName;
                        string mfr = QueryBatteryString(hBat, tag, 6);
                        if (!string.IsNullOrEmpty(mfr)) info.Manufacturer = mfr;

                        // Status (Voltage)
                        BATTERY_WAIT_STATUS bws = new BATTERY_WAIT_STATUS { BatteryTag = tag };
                        int bwsSz = Marshal.SizeOf(typeof(BATTERY_WAIT_STATUS));
                        int bsSz = Marshal.SizeOf(typeof(BATTERY_STATUS));
                        IntPtr pBws = Marshal.AllocHGlobal(bwsSz); Marshal.StructureToPtr(bws, pBws, false);
                        IntPtr pBs = Marshal.AllocHGlobal(bsSz);
                        if (DeviceIoControl(hBat, 0x29404C, pBws, (uint)bwsSz, pBs, (uint)bsSz, out ret, IntPtr.Zero))
                        {
                            BATTERY_STATUS bs = (BATTERY_STATUS)Marshal.PtrToStructure(pBs, typeof(BATTERY_STATUS));
                            info.VoltageMv = bs.Voltage;
                        }
                        Marshal.FreeHGlobal(pBws); Marshal.FreeHGlobal(pBs);
                    }
                    finally { CloseHandle(hBat); }
                }
                finally { Marshal.FreeHGlobal(detailBuf); }
            }
            catch { }
            finally { SetupDiDestroyDeviceInfoList(hDev); }

            return info;
        }

        private static string QueryBatteryString(IntPtr hBat, uint tag, int level)
        {
            BATTERY_QUERY_INFORMATION bqi = new BATTERY_QUERY_INFORMATION { BatteryTag = tag, InformationLevel = level };
            int bqiSz = Marshal.SizeOf(typeof(BATTERY_QUERY_INFORMATION));
            IntPtr pBqi = Marshal.AllocHGlobal(bqiSz); Marshal.StructureToPtr(bqi, pBqi, false);
            IntPtr pStr = Marshal.AllocHGlobal(256);
            try
            {
                uint ret;
                if (DeviceIoControl(hBat, 0x294044, pBqi, (uint)bqiSz, pStr, 256, out ret, IntPtr.Zero) && ret > 0)
                {
                    return (Marshal.PtrToStringUni(pStr) ?? string.Empty).Trim();
                }
            }
            catch { }
            finally { Marshal.FreeHGlobal(pBqi); Marshal.FreeHGlobal(pStr); }
            return string.Empty;
        }

        public static int GetWindowsPowerMode()
        {
            try
            {
                Guid ov;
                if (PowerGetEffectiveOverlayScheme(out ov) == 0)
                {
                    if (ov == OVERLAY_BETTER_BATTERY) return 0; // Efficiency
                    if (ov == OVERLAY_BEST_PERFORMANCE) return 2; // Performance
                    return 1; // Balanced
                }
            }
            catch { }
            return 1;
        }

        public static bool SetWindowsPowerMode(int mode)
        {
            try
            {
                Guid target = OVERLAY_BALANCED;
                if (mode == 0) target = OVERLAY_BETTER_BATTERY;
                else if (mode == 2) target = OVERLAY_BEST_PERFORMANCE;
                return PowerSetActiveOverlayScheme(target) == 0;
            }
            catch { return false; }
        }

        public static WindowsPowerSettings GetAllWindowsPowerSettings()
        {
            WindowsPowerSettings s = new WindowsPowerSettings();
            s.PowerMode = GetWindowsPowerMode();
            uint v;
            s.LidActionAc = TryReadPowerSetting(GUID_SUB_BUTTONS, GUID_LIDACTION, true, out v) ? (int)v : 0;
            s.LidActionDc = TryReadPowerSetting(GUID_SUB_BUTTONS, GUID_LIDACTION, false, out v) ? (int)v : 1;
            s.PowerButtonAc = TryReadPowerSetting(GUID_SUB_BUTTONS, GUID_PBUTTONACTION, true, out v) ? (int)v : 1;
            s.PowerButtonDc = TryReadPowerSetting(GUID_SUB_BUTTONS, GUID_PBUTTONACTION, false, out v) ? (int)v : 1;

            s.DisplayTimeoutAcMin = TryReadPowerSetting(GUID_SUB_VIDEO, GUID_VIDEOIDLE, true, out v) ? SecToMin(v) : 0;
            s.DisplayTimeoutDcMin = TryReadPowerSetting(GUID_SUB_VIDEO, GUID_VIDEOIDLE, false, out v) ? SecToMin(v) : 3;
            s.SleepTimeoutAcMin = TryReadPowerSetting(GUID_SUB_SLEEP, GUID_STANDBYIDLE, true, out v) ? SecToMin(v) : 0;
            s.SleepTimeoutDcMin = TryReadPowerSetting(GUID_SUB_SLEEP, GUID_STANDBYIDLE, false, out v) ? SecToMin(v) : 3;
            s.HibernateTimeoutDcMin = TryReadPowerSetting(GUID_SUB_SLEEP, GUID_HIBERNATEIDLE, false, out v) ? SecToMin(v) : 0;
            s.AcUnattendedSleepSec = TryReadPowerSetting(GUID_SUB_SLEEP, GUID_UNATTENDSLEEP, true, out v) ? (int)v : 0;

            s.CriticalBatteryPercentDc = TryReadPowerSetting(GUID_SUB_BATTERY, GUID_BATLEVELCRIT, false, out v) ? (int)v : 15;
            s.CriticalBatteryActionDc = TryReadPowerSetting(GUID_SUB_BATTERY, GUID_BATACTIONCRIT, false, out v) ? (int)v : 2;
            s.LowBatteryPercentDc = TryReadPowerSetting(GUID_SUB_BATTERY, GUID_BATLEVELLOW, false, out v) ? (int)v : 25;
            s.RequirePasswordOnWake = GetRequirePasswordOnWake();
            return s;
        }

        private static int SecToMin(uint sec) { return (sec == 0) ? 0 : (int)Math.Round(sec / 60.0); }

        public static bool SetPowerValue(string subgroupAlias, string settingAlias, bool isAc, int value)
        {
            string cmd = isAc ? "/setacvalueindex" : "/setdcvalueindex";
            int ec1, ec2;
            RunHiddenCommand("powercfg.exe", string.Format("{0} SCHEME_CURRENT {1} {2} {3}", cmd, subgroupAlias, settingAlias, value), out ec1);
            RunHiddenCommand("powercfg.exe", "/setactive SCHEME_CURRENT", out ec2);
            return ec1 == 0 && ec2 == 0;
        }

        public static void SetKeepAwake(bool enabled, string mode)
        {
            lock (PowerReqLock)
            {
                if (!enabled) { ReleasePowerRequestLocked(); return; }
                string desired = (mode == "Execution") ? "Execution" : "Display";
                if (_powerReqHandle != IntPtr.Zero && _activePowerReqMode == desired) return;

                ReleasePowerRequestLocked();

                REASON_CONTEXT ctx = new REASON_CONTEXT
                {
                    Version = 0,
                    Flags = 1,
                    SimpleReasonString = (desired == "Display")
                        ? "PowerGuard: Keeping system and display awake on AC power"
                        : "PowerGuard: Keeping background execution active on AC power"
                };

                _powerReqHandle = PowerCreateRequest(ref ctx);
                if (_powerReqHandle == IntPtr.Zero || _powerReqHandle == new IntPtr(-1))
                {
                    _powerReqHandle = IntPtr.Zero;
                    return;
                }

                if (desired == "Display")
                {
                    _reqDisplayHeld = PowerSetRequest(_powerReqHandle, PowerRequestDisplayRequired);
                    _reqSystemHeld = PowerSetRequest(_powerReqHandle, PowerRequestSystemRequired);
                    _reqExecHeld = PowerSetRequest(_powerReqHandle, PowerRequestExecutionRequired);
                }
                else
                {
                    _reqExecHeld = PowerSetRequest(_powerReqHandle, PowerRequestExecutionRequired);
                    _reqSystemHeld = PowerSetRequest(_powerReqHandle, PowerRequestSystemRequired);
                }
                _activePowerReqMode = desired;
            }
        }

        public static void DisposePowerRequest()
        {
            lock (PowerReqLock) { ReleasePowerRequestLocked(); }
        }

        private static void ReleasePowerRequestLocked()
        {
            if (_powerReqHandle != IntPtr.Zero)
            {
                if (_reqDisplayHeld) { PowerClearRequest(_powerReqHandle, PowerRequestDisplayRequired); _reqDisplayHeld = false; }
                if (_reqSystemHeld) { PowerClearRequest(_powerReqHandle, PowerRequestSystemRequired); _reqSystemHeld = false; }
                if (_reqExecHeld) { PowerClearRequest(_powerReqHandle, PowerRequestExecutionRequired); _reqExecHeld = false; }
                CloseHandle(_powerReqHandle);
                _powerReqHandle = IntPtr.Zero;
            }
            _activePowerReqMode = "None";
        }

        public static bool TriggerSleep(IntPtr windowHandle, int currentBatteryPercent)
        {
            SetKeepAwake(false, "Display");
            SleepSessionStore.WriteSleepMarker(DateTime.Now, currentBatteryPercent);

            if (IsModernStandby())
            {
                IntPtr target = (windowHandle != IntPtr.Zero) ? windowHandle : HWND_BROADCAST;
                IntPtr result;
                SendMessageTimeout(target, WM_SYSCOMMAND, new IntPtr(SC_MONITORPOWER), new IntPtr(MONITOR_OFF), SMTO_ABORTIFHUNG, 2000, out result);
                return true;
            }

            Application.SetSuspendState(PowerState.Suspend, false, false);
            return false;
        }

        public static void TurnScreenOff(IntPtr windowHandle)
        {
            IntPtr target = (windowHandle != IntPtr.Zero) ? windowHandle : HWND_BROADCAST;
            IntPtr result;
            SendMessageTimeout(target, WM_SYSCOMMAND, new IntPtr(SC_MONITORPOWER), new IntPtr(MONITOR_OFF), SMTO_ABORTIFHUNG, 1500, out result);
        }

        public static void WakeSystemAndDisplay()
        {
            SetKeepAwake(true, "Display");

            IntPtr result;
            SendMessageTimeout(HWND_BROADCAST, WM_SYSCOMMAND, new IntPtr(SC_MONITORPOWER), new IntPtr(MONITOR_ON), SMTO_ABORTIFHUNG, 1500, out result);

            INPUT[] step1 = new INPUT[1];
            step1[0].type = INPUT_MOUSE; step1[0].mi.dx = 2; step1[0].mi.dwFlags = MOUSEEVENTF_MOVE;
            SendInput(1, step1, Marshal.SizeOf(typeof(INPUT)));
            Thread.Sleep(60);
            INPUT[] step2 = new INPUT[1];
            step2[0].type = INPUT_MOUSE; step2[0].mi.dx = -2; step2[0].mi.dwFlags = MOUSEEVENTF_MOVE;
            SendInput(1, step2, Marshal.SizeOf(typeof(INPUT)));
        }

        public static double WaitForNetworkReady(int maxSeconds)
        {
            Stopwatch sw = Stopwatch.StartNew();
            while (sw.Elapsed.TotalSeconds < maxSeconds)
            {
                try
                {
                    if (NetworkInterface.GetIsNetworkAvailable())
                    {
                        NetworkInterface[] nics = NetworkInterface.GetAllNetworkInterfaces();
                        for (int i = 0; i < nics.Length; i++)
                        {
                            NetworkInterface nic = nics[i];
                            if (nic.OperationalStatus == OperationalStatus.Up
                                && nic.NetworkInterfaceType != NetworkInterfaceType.Loopback
                                && nic.NetworkInterfaceType != NetworkInterfaceType.Tunnel)
                            {
                                IPInterfaceProperties props = nic.GetIPProperties();
                                if (props.GatewayAddresses != null && props.GatewayAddresses.Count > 0)
                                    return sw.Elapsed.TotalSeconds;
                            }
                        }
                    }
                }
                catch { }
                Thread.Sleep(250);
            }
            return -1;
        }

        public static string GenerateBatteryReport()
        {
            string outPath = Path.Combine(AppConfig.BaseDir, "windows-battery-report.html");
            int ec;
            RunHiddenCommand("powercfg.exe", string.Format("/batteryreport /output \"{0}\"", outPath), out ec);
            if (ec == 0 && File.Exists(outPath)) return outPath;
            return null;
        }

        public static bool GetConsoleLockPowerSetting()
        {
            uint val;
            return TryReadPowerSetting(GUID_SUB_NONE, GUID_CONSOLELOCK, true, out val) ? (val != 0) : true;
        }

        public static bool GetDelayLockDisabled()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(@"Control Panel\Desktop", false))
                {
                    if (key != null)
                    {
                        object val = key.GetValue("DelayLockInterval");
                        if (val is int) return ((int)val) == -1;
                    }
                }
            }
            catch { }
            return false;
        }

        private static void SetDelayLockDisabled(bool disableLock)
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.CreateSubKey(@"Control Panel\Desktop"))
                {
                    if (key != null) key.SetValue("DelayLockInterval", disableLock ? -1 : 0, RegistryValueKind.DWord);
                }
            }
            catch { }
        }

        public static bool GetRequirePasswordOnWake()
        {
            bool consoleLock = GetConsoleLockPowerSetting();
            return IsModernStandby() ? (consoleLock || !GetDelayLockDisabled()) : consoleLock;
        }

        public static bool SetRequirePasswordOnWake(bool requirePassword, out string errorMessage)
        {
            errorMessage = null;
            if (IsModernStandby()) SetDelayLockDisabled(!requirePassword);
            if (GetConsoleLockPowerSetting() == requirePassword) return true;

            int target = requirePassword ? 1 : 0;
            string cmdArgs = string.Format(
                "/c powercfg /setacvalueindex SCHEME_CURRENT SUB_NONE CONSOLELOCK {0} && powercfg /setdcvalueindex SCHEME_CURRENT SUB_NONE CONSOLELOCK {0} && powercfg /setactive SCHEME_CURRENT",
                target);

            try
            {
                ProcessStartInfo psi = new ProcessStartInfo { FileName = "cmd.exe", Arguments = cmdArgs, UseShellExecute = true, Verb = "runas", WindowStyle = ProcessWindowStyle.Hidden };
                using (Process p = Process.Start(psi)) { if (p != null) p.WaitForExit(15000); }

                bool actual = GetConsoleLockPowerSetting();
                if (actual != requirePassword)
                {
                    if (IsModernStandby()) SetDelayLockDisabled(!actual);
                    errorMessage = "Administrator permission declined";
                    return false;
                }
                return true;
            }
            catch (System.ComponentModel.Win32Exception ex)
            {
                if (IsModernStandby()) SetDelayLockDisabled(!GetConsoleLockPowerSetting());
                errorMessage = (ex.NativeErrorCode == 1223) ? "UAC prompt cancelled" : ex.Message;
                return false;
            }
            catch (Exception ex)
            {
                errorMessage = ex.Message;
                return false;
            }
        }

        public static int GetBatteryHibernateMinutes()
        {
            uint dcSec;
            return TryReadPowerSetting(GUID_SUB_SLEEP, GUID_HIBERNATEIDLE, false, out dcSec) ? SecToMin(dcSec) : 0;
        }

        public static int GetAcUnattendedSleepSeconds()
        {
            uint acSec;
            return TryReadPowerSetting(GUID_SUB_SLEEP, GUID_UNATTENDSLEEP, true, out acSec) ? (int)acSec : 0;
        }

        public static bool SetBatteryHibernateMinutes(int minutes)
        {
            int ec;
            RunHiddenCommand("powercfg.exe", string.Format("/change hibernate-timeout-dc {0}", Math.Max(0, minutes)), out ec);
            return ec == 0;
        }

        public static bool SetAcUnattendedSleepSeconds(int seconds)
        {
            return SetPowerValue("SUB_SLEEP", "7bc4a2f9-d8fc-4469-b07b-33eb785aaca0", true, Math.Max(0, seconds));
        }

        private static bool TryReadPowerSetting(Guid subGroup, Guid setting, bool readAc, out uint val)
        {
            val = 0;
            IntPtr schemePtr = IntPtr.Zero;
            try
            {
                if (PowerGetActiveScheme(IntPtr.Zero, out schemePtr) == 0 && schemePtr != IntPtr.Zero)
                {
                    Guid sub = subGroup; Guid set = setting;
                    uint res = readAc
                        ? PowerReadACValueIndex(IntPtr.Zero, schemePtr, ref sub, ref set, out val)
                        : PowerReadDCValueIndex(IntPtr.Zero, schemePtr, ref sub, ref set, out val);
                    return res == 0;
                }
            }
            catch { }
            finally { if (schemePtr != IntPtr.Zero) LocalFree(schemePtr); }
            return false;
        }

        public static bool IsScheduledTaskEnabled(string taskName)
        {
            try
            {
                Type t = Type.GetTypeFromProgID("Schedule.Service");
                if (t == null) return false;
                dynamic svc = Activator.CreateInstance(t);
                svc.Connect();
                dynamic folder = svc.GetFolder("\\");
                dynamic task = folder.GetTask(taskName);
                return (bool)task.Enabled;
            }
            catch { return false; }
        }

        public static bool SetStartupTask(bool enabled, string exePath)
        {
            try
            {
                Type t = Type.GetTypeFromProgID("Schedule.Service");
                dynamic svc = Activator.CreateInstance(t);
                svc.Connect();
                dynamic folder = svc.GetFolder("\\");
                if (!enabled)
                {
                    try { dynamic existing = folder.GetTask(MonitorTaskName); existing.Enabled = false; return true; }
                    catch { return true; }
                }
                string user = Environment.UserDomainName + "\\" + Environment.UserName;
                folder.RegisterTask(MonitorTaskName, BuildMonitorTaskXml(user, exePath), 6, null, null, 3, null);
                return true;
            }
            catch { return false; }
        }

        public static bool SetWakeOnACTask(bool enabled, string exePath)
        {
            try
            {
                Type t = Type.GetTypeFromProgID("Schedule.Service");
                dynamic svc = Activator.CreateInstance(t);
                svc.Connect();
                dynamic folder = svc.GetFolder("\\");
                if (!enabled)
                {
                    try { dynamic existing = folder.GetTask(WakeTaskName); existing.Enabled = false; return true; }
                    catch { return true; }
                }
                string user = Environment.UserDomainName + "\\" + Environment.UserName;
                folder.RegisterTask(WakeTaskName, BuildWakeTaskXml(user, exePath), 6, null, null, 3, null);
                return true;
            }
            catch { return false; }
        }

        public static SystemHealthReport GetHealthReport()
        {
            return new SystemHealthReport
            {
                IsModernStandby = IsModernStandby(),
                WakeTaskEnabled = IsScheduledTaskEnabled(WakeTaskName),
                StartupTaskEnabled = IsScheduledTaskEnabled(MonitorTaskName),
                BatteryHibernateMinutes = GetBatteryHibernateMinutes(),
                AcUnattendedSleepSeconds = GetAcUnattendedSleepSeconds(),
                RequirePasswordOnWake = GetRequirePasswordOnWake()
            };
        }

        public static bool OptimizeAllForWakeOnAC(string exePath)
        {
            bool a = SetBatteryHibernateMinutes(0);
            bool b = SetAcUnattendedSleepSeconds(0);
            bool c = SetWakeOnACTask(true, exePath);
            bool d = SetStartupTask(true, exePath);
            return a && b && c && d;
        }

        private static string BuildMonitorTaskXml(string user, string exePath)
        {
            string u = SecurityElement.Escape(user); string e = SecurityElement.Escape(exePath);
            return "<?xml version=\"1.0\" encoding=\"UTF-16\"?>\r\n" +
                "<Task version=\"1.2\" xmlns=\"http://schemas.microsoft.com/windows/2004/02/mit/task\">\r\n" +
                "  <RegistrationInfo><Author>" + u + "</Author><Description>Starts PowerGuard in the system tray at Windows logon.</Description></RegistrationInfo>\r\n" +
                "  <Triggers><LogonTrigger><Enabled>true</Enabled><UserId>" + u + "</UserId></LogonTrigger></Triggers>\r\n" +
                "  <Principals><Principal id=\"Author\"><UserId>" + u + "</UserId><LogonType>InteractiveToken</LogonType><RunLevel>LeastPrivilege</RunLevel></Principal></Principals>\r\n" +
                "  <Settings><MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy><DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries><StopIfGoingOnBatteries>false</StopIfGoingOnBatteries><AllowHardTerminate>true</AllowHardTerminate><StartWhenAvailable>true</StartWhenAvailable><AllowStartOnDemand>true</AllowStartOnDemand><Enabled>true</Enabled><ExecutionTimeLimit>PT0S</ExecutionTimeLimit><Priority>7</Priority></Settings>\r\n" +
                "  <Actions Context=\"Author\"><Exec><Command>" + e + "</Command><Arguments>--tray</Arguments></Exec></Actions>\r\n" +
                "</Task>";
        }

        private static string BuildWakeTaskXml(string user, string exePath)
        {
            string u = SecurityElement.Escape(user); string e = SecurityElement.Escape(exePath);
            string q = SecurityElement.Escape("<QueryList><Query Id=\"0\" Path=\"System\"><Select Path=\"System\">*[System[Provider[@Name='Microsoft-Windows-Kernel-Power'] and EventID=105] and EventData[Data[@Name='AcOnline']='true']]</Select></Query></QueryList>");
            return "<?xml version=\"1.0\" encoding=\"UTF-16\"?>\r\n" +
                "<Task version=\"1.2\" xmlns=\"http://schemas.microsoft.com/windows/2004/02/mit/task\">\r\n" +
                "  <RegistrationInfo><Author>" + u + "</Author><Description>Wakes the laptop out of Modern Standby when AC power is reconnected.</Description></RegistrationInfo>\r\n" +
                "  <Triggers><EventTrigger><Enabled>true</Enabled><Subscription>" + q + "</Subscription></EventTrigger></Triggers>\r\n" +
                "  <Principals><Principal id=\"Author\"><UserId>" + u + "</UserId><LogonType>InteractiveToken</LogonType><RunLevel>LeastPrivilege</RunLevel></Principal></Principals>\r\n" +
                "  <Settings><MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy><DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries><StopIfGoingOnBatteries>false</StopIfGoingOnBatteries><AllowHardTerminate>true</AllowHardTerminate><StartWhenAvailable>false</StartWhenAvailable><AllowStartOnDemand>true</AllowStartOnDemand><Enabled>true</Enabled><WakeToRun>true</WakeToRun><ExecutionTimeLimit>PT2M</ExecutionTimeLimit><Priority>5</Priority></Settings>\r\n" +
                "  <Actions Context=\"Author\"><Exec><Command>" + e + "</Command><Arguments>--wake</Arguments></Exec></Actions>\r\n" +
                "</Task>";
        }

        public static string RunHiddenCommand(string fileName, string arguments, out int exitCode)
        {
            exitCode = -1;
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo { FileName = fileName, Arguments = arguments, UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
                using (Process p = Process.Start(psi))
                {
                    if (p == null) return string.Empty;
                    string stdout = p.StandardOutput.ReadToEnd();
                    p.WaitForExit(10000);
                    exitCode = p.ExitCode;
                    return stdout;
                }
            }
            catch { return string.Empty; }
        }
    }
}
