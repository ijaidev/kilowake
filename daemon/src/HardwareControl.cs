using System;
using System.Management;
using System.Runtime.InteropServices;
using System.Threading;

namespace KiloWake.Daemon
{
    /// <summary>
    /// Standard Windows hardware control facade:
    ///   1) User input idle timing (Win32 GetLastInputInfo, rollover-safe)
    ///   2) Display backlight brightness (standard Windows root\wmi WmiMonitorBrightness)
    ///   3) Display power transitions (Win32 SC_MONITORPOWER & SendInput)
    ///   4) Keyboard backlight delegation via pluggable KeyboardBacklightManager (HID LampArray first)
    /// </summary>
    public static class HardwareControl
    {
        private const uint INPUT_MOUSE = 0;
        private const uint MOUSEEVENTF_MOVE = 0x0001;
        private const uint WM_SYSCOMMAND = 0x0112;
        private const int SC_MONITORPOWER = 0xF170;
        private const int MONITOR_OFF = 2;
        private const int MONITOR_ON = -1;
        private const uint SMTO_ABORTIFHUNG = 0x0002;
        private const uint ES_SYSTEM_REQUIRED = 0x00000001;
        private const uint ES_DISPLAY_REQUIRED = 0x00000002;
        private static readonly IntPtr HWND_BROADCAST = new IntPtr(0xFFFF);

        [StructLayout(LayoutKind.Sequential)] private struct INPUT { public uint type; public MOUSEINPUT mi; }
        [StructLayout(LayoutKind.Sequential)] private struct MOUSEINPUT { public int dx, dy; public uint mouseData, dwFlags, time; public IntPtr dwExtraInfo; }
        [StructLayout(LayoutKind.Sequential)] private struct LASTINPUTINFO { public uint cbSize, dwTime; }

        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetLastInputInfo(ref LASTINPUTINFO plii);
        [DllImport("user32.dll", SetLastError = true)]
        private static extern uint SendInput(uint nInputs, INPUT[] pInputs, int cbSize);
        [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Auto)]
        private static extern IntPtr SendMessageTimeout(IntPtr hWnd, uint Msg, IntPtr wParam, IntPtr lParam, uint fuFlags, uint uTimeout, out IntPtr lpdwResult);
        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern uint SetThreadExecutionState(uint esFlags);

        // ==================== INPUT IDLE ====================

        public static uint GetLastInputTick()
        {
            LASTINPUTINFO lii = new LASTINPUTINFO { cbSize = (uint)Marshal.SizeOf(typeof(LASTINPUTINFO)) };
            return GetLastInputInfo(ref lii) ? lii.dwTime : 0;
        }

        public static uint GetIdleMilliseconds()
        {
            uint last = GetLastInputTick();
            return unchecked((uint)Environment.TickCount - last);
        }

        // ==================== DISPLAY POWER ====================

        public static void TurnScreenOff(IntPtr hwnd)
        {
            IntPtr target = (hwnd != IntPtr.Zero) ? hwnd : HWND_BROADCAST;
            IntPtr res;
            SendMessageTimeout(target, WM_SYSCOMMAND, new IntPtr(SC_MONITORPOWER), new IntPtr(MONITOR_OFF), SMTO_ABORTIFHUNG, 1500, out res);
        }

        public static void SignalUserPresent()
        {
            // One-shot kernel display + system activity pulse; promotes Modern Standby AC/DC Display Burst
            // into a full Active session even when Lock Screen / UIPI blocks synthetic SendInput.
            try { SetThreadExecutionState(ES_SYSTEM_REQUIRED | ES_DISPLAY_REQUIRED); } catch { }
        }

        public static void WakeDisplayOnly()
        {
            SignalUserPresent();
            IntPtr res;
            SendMessageTimeout(HWND_BROADCAST, WM_SYSCOMMAND, new IntPtr(SC_MONITORPOWER), new IntPtr(MONITOR_ON), SMTO_ABORTIFHUNG, 1500, out res);
            NudgeMouse(1, 40);
        }

        public static void WakeSystemAndDisplay()
        {
            PowerEngine.SetKeepAwake(true, "Display");
            SignalUserPresent();
            IntPtr res;
            SendMessageTimeout(HWND_BROADCAST, WM_SYSCOMMAND, new IntPtr(SC_MONITORPOWER), new IntPtr(MONITOR_ON), SMTO_ABORTIFHUNG, 1500, out res);
            NudgeMouse(2, 60);
        }

        private static void NudgeMouse(int deltaPx, int pauseMs)
        {
            INPUT[] s1 = new INPUT[1]; s1[0].type = INPUT_MOUSE; s1[0].mi.dx = deltaPx; s1[0].mi.dwFlags = MOUSEEVENTF_MOVE;
            SendInput(1, s1, Marshal.SizeOf(typeof(INPUT)));
            Thread.Sleep(pauseMs);
            INPUT[] s2 = new INPUT[1]; s2[0].type = INPUT_MOUSE; s2[0].mi.dx = -deltaPx; s2[0].mi.dwFlags = MOUSEEVENTF_MOVE;
            SendInput(1, s2, Marshal.SizeOf(typeof(INPUT)));
        }

        // ==================== SCREEN BACKLIGHT BRIGHTNESS (STANDARD WINDOWS WMI) ====================

        public static int GetScreenBrightness()
        {
            try
            {
                ManagementScope scope = new ManagementScope(@"\\.\root\wmi");
                using (ManagementObjectSearcher searcher = new ManagementObjectSearcher(scope, new ObjectQuery("SELECT CurrentBrightness FROM WmiMonitorBrightness")))
                using (ManagementObjectCollection results = searcher.Get())
                {
                    foreach (ManagementObject obj in results)
                    {
                        try
                        {
                            object val = obj["CurrentBrightness"];
                            if (val != null) return Convert.ToInt32(val);
                        }
                        finally { obj.Dispose(); }
                    }
                }
            }
            catch { }
            return -1;
        }

        public static bool SetScreenBrightness(int percent)
        {
            byte target = (byte)Math.Max(0, Math.Min(100, percent));
            try
            {
                ManagementScope scope = new ManagementScope(@"\\.\root\wmi");
                using (ManagementObjectSearcher searcher = new ManagementObjectSearcher(scope, new ObjectQuery("SELECT * FROM WmiMonitorBrightnessMethods")))
                using (ManagementObjectCollection results = searcher.Get())
                {
                    foreach (ManagementObject obj in results)
                    {
                        try
                        {
                            obj.InvokeMethod("WmiSetBrightness", new object[] { (uint)1, target });
                            return true;
                        }
                        finally { obj.Dispose(); }
                    }
                }
            }
            catch { }
            return false;
        }

        // ==================== KEYBOARD BACKLIGHT (PLUGGABLE PROVIDER CHAIN) ====================

        public static bool IsKeyboardBacklightSupported() { return KeyboardBacklightManager.IsSupported; }
        public static string KeyboardBacklightProviderName { get { return KeyboardBacklightManager.ActiveProviderName; } }
        public static int GetKeyboardBacklightLevel() { return KeyboardBacklightManager.GetLevel(); }
        public static bool SetKeyboardBacklightLevel(int level) { return KeyboardBacklightManager.SetLevel(level); }
    }
}
