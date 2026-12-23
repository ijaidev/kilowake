using System;
using System.Diagnostics;
using System.IO;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Security;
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
        public int MinutesToThreshold { get; set; } // -1 if unavailable
        public string StatusLabel { get; set; }
    }

    public class SystemHealthReport
    {
        public bool IsModernStandby { get; set; }
        public bool WakeTaskEnabled { get; set; }
        public bool StartupTaskEnabled { get; set; }
        public int BatteryHibernateMinutes { get; set; }
        public int AcUnattendedSleepSeconds { get; set; }
        public bool RequirePasswordOnWake { get; set; }
        public bool ConsoleLockEnabled { get; set; }
        public bool DelayLockDisabled { get; set; }
    }

    public sealed class PowerNotificationRegistration : IDisposable
    {
        private IntPtr _hAcdc;
        private IntPtr _hBattery;
        private IntPtr _hDisplay;
        private IntPtr _hLid;
        private IntPtr _hSaver;
        private IntPtr _hSuspend;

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

        // Windows 11 Power Broadcast & Setting GUIDs
        public const int WM_POWERBROADCAST = 0x0218;
        public const int PBT_APMSUSPEND = 0x0004;
        public const int PBT_APMRESUMESUSPEND = 0x0007;
        public const int PBT_APMRESUMEAUTOMATIC = 0x0012;
        public const int PBT_POWERSETTINGCHANGE = 0x8013;

        public static readonly Guid GUID_ACDC_POWER_SOURCE = new Guid("5d3e9a59-e9d5-4b00-a6bd-ff34ff516548");
        public static readonly Guid GUID_BATTERY_PERCENTAGE_REMAINING = new Guid("a7ad8041-b45a-4cae-87a3-eecbb468a9e1");
        public static readonly Guid GUID_CONSOLE_DISPLAY_STATE = new Guid("6fe69556-704a-47a0-8f24-c28d936fda47");
        public static readonly Guid GUID_LIDSWITCH_STATE_CHANGE = new Guid("ba3e0f4d-b817-4094-a2d1-d56379e6a0f3");
        public static readonly Guid GUID_POWER_SAVING_STATUS = new Guid("e00958c0-c213-4ace-ac77-fecced2eeea5");

        private static readonly Guid GUID_SUB_NONE = new Guid("fea3413e-7e05-4911-9a71-700331f1c294");
        private static readonly Guid GUID_CONSOLELOCK = new Guid("0e796bdb-100d-47d6-a2d5-f7d2daa51f51");
        private static readonly Guid GUID_SUB_SLEEP = new Guid("238c9fa8-0aad-41ed-83f4-97be242c8f20");
        private static readonly Guid GUID_HIBERNATEIDLE = new Guid("9d7815a6-7ee4-497e-8888-515a05f02364");
        private static readonly Guid GUID_UNATTENDSLEEP = new Guid("7bc4a2f9-d8fc-4469-b07b-33eb785aaca0");

        private const int SystemBatteryStateLevel = 5;
        private const uint STATUS_SUCCESS = 0;

        // PowerRequest types (Windows 10/11 Modern API)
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

        // Windows 11 DWM attributes
        private const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;
        private const int DWMWA_WINDOW_CORNER_PREFERENCE = 33;
        private const int DWMWA_BORDER_COLOR = 34;
        private const int DWMWA_CAPTION_COLOR = 35;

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
            [MarshalAs(UnmanagedType.U1)] public bool PowerButtonPresent;
            [MarshalAs(UnmanagedType.U1)] public bool SleepButtonPresent;
            [MarshalAs(UnmanagedType.U1)] public bool LidPresent;
            [MarshalAs(UnmanagedType.U1)] public bool SystemS1;
            [MarshalAs(UnmanagedType.U1)] public bool SystemS2;
            [MarshalAs(UnmanagedType.U1)] public bool SystemS3;
            [MarshalAs(UnmanagedType.U1)] public bool SystemS4;
            [MarshalAs(UnmanagedType.U1)] public bool SystemS5;
            [MarshalAs(UnmanagedType.U1)] public bool HiberFilePresent;
            [MarshalAs(UnmanagedType.U1)] public bool FullWake;
            [MarshalAs(UnmanagedType.U1)] public bool VideoDimPresent;
            [MarshalAs(UnmanagedType.U1)] public bool ApmPresent;
            [MarshalAs(UnmanagedType.U1)] public bool UpsPresent;
            [MarshalAs(UnmanagedType.U1)] public bool ThermalControl;
            [MarshalAs(UnmanagedType.U1)] public bool ProcessorThrottle;
            public byte ProcessorMinThrottle;
            public byte ProcessorMaxThrottle;
            [MarshalAs(UnmanagedType.U1)] public bool FastSystemS4;
            [MarshalAs(UnmanagedType.U1)] public bool Hiberboot;
            [MarshalAs(UnmanagedType.U1)] public bool WakeAlarmPresent;
            [MarshalAs(UnmanagedType.U1)] public bool AoAc;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 128)] public byte[] Rest;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct REASON_CONTEXT
        {
            public uint Version;
            public uint Flags;
            [MarshalAs(UnmanagedType.LPWStr)] public string SimpleReasonString;
            public IntPtr Pad1;
            public IntPtr Pad2;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct POWERBROADCAST_SETTING_HEADER
        {
            public Guid PowerSetting;
            public uint DataLength;
            public int Data;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct INPUT
        {
            public uint type;
            public MOUSEINPUT mi;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct MOUSEINPUT
        {
            public int dx;
            public int dy;
            public uint mouseData;
            public uint dwFlags;
            public uint time;
            public IntPtr dwExtraInfo;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct LASTINPUTINFO
        {
            public uint cbSize;
            public uint dwTime;
        }

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern IntPtr PowerCreateRequest(ref REASON_CONTEXT Context);

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool PowerSetRequest(IntPtr PowerRequestHandle, int RequestType);

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool PowerClearRequest(IntPtr PowerRequestHandle, int RequestType);

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool CloseHandle(IntPtr hObject);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern IntPtr LocalFree(IntPtr hMem);

        [DllImport("psapi.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool EmptyWorkingSet(IntPtr hProcess);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern IntPtr RegisterPowerSettingNotification(IntPtr hRecipient, ref Guid PowerSettingGuid, int Flags);

        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool UnregisterPowerSettingNotification(IntPtr Handle);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern IntPtr RegisterSuspendResumeNotification(IntPtr hRecipient, int Flags);

        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool UnregisterSuspendResumeNotification(IntPtr Handle);

        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetLastInputInfo(ref LASTINPUTINFO plii);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern uint SendInput(uint nInputs, INPUT[] pInputs, int cbSize);

        [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Auto)]
        private static extern IntPtr SendMessageTimeout(IntPtr hWnd, uint Msg, IntPtr wParam, IntPtr lParam, uint fuFlags, uint uTimeout, out IntPtr lpdwResult);

        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool DestroyIcon(IntPtr hIcon);

        [DllImport("dwmapi.dll", PreserveSig = true)]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

        [DllImport("powrprof.dll", SetLastError = true)]
        private static extern uint CallNtPowerInformation(int InformationLevel, IntPtr lpInputBuffer, uint nInputBufferSize, IntPtr lpOutputBuffer, uint nOutputBufferSize);

        [DllImport("powrprof.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetPwrCapabilities(out SYSTEM_POWER_CAPABILITIES lpSystemPowerCapabilities);

        [DllImport("powrprof.dll")]
        private static extern uint PowerGetActiveScheme(IntPtr UserRootPowerKey, out IntPtr ActivePolicyGuid);

        [DllImport("powrprof.dll")]
        private static extern uint PowerReadACValueIndex(IntPtr RootPowerKey, IntPtr SchemeGuid, ref Guid SubGroupGuid, ref Guid SettingGuid, out uint AcValueIndex);

        [DllImport("powrprof.dll")]
        private static extern uint PowerReadDCValueIndex(IntPtr RootPowerKey, IntPtr SchemeGuid, ref Guid SubGroupGuid, ref Guid SettingGuid, out uint DcValueIndex);

        // Managed kernel PowerRequest state
        private static readonly object PowerReqLock = new object();
        private static IntPtr _powerReqHandle = IntPtr.Zero;
        private static bool _reqDisplayHeld;
        private static bool _reqSystemHeld;
        private static bool _reqExecHeld;
        private static string _activePowerReqMode = "None";

        public static string ActivePowerRequestMode
        {
            get { lock (PowerReqLock) { return _activePowerReqMode; } }
        }

        /// <summary>
        /// Applies full Windows 11 DWM styling (Dark Mode, Round Corners, Seamless Caption & Subtle Border).
        /// </summary>
        public static void ApplyWindows11Chrome(IntPtr hwnd)
        {
            try
            {
                int dark = 1;
                DwmSetWindowAttribute(hwnd, DWMWA_USE_IMMERSIVE_DARK_MODE, ref dark, sizeof(int));

                int round = 2; // DWMWCP_ROUND
                DwmSetWindowAttribute(hwnd, DWMWA_WINDOW_CORNER_PREFERENCE, ref round, sizeof(int));

                // COLORREF is 0x00BBGGRR: #0D1117 -> R=0x0D, G=0x11, B=0x17 => 0x0017110D
                int captionColor = 0x0017110D;
                DwmSetWindowAttribute(hwnd, DWMWA_CAPTION_COLOR, ref captionColor, sizeof(int));

                // Subtle slate border #262D38 -> R=0x26, G=0x2D, B=0x38 => 0x00382D26
                int borderColor = 0x00382D26;
                DwmSetWindowAttribute(hwnd, DWMWA_BORDER_COLOR, ref borderColor, sizeof(int));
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
            catch
            {
            }
        }

        public static uint GetLastInputTick()
        {
            LASTINPUTINFO lii = new LASTINPUTINFO();
            lii.cbSize = (uint)Marshal.SizeOf(typeof(LASTINPUTINFO));
            return GetLastInputInfo(ref lii) ? lii.dwTime : 0;
        }

        public static bool IsModernStandby()
        {
            try
            {
                SYSTEM_POWER_CAPABILITIES caps;
                if (GetPwrCapabilities(out caps))
                {
                    return caps.AoAc && !caps.SystemS3;
                }
            }
            catch
            {
            }
            return false;
        }

        /// <summary>
        /// Reads rich real-time telemetry directly from the Windows kernel via CallNtPowerInformation(SystemBatteryState).
        /// </summary>
        public static BatteryTelemetry GetBatteryTelemetry(int sleepThresholdPercent)
        {
            BatteryTelemetry t = new BatteryTelemetry();
            t.MinutesToThreshold = -1;

            int sz = Marshal.SizeOf(typeof(SYSTEM_BATTERY_STATE));
            IntPtr ptr = Marshal.AllocHGlobal(sz);
            try
            {
                uint status = CallNtPowerInformation(SystemBatteryStateLevel, IntPtr.Zero, 0, ptr, (uint)sz);
                if (status == STATUS_SUCCESS)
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
                        double exact = (100.0 * bs.RemainingCapacity) / bs.MaxCapacity;
                        if (exact > 100.0) exact = 100.0;
                        if (exact < 0.0) exact = 0.0;
                        t.ExactPercent = exact;
                        t.Percent = (int)Math.Round(exact);

                        // Estimate minutes remaining until reaching auto-sleep threshold while discharging
                        if (t.IsUnplugged && bs.Rate < -300 && t.Percent > sleepThresholdPercent)
                        {
                            double targetMwh = bs.MaxCapacity * (sleepThresholdPercent / 100.0);
                            double usableMwh = Math.Max(0.0, bs.RemainingCapacity - targetMwh);
                            double hours = usableMwh / Math.Abs((double)bs.Rate);
                            int mins = (int)Math.Round(hours * 60.0);
                            if (mins >= 0 && mins < 48 * 60)
                            {
                                t.MinutesToThreshold = mins;
                            }
                        }
                        else if (t.IsUnplugged && bs.EstimatedTime > 0 && bs.EstimatedTime < 48 * 3600 && t.Percent > sleepThresholdPercent)
                        {
                            double fractionLeft = (exact - sleepThresholdPercent) / Math.Max(1.0, exact);
                            if (fractionLeft > 0)
                            {
                                t.MinutesToThreshold = (int)Math.Round((bs.EstimatedTime * fractionLeft) / 60.0);
                            }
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
                        if (t.RateMw < -300) t.StatusLabel = string.Format("On Battery · {0:0.0} W", t.Watts);
                        else t.StatusLabel = "On Battery";
                    }

                    return t;
                }
            }
            catch
            {
            }
            finally
            {
                Marshal.FreeHGlobal(ptr);
            }

            // Fallback to SystemInformation.PowerStatus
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
        /// Uses modern Windows 10/11 PowerCreateRequest / PowerSetRequest (visible cleanly in powercfg /requests).
        /// </summary>
        public static void SetKeepAwake(bool enabled, string mode)
        {
            lock (PowerReqLock)
            {
                if (!enabled)
                {
                    ReleasePowerRequestLocked();
                    return;
                }

                string desired = (mode == "Execution") ? "Execution" : "Display";
                if (_powerReqHandle != IntPtr.Zero && _activePowerReqMode == desired)
                {
                    return;
                }

                ReleasePowerRequestLocked();

                REASON_CONTEXT ctx = new REASON_CONTEXT();
                ctx.Version = 0; // POWER_REQUEST_CONTEXT_VERSION
                ctx.Flags = 1;   // POWER_REQUEST_CONTEXT_SIMPLE_STRING
                ctx.SimpleReasonString = (desired == "Display")
                    ? "PowerGuard: Keeping system and display awake on AC power"
                    : "PowerGuard: Keeping background execution active on AC power";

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
            lock (PowerReqLock)
            {
                ReleasePowerRequestLocked();
            }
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

        public static void WakeSystemAndDisplay()
        {
            // Hold a named kernel PowerRequest while exiting Modern Standby
            SetKeepAwake(true, "Display");

            IntPtr result;
            SendMessageTimeout(HWND_BROADCAST, WM_SYSCOMMAND, new IntPtr(SC_MONITORPOWER), new IntPtr(MONITOR_ON), SMTO_ABORTIFHUNG, 1500, out result);

            // Two separate non-coalescing mouse nudges 60ms apart
            INPUT[] step1 = new INPUT[1];
            step1[0].type = INPUT_MOUSE;
            step1[0].mi.dx = 2;
            step1[0].mi.dy = 0;
            step1[0].mi.dwFlags = MOUSEEVENTF_MOVE;
            SendInput(1, step1, Marshal.SizeOf(typeof(INPUT)));

            Thread.Sleep(60);

            INPUT[] step2 = new INPUT[1];
            step2[0].type = INPUT_MOUSE;
            step2[0].mi.dx = -2;
            step2[0].mi.dy = 0;
            step2[0].mi.dwFlags = MOUSEEVENTF_MOVE;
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
                                {
                                    return sw.Elapsed.TotalSeconds;
                                }
                            }
                        }
                    }
                }
                catch
                {
                }
                Thread.Sleep(250);
            }
            return -1;
        }

        public static bool GetConsoleLockPowerSetting()
        {
            uint val;
            if (TryReadPowerSetting(GUID_SUB_NONE, GUID_CONSOLELOCK, true, out val))
            {
                return val != 0;
            }
            return true;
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
            catch
            {
            }
            return false;
        }

        private static void SetDelayLockDisabled(bool disableLock)
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.CreateSubKey(@"Control Panel\Desktop"))
                {
                    if (key != null)
                    {
                        key.SetValue("DelayLockInterval", disableLock ? -1 : 0, RegistryValueKind.DWord);
                    }
                }
            }
            catch
            {
            }
        }

        public static bool GetRequirePasswordOnWake()
        {
            bool consoleLock = GetConsoleLockPowerSetting();
            if (IsModernStandby())
            {
                return consoleLock || !GetDelayLockDisabled();
            }
            return consoleLock;
        }

        public static bool SetRequirePasswordOnWake(bool requirePassword, out string errorMessage)
        {
            errorMessage = null;
            if (IsModernStandby())
            {
                SetDelayLockDisabled(!requirePassword);
            }

            if (GetConsoleLockPowerSetting() == requirePassword)
            {
                return true;
            }

            int target = requirePassword ? 1 : 0;
            string cmdArgs = string.Format(
                "/c powercfg /setacvalueindex SCHEME_CURRENT SUB_NONE CONSOLELOCK {0} && powercfg /setdcvalueindex SCHEME_CURRENT SUB_NONE CONSOLELOCK {0} && powercfg /setactive SCHEME_CURRENT",
                target
            );

            try
            {
                ProcessStartInfo psi = new ProcessStartInfo();
                psi.FileName = "cmd.exe";
                psi.Arguments = cmdArgs;
                psi.UseShellExecute = true;
                psi.Verb = "runas";
                psi.WindowStyle = ProcessWindowStyle.Hidden;

                using (Process p = Process.Start(psi))
                {
                    if (p != null) p.WaitForExit(15000);
                }

                bool actual = GetConsoleLockPowerSetting();
                if (actual != requirePassword)
                {
                    if (IsModernStandby()) SetDelayLockDisabled(!actual);
                    errorMessage = "Administrator permission was not granted.";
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
            uint dcSeconds;
            if (TryReadPowerSetting(GUID_SUB_SLEEP, GUID_HIBERNATEIDLE, false, out dcSeconds))
            {
                return (dcSeconds == 0) ? 0 : (int)Math.Round(dcSeconds / 60.0);
            }
            return 0;
        }

        public static int GetAcUnattendedSleepSeconds()
        {
            uint acSeconds;
            if (TryReadPowerSetting(GUID_SUB_SLEEP, GUID_UNATTENDSLEEP, true, out acSeconds))
            {
                return (int)acSeconds;
            }
            return 0;
        }

        public static bool SetBatteryHibernateMinutes(int minutes)
        {
            int exitCode;
            RunHiddenCommand("powercfg.exe", string.Format("/change hibernate-timeout-dc {0}", Math.Max(0, minutes)), out exitCode);
            return exitCode == 0;
        }

        public static bool SetAcUnattendedSleepSeconds(int seconds)
        {
            int ec1, ec2;
            RunHiddenCommand("powercfg.exe", string.Format("/setacvalueindex SCHEME_CURRENT SUB_SLEEP 7bc4a2f9-d8fc-4469-b07b-33eb785aaca0 {0}", Math.Max(0, seconds)), out ec1);
            RunHiddenCommand("powercfg.exe", "/setactive SCHEME_CURRENT", out ec2);
            return ec1 == 0 && ec2 == 0;
        }

        private static bool TryReadPowerSetting(Guid subGroup, Guid setting, bool readAc, out uint val)
        {
            val = 0;
            IntPtr schemePtr = IntPtr.Zero;
            try
            {
                if (PowerGetActiveScheme(IntPtr.Zero, out schemePtr) == 0 && schemePtr != IntPtr.Zero)
                {
                    Guid sub = subGroup;
                    Guid set = setting;
                    uint res = readAc
                        ? PowerReadACValueIndex(IntPtr.Zero, schemePtr, ref sub, ref set, out val)
                        : PowerReadDCValueIndex(IntPtr.Zero, schemePtr, ref sub, ref set, out val);
                    return res == 0;
                }
            }
            catch
            {
            }
            finally
            {
                if (schemePtr != IntPtr.Zero) LocalFree(schemePtr);
            }
            return false;
        }

        /// <summary>
        /// Native Windows Task Scheduler COM API (< 5ms, zero subprocesses!).
        /// </summary>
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
            catch
            {
                return false;
            }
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
                    try
                    {
                        dynamic existing = folder.GetTask(MonitorTaskName);
                        existing.Enabled = false;
                        return true;
                    }
                    catch
                    {
                        return true;
                    }
                }

                string user = Environment.UserDomainName + "\\" + Environment.UserName;
                string xml = BuildMonitorTaskXml(user, exePath);
                // 6 = TASK_CREATE_OR_UPDATE, 3 = TASK_LOGON_INTERACTIVE_TOKEN
                folder.RegisterTask(MonitorTaskName, xml, 6, null, null, 3, null);
                return true;
            }
            catch
            {
                return false;
            }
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
                    try
                    {
                        dynamic existing = folder.GetTask(WakeTaskName);
                        existing.Enabled = false;
                        return true;
                    }
                    catch
                    {
                        return true;
                    }
                }

                string user = Environment.UserDomainName + "\\" + Environment.UserName;
                string xml = BuildWakeTaskXml(user, exePath);
                folder.RegisterTask(WakeTaskName, xml, 6, null, null, 3, null);
                return true;
            }
            catch
            {
                return false;
            }
        }

        public static SystemHealthReport GetHealthReport()
        {
            SystemHealthReport r = new SystemHealthReport();
            r.IsModernStandby = IsModernStandby();
            r.WakeTaskEnabled = IsScheduledTaskEnabled(WakeTaskName);
            r.StartupTaskEnabled = IsScheduledTaskEnabled(MonitorTaskName);
            r.BatteryHibernateMinutes = GetBatteryHibernateMinutes();
            r.AcUnattendedSleepSeconds = GetAcUnattendedSleepSeconds();
            r.ConsoleLockEnabled = GetConsoleLockPowerSetting();
            r.DelayLockDisabled = GetDelayLockDisabled();
            r.RequirePasswordOnWake = GetRequirePasswordOnWake();
            return r;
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
            string userEsc = SecurityElement.Escape(user);
            string exeEsc = SecurityElement.Escape(exePath);
            return
                "<?xml version=\"1.0\" encoding=\"UTF-16\"?>\r\n" +
                "<Task version=\"1.2\" xmlns=\"http://schemas.microsoft.com/windows/2004/02/mit/task\">\r\n" +
                "  <RegistrationInfo>\r\n" +
                "    <Author>" + userEsc + "</Author>\r\n" +
                "    <Description>Starts PowerGuard in the system tray at Windows logon.</Description>\r\n" +
                "  </RegistrationInfo>\r\n" +
                "  <Triggers>\r\n" +
                "    <LogonTrigger><Enabled>true</Enabled><UserId>" + userEsc + "</UserId></LogonTrigger>\r\n" +
                "  </Triggers>\r\n" +
                "  <Principals>\r\n" +
                "    <Principal id=\"Author\"><UserId>" + userEsc + "</UserId><LogonType>InteractiveToken</LogonType><RunLevel>LeastPrivilege</RunLevel></Principal>\r\n" +
                "  </Principals>\r\n" +
                "  <Settings>\r\n" +
                "    <MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy>\r\n" +
                "    <DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>\r\n" +
                "    <StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>\r\n" +
                "    <AllowHardTerminate>true</AllowHardTerminate>\r\n" +
                "    <StartWhenAvailable>true</StartWhenAvailable>\r\n" +
                "    <AllowStartOnDemand>true</AllowStartOnDemand>\r\n" +
                "    <Enabled>true</Enabled>\r\n" +
                "    <ExecutionTimeLimit>PT0S</ExecutionTimeLimit>\r\n" +
                "    <Priority>7</Priority>\r\n" +
                "  </Settings>\r\n" +
                "  <Actions Context=\"Author\">\r\n" +
                "    <Exec><Command>" + exeEsc + "</Command><Arguments>--tray</Arguments></Exec>\r\n" +
                "  </Actions>\r\n" +
                "</Task>";
        }

        private static string BuildWakeTaskXml(string user, string exePath)
        {
            string userEsc = SecurityElement.Escape(user);
            string exeEsc = SecurityElement.Escape(exePath);
            string query = "<QueryList><Query Id=\"0\" Path=\"System\"><Select Path=\"System\">*[System[Provider[@Name='Microsoft-Windows-Kernel-Power'] and EventID=105] and EventData[Data[@Name='AcOnline']='true']]</Select></Query></QueryList>";
            string queryEsc = SecurityElement.Escape(query);
            return
                "<?xml version=\"1.0\" encoding=\"UTF-16\"?>\r\n" +
                "<Task version=\"1.2\" xmlns=\"http://schemas.microsoft.com/windows/2004/02/mit/task\">\r\n" +
                "  <RegistrationInfo>\r\n" +
                "    <Author>" + userEsc + "</Author>\r\n" +
                "    <Description>Wakes the laptop out of Modern Standby when AC power is reconnected.</Description>\r\n" +
                "  </RegistrationInfo>\r\n" +
                "  <Triggers>\r\n" +
                "    <EventTrigger><Enabled>true</Enabled><Subscription>" + queryEsc + "</Subscription></EventTrigger>\r\n" +
                "  </Triggers>\r\n" +
                "  <Principals>\r\n" +
                "    <Principal id=\"Author\"><UserId>" + userEsc + "</UserId><LogonType>InteractiveToken</LogonType><RunLevel>LeastPrivilege</RunLevel></Principal>\r\n" +
                "  </Principals>\r\n" +
                "  <Settings>\r\n" +
                "    <MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy>\r\n" +
                "    <DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>\r\n" +
                "    <StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>\r\n" +
                "    <AllowHardTerminate>true</AllowHardTerminate>\r\n" +
                "    <StartWhenAvailable>false</StartWhenAvailable>\r\n" +
                "    <AllowStartOnDemand>true</AllowStartOnDemand>\r\n" +
                "    <Enabled>true</Enabled>\r\n" +
                "    <WakeToRun>true</WakeToRun>\r\n" +
                "    <ExecutionTimeLimit>PT2M</ExecutionTimeLimit>\r\n" +
                "    <Priority>5</Priority>\r\n" +
                "  </Settings>\r\n" +
                "  <Actions Context=\"Author\">\r\n" +
                "    <Exec><Command>" + exeEsc + "</Command><Arguments>--wake</Arguments></Exec>\r\n" +
                "  </Actions>\r\n" +
                "</Task>";
        }

        public static string RunHiddenCommand(string fileName, string arguments, out int exitCode)
        {
            exitCode = -1;
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo();
                psi.FileName = fileName;
                psi.Arguments = arguments;
                psi.UseShellExecute = false;
                psi.CreateNoWindow = true;
                psi.RedirectStandardOutput = true;
                psi.RedirectStandardError = true;

                using (Process p = Process.Start(psi))
                {
                    if (p == null) return string.Empty;
                    string stdout = p.StandardOutput.ReadToEnd();
                    p.WaitForExit(10000);
                    exitCode = p.ExitCode;
                    return stdout;
                }
            }
            catch
            {
                return string.Empty;
            }
        }
    }
}
