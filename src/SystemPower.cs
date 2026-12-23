using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Security;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace PowerGuard
{
    public class BatterySnapshot
    {
        public bool IsOnAC { get; set; }
        public bool IsUnplugged { get; set; }
        public bool HasBattery { get; set; }
        public int Percent { get; set; }
        public string ChargeState { get; set; }
    }

    public static class SystemPower
    {
        public const string MonitorTaskName = "BatteryAutoSleep_Monitor";
        public const string WakeTaskName = "BatteryAutoSleep_WakeOnAC";

        private static readonly Guid GUID_SUB_NONE = new Guid("fea3413e-7e05-4911-9a71-700331f1c294");
        private static readonly Guid GUID_CONSOLELOCK = new Guid("0e796bdb-100d-47d6-a2d5-f7d2daa51f51");
        private static readonly Guid GUID_SUB_SLEEP = new Guid("238c9fa8-0aad-41ed-83f4-97be242c8f20");
        private static readonly Guid GUID_HIBERNATEIDLE = new Guid("9d7815a6-7ee4-497e-8888-515a05f02364");

        [Flags]
        public enum EXECUTION_STATE : uint
        {
            ES_AWAYMODE_REQUIRED = 0x00000040,
            ES_CONTINUOUS = 0x80000000,
            ES_DISPLAY_REQUIRED = 0x00000002,
            ES_SYSTEM_REQUIRED = 0x00000001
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

        private const uint INPUT_MOUSE = 0;
        private const uint MOUSEEVENTF_MOVE = 0x0001;
        private const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;
        private const uint WM_SYSCOMMAND = 0x0112;
        private const int SC_MONITORPOWER = 0xF170;
        private const int MONITOR_OFF = 2;
        private const int MONITOR_ON = -1;
        private const uint SMTO_ABORTIFHUNG = 0x0002;
        private static readonly IntPtr HWND_BROADCAST = new IntPtr(0xFFFF);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern EXECUTION_STATE SetThreadExecutionState(EXECUTION_STATE esFlags);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern IntPtr LocalFree(IntPtr hMem);

        [StructLayout(LayoutKind.Sequential)]
        private struct LASTINPUTINFO
        {
            public uint cbSize;
            public uint dwTime;
        }

        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetLastInputInfo(ref LASTINPUTINFO plii);

        public static uint GetLastInputTick()
        {
            LASTINPUTINFO lii = new LASTINPUTINFO();
            lii.cbSize = (uint)Marshal.SizeOf(typeof(LASTINPUTINFO));
            if (GetLastInputInfo(ref lii))
            {
                return lii.dwTime;
            }
            return 0;
        }

        [DllImport("user32.dll", SetLastError = true)]
        private static extern uint SendInput(uint nInputs, INPUT[] pInputs, int cbSize);

        [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Auto)]
        private static extern IntPtr SendMessageTimeout(
            IntPtr hWnd,
            uint Msg,
            IntPtr wParam,
            IntPtr lParam,
            uint fuFlags,
            uint uTimeout,
            out IntPtr lpdwResult);

        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool DestroyIcon(IntPtr hIcon);

        [DllImport("dwmapi.dll", PreserveSig = true)]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

        [DllImport("powrprof.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetPwrCapabilities(out SYSTEM_POWER_CAPABILITIES lpSystemPowerCapabilities);

        [DllImport("powrprof.dll")]
        private static extern uint PowerGetActiveScheme(IntPtr UserRootPowerKey, out IntPtr ActivePolicyGuid);

        [DllImport("powrprof.dll")]
        private static extern uint PowerReadACValueIndex(
            IntPtr RootPowerKey,
            IntPtr SchemeGuid,
            ref Guid SubGroupOfPowerSettingsGuid,
            ref Guid PowerSettingGuid,
            out uint AcValueIndex);

        [DllImport("powrprof.dll")]
        private static extern uint PowerReadDCValueIndex(
            IntPtr RootPowerKey,
            IntPtr SchemeGuid,
            ref Guid SubGroupOfPowerSettingsGuid,
            ref Guid PowerSettingGuid,
            out uint DcValueIndex);

        public static void EnableDarkTitleBar(IntPtr hwnd)
        {
            try
            {
                int useDark = 1;
                DwmSetWindowAttribute(hwnd, DWMWA_USE_IMMERSIVE_DARK_MODE, ref useDark, sizeof(int));
            }
            catch
            {
            }
        }

        public static BatterySnapshot GetBatterySnapshot()
        {
            PowerStatus ps = SystemInformation.PowerStatus;
            string status = ps.BatteryChargeStatus.ToString();
            bool hasBattery = (status.IndexOf("NoSystemBattery", StringComparison.OrdinalIgnoreCase) < 0)
                && (status.IndexOf("Unknown", StringComparison.OrdinalIgnoreCase) < 0)
                && ps.BatteryLifePercent >= 0f
                && ps.BatteryLifePercent <= 1.0f;
            int pct = hasBattery ? (int)Math.Round(ps.BatteryLifePercent * 100.0) : -1;

            BatterySnapshot snap = new BatterySnapshot();
            snap.IsOnAC = (ps.PowerLineStatus == PowerLineStatus.Online);
            snap.IsUnplugged = (ps.PowerLineStatus == PowerLineStatus.Offline);
            snap.HasBattery = hasBattery;
            snap.Percent = pct;
            snap.ChargeState = status;
            return snap;
        }

        public static void SetKeepAwake(bool keepAwake)
        {
            if (keepAwake)
            {
                SetThreadExecutionState(
                    EXECUTION_STATE.ES_CONTINUOUS |
                    EXECUTION_STATE.ES_SYSTEM_REQUIRED |
                    EXECUTION_STATE.ES_DISPLAY_REQUIRED
                );
            }
            else
            {
                SetThreadExecutionState(EXECUTION_STATE.ES_CONTINUOUS);
            }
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

        public static bool TriggerSleep(IntPtr windowHandle)
        {
            // Release keep-awake lock first
            SetKeepAwake(false);
            try
            {
                File.WriteAllText(AppConfig.AutoSleepMarkerPath, DateTime.Now.ToString("o"));
            }
            catch
            {
            }

            if (IsModernStandby())
            {
                // On Modern Standby (S0 Low Power Idle) laptops, SetSuspendState() falls back to S4 Hibernate!
                // Turning off the display via SC_MONITORPOWER enters TRUE Modern Standby (Event 506),
                // keeping the ACPI EC awake so AC reconnect (Event 105) immediately wakes the laptop.
                IntPtr target = (windowHandle != IntPtr.Zero) ? windowHandle : HWND_BROADCAST;
                IntPtr result;
                SendMessageTimeout(target, WM_SYSCOMMAND, new IntPtr(SC_MONITORPOWER), new IntPtr(MONITOR_OFF), SMTO_ABORTIFHUNG, 2000, out result);
                return true; // Modern Standby (asynchronous return)
            }

            // Classic S3 laptop
            Application.SetSuspendState(PowerState.Suspend, false, false);
            return false;
        }

        public static void WakeSystemAndDisplay()
        {
            // 1. Assert system & display power request
            SetThreadExecutionState(
                EXECUTION_STATE.ES_CONTINUOUS |
                EXECUTION_STATE.ES_SYSTEM_REQUIRED |
                EXECUTION_STATE.ES_DISPLAY_REQUIRED
            );

            // 2. Request monitor power-on directly
            IntPtr result;
            SendMessageTimeout(HWND_BROADCAST, WM_SYSCOMMAND, new IntPtr(SC_MONITORPOWER), new IntPtr(MONITOR_ON), SMTO_ABORTIFHUNG, 1500, out result);

            // 3. Send two separate non-coalescing mouse nudges (+2px, pause, -2px) to force Modern Standby exit (Event 507)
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

        public static void ReleaseWakeRequest()
        {
            SetThreadExecutionState(EXECUTION_STATE.ES_CONTINUOUS);
        }

        private static bool GetConsoleLockPowerSetting()
        {
            IntPtr schemePtr = IntPtr.Zero;
            try
            {
                if (PowerGetActiveScheme(IntPtr.Zero, out schemePtr) == 0 && schemePtr != IntPtr.Zero)
                {
                    Guid sub = GUID_SUB_NONE;
                    Guid setting = GUID_CONSOLELOCK;
                    uint acVal;
                    if (PowerReadACValueIndex(IntPtr.Zero, schemePtr, ref sub, ref setting, out acVal) == 0)
                    {
                        return acVal != 0;
                    }
                }
            }
            catch
            {
            }
            finally
            {
                if (schemePtr != IntPtr.Zero) LocalFree(schemePtr);
            }
            return true;
        }

        private static bool GetDelayLockDisabled()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(@"Control Panel\Desktop", false))
                {
                    if (key != null)
                    {
                        object val = key.GetValue("DelayLockInterval");
                        if (val is int)
                        {
                            // -1 (0xFFFFFFFF) disables automatic lock on Modern Standby screen-off
                            return ((int)val) == -1;
                        }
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
                        int dwordVal = disableLock ? -1 : 0; // 0xFFFFFFFF = Never lock, 0 = Lock immediately
                        key.SetValue("DelayLockInterval", dwordVal, RegistryValueKind.DWord);
                    }
                }
            }
            catch
            {
            }
        }

        /// <summary>
        /// Instant (< 0.1ms) check of BOTH CONSOLELOCK and Modern Standby DelayLockInterval.
        /// </summary>
        public static bool GetRequirePasswordOnWake()
        {
            bool consoleLock = GetConsoleLockPowerSetting();
            if (IsModernStandby())
            {
                // On Modern Standby, password is only fully disabled when BOTH CONSOLELOCK=0 and DelayLockInterval=0xFFFFFFFF
                return consoleLock || !GetDelayLockDisabled();
            }
            return consoleLock;
        }

        public static bool SetRequirePasswordOnWake(bool requirePassword, out string errorMessage)
        {
            errorMessage = null;

            // Update Modern Standby per-user DelayLockInterval immediately (no UAC needed for HKCU)
            if (IsModernStandby())
            {
                SetDelayLockDisabled(!requirePassword);
            }

            // Only elevate for CONSOLELOCK if the power scheme value actually needs changing
            bool currentConsoleLock = GetConsoleLockPowerSetting();
            if (currentConsoleLock == requirePassword)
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
                    if (p != null)
                    {
                        p.WaitForExit(15000);
                    }
                }

                bool actual = GetConsoleLockPowerSetting();
                if (actual != requirePassword)
                {
                    // Revert DelayLockInterval if UAC was declined
                    if (IsModernStandby())
                    {
                        SetDelayLockDisabled(!actual);
                    }
                    errorMessage = "Administrator permission was not granted.";
                    return false;
                }
                return true;
            }
            catch (System.ComponentModel.Win32Exception ex)
            {
                if (IsModernStandby())
                {
                    SetDelayLockDisabled(!GetConsoleLockPowerSetting());
                }
                errorMessage = (ex.NativeErrorCode == 1223)
                    ? "UAC prompt cancelled"
                    : ex.Message;
                return false;
            }
            catch (Exception ex)
            {
                errorMessage = ex.Message;
                return false;
            }
        }

        /// <summary>
        /// Instant (< 0.1ms) native PowrProf read of DC Hibernate-After timeout in minutes.
        /// </summary>
        public static int GetBatteryHibernateMinutes()
        {
            IntPtr schemePtr = IntPtr.Zero;
            try
            {
                if (PowerGetActiveScheme(IntPtr.Zero, out schemePtr) == 0 && schemePtr != IntPtr.Zero)
                {
                    Guid sub = GUID_SUB_SLEEP;
                    Guid setting = GUID_HIBERNATEIDLE;
                    uint dcSeconds;
                    if (PowerReadDCValueIndex(IntPtr.Zero, schemePtr, ref sub, ref setting, out dcSeconds) == 0)
                    {
                        if (dcSeconds == 0) return 0;
                        return (int)Math.Round(dcSeconds / 60.0);
                    }
                }
            }
            catch
            {
            }
            finally
            {
                if (schemePtr != IntPtr.Zero) LocalFree(schemePtr);
            }
            return 0;
        }

        public static bool SetBatteryHibernateMinutes(int minutes)
        {
            int exitCode;
            RunHiddenCommand("powercfg.exe", string.Format("/change hibernate-timeout-dc {0}", Math.Max(0, minutes)), out exitCode);
            return exitCode == 0;
        }

        public static bool IsScheduledTaskEnabled(string taskName)
        {
            int exitCode;
            string output = RunHiddenCommand("schtasks.exe", string.Format("/Query /TN \"{0}\" /FO LIST", taskName), out exitCode);
            if (exitCode != 0 || string.IsNullOrEmpty(output))
            {
                return false;
            }
            if (Regex.IsMatch(output, @"Status:\s*Disabled", RegexOptions.IgnoreCase))
            {
                return false;
            }
            return true;
        }

        public static bool SetStartupTask(bool enabled, string exePath)
        {
            if (!enabled)
            {
                int exitCode;
                RunHiddenCommand("schtasks.exe", string.Format("/Change /TN \"{0}\" /DISABLE", MonitorTaskName), out exitCode);
                return exitCode == 0;
            }

            string user = Environment.UserDomainName + "\\" + Environment.UserName;
            string userEsc = SecurityElement.Escape(user);
            string exeEsc = SecurityElement.Escape(exePath);

            string xml =
                "<?xml version=\"1.0\" encoding=\"UTF-16\"?>\r\n" +
                "<Task version=\"1.2\" xmlns=\"http://schemas.microsoft.com/windows/2004/02/mit/task\">\r\n" +
                "  <RegistrationInfo>\r\n" +
                "    <Author>" + userEsc + "</Author>\r\n" +
                "    <Description>Starts PowerGuard in the system tray at Windows logon.</Description>\r\n" +
                "  </RegistrationInfo>\r\n" +
                "  <Triggers>\r\n" +
                "    <LogonTrigger>\r\n" +
                "      <Enabled>true</Enabled>\r\n" +
                "      <UserId>" + userEsc + "</UserId>\r\n" +
                "    </LogonTrigger>\r\n" +
                "  </Triggers>\r\n" +
                "  <Principals>\r\n" +
                "    <Principal id=\"Author\">\r\n" +
                "      <UserId>" + userEsc + "</UserId>\r\n" +
                "      <LogonType>InteractiveToken</LogonType>\r\n" +
                "      <RunLevel>LeastPrivilege</RunLevel>\r\n" +
                "    </Principal>\r\n" +
                "  </Principals>\r\n" +
                "  <Settings>\r\n" +
                "    <MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy>\r\n" +
                "    <DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>\r\n" +
                "    <StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>\r\n" +
                "    <AllowHardTerminate>true</AllowHardTerminate>\r\n" +
                "    <StartWhenAvailable>true</StartWhenAvailable>\r\n" +
                "    <RunOnlyIfNetworkAvailable>false</RunOnlyIfNetworkAvailable>\r\n" +
                "    <AllowStartOnDemand>true</AllowStartOnDemand>\r\n" +
                "    <Enabled>true</Enabled>\r\n" +
                "    <Hidden>false</Hidden>\r\n" +
                "    <RunOnlyIfIdle>false</RunOnlyIfIdle>\r\n" +
                "    <WakeToRun>false</WakeToRun>\r\n" +
                "    <ExecutionTimeLimit>PT0S</ExecutionTimeLimit>\r\n" +
                "    <Priority>7</Priority>\r\n" +
                "  </Settings>\r\n" +
                "  <Actions Context=\"Author\">\r\n" +
                "    <Exec>\r\n" +
                "      <Command>" + exeEsc + "</Command>\r\n" +
                "      <Arguments>--tray</Arguments>\r\n" +
                "    </Exec>\r\n" +
                "  </Actions>\r\n" +
                "</Task>";

            return RegisterTaskXml(MonitorTaskName, xml);
        }

        public static bool SetWakeOnACTask(bool enabled, string exePath)
        {
            if (!enabled)
            {
                int exitCode;
                RunHiddenCommand("schtasks.exe", string.Format("/Change /TN \"{0}\" /DISABLE", WakeTaskName), out exitCode);
                return exitCode == 0;
            }

            string user = Environment.UserDomainName + "\\" + Environment.UserName;
            string userEsc = SecurityElement.Escape(user);
            string exeEsc = SecurityElement.Escape(exePath);
            string query = "<QueryList><Query Id=\"0\" Path=\"System\"><Select Path=\"System\">*[System[Provider[@Name='Microsoft-Windows-Kernel-Power'] and EventID=105] and EventData[Data[@Name='AcOnline']='true']]</Select></Query></QueryList>";
            string queryEsc = SecurityElement.Escape(query);

            string xml =
                "<?xml version=\"1.0\" encoding=\"UTF-16\"?>\r\n" +
                "<Task version=\"1.2\" xmlns=\"http://schemas.microsoft.com/windows/2004/02/mit/task\">\r\n" +
                "  <RegistrationInfo>\r\n" +
                "    <Author>" + userEsc + "</Author>\r\n" +
                "    <Description>Wakes the laptop out of Modern Standby when AC power is reconnected.</Description>\r\n" +
                "  </RegistrationInfo>\r\n" +
                "  <Triggers>\r\n" +
                "    <EventTrigger>\r\n" +
                "      <Enabled>true</Enabled>\r\n" +
                "      <Subscription>" + queryEsc + "</Subscription>\r\n" +
                "    </EventTrigger>\r\n" +
                "  </Triggers>\r\n" +
                "  <Principals>\r\n" +
                "    <Principal id=\"Author\">\r\n" +
                "      <UserId>" + userEsc + "</UserId>\r\n" +
                "      <LogonType>InteractiveToken</LogonType>\r\n" +
                "      <RunLevel>LeastPrivilege</RunLevel>\r\n" +
                "    </Principal>\r\n" +
                "  </Principals>\r\n" +
                "  <Settings>\r\n" +
                "    <MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy>\r\n" +
                "    <DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>\r\n" +
                "    <StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>\r\n" +
                "    <AllowHardTerminate>true</AllowHardTerminate>\r\n" +
                "    <StartWhenAvailable>false</StartWhenAvailable>\r\n" +
                "    <RunOnlyIfNetworkAvailable>false</RunOnlyIfNetworkAvailable>\r\n" +
                "    <AllowStartOnDemand>true</AllowStartOnDemand>\r\n" +
                "    <Enabled>true</Enabled>\r\n" +
                "    <Hidden>false</Hidden>\r\n" +
                "    <RunOnlyIfIdle>false</RunOnlyIfIdle>\r\n" +
                "    <WakeToRun>true</WakeToRun>\r\n" +
                "    <ExecutionTimeLimit>PT2M</ExecutionTimeLimit>\r\n" +
                "    <Priority>5</Priority>\r\n" +
                "  </Settings>\r\n" +
                "  <Actions Context=\"Author\">\r\n" +
                "    <Exec>\r\n" +
                "      <Command>" + exeEsc + "</Command>\r\n" +
                "      <Arguments>--wake</Arguments>\r\n" +
                "    </Exec>\r\n" +
                "  </Actions>\r\n" +
                "</Task>";

            return RegisterTaskXml(WakeTaskName, xml);
        }

        private static bool RegisterTaskXml(string taskName, string xml)
        {
            string tempFile = Path.Combine(Path.GetTempPath(), "powerguard_" + taskName + ".xml");
            try
            {
                File.WriteAllText(tempFile, xml, System.Text.Encoding.Unicode);
                int exitCode;
                RunHiddenCommand("schtasks.exe", string.Format("/Create /TN \"{0}\" /XML \"{1}\" /F", taskName, tempFile), out exitCode);
                return exitCode == 0;
            }
            catch
            {
                return false;
            }
            finally
            {
                try { if (File.Exists(tempFile)) File.Delete(tempFile); } catch { }
            }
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
                    if (p == null)
                    {
                        return string.Empty;
                    }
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
