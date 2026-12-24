using System;
using System.Management;
using System.Runtime.InteropServices;
using System.Threading;

namespace PowerGuard.Daemon
{
    /// <summary>
    /// Dedicated low-level hardware abstraction for:
    ///   1) User input idle timing (GetLastInputInfo with wrap-safe arithmetic)
    ///   2) Laptop backlight brightness (root\wmi WmiMonitorBrightness)
    ///   3) ASUS ACPI keyboard backlight (\\.\ATKACPI DeviceIoControl 0x0022240C — zero admin required)
    ///   4) Display power transitions (SC_MONITORPOWER & non-coalescing SendInput wake)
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
        private static readonly IntPtr HWND_BROADCAST = new IntPtr(0xFFFF);

        // ASUS ATKACPI constants (standard ASUS System Control Interface v3)
        private const string AtkAcpiDevicePath = @"\\.\ATKACPI";
        private const uint IoctlAtkAcpi = 0x0022240C;
        private const uint AtkMethodDsts = 0x53545344u; // "DSTS" (Device Status)
        private const uint AtkMethodDevs = 0x53564544u; // "DEVS" (Device Set)
        private const uint AtkDevKbdBacklight = 0x00050021u;

        [StructLayout(LayoutKind.Sequential)] private struct INPUT { public uint type; public MOUSEINPUT mi; }
        [StructLayout(LayoutKind.Sequential)] private struct MOUSEINPUT { public int dx, dy; public uint mouseData, dwFlags, time; public IntPtr dwExtraInfo; }
        [StructLayout(LayoutKind.Sequential)] private struct LASTINPUTINFO { public uint cbSize, dwTime; }

        [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        private static extern IntPtr CreateFile(string name, uint access, uint share, IntPtr sa, uint disp, uint flags, IntPtr tmpl);
        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool DeviceIoControl(IntPtr hDev, uint code, byte[] inBuf, uint inSz, byte[] outBuf, uint outSz, out uint ret, IntPtr ov);
        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool CloseHandle(IntPtr h);

        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetLastInputInfo(ref LASTINPUTINFO plii);
        [DllImport("user32.dll", SetLastError = true)]
        private static extern uint SendInput(uint nInputs, INPUT[] pInputs, int cbSize);
        [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Auto)]
        private static extern IntPtr SendMessageTimeout(IntPtr hWnd, uint Msg, IntPtr wParam, IntPtr lParam, uint fuFlags, uint uTimeout, out IntPtr lpdwResult);

        private static int _kbdSupportedCache = -1; // -1 unknown, 0 no, 1 yes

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

        public static void WakeDisplayOnly()
        {
            IntPtr res;
            SendMessageTimeout(HWND_BROADCAST, WM_SYSCOMMAND, new IntPtr(SC_MONITORPOWER), new IntPtr(MONITOR_ON), SMTO_ABORTIFHUNG, 1500, out res);
            NudgeMouse(1, 40);
        }

        public static void WakeSystemAndDisplay()
        {
            PowerEngine.SetKeepAwake(true, "Display");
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

        // ==================== SCREEN BACKLIGHT BRIGHTNESS ====================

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

        // ==================== ASUS KEYBOARD BACKLIGHT (ATKACPI) ====================

        public static bool IsKeyboardBacklightSupported()
        {
            if (_kbdSupportedCache >= 0) return _kbdSupportedCache == 1;
            int lvl = GetKeyboardBacklightLevel();
            _kbdSupportedCache = (lvl >= 0) ? 1 : 0;
            return _kbdSupportedCache == 1;
        }

        /// <summary>
        /// Reads ASUS keyboard backlight level (0 = Off, 1 = Low, 2 = Med, 3 = High).
        /// Returns -1 if not supported on this hardware.
        /// </summary>
        public static int GetKeyboardBacklightLevel()
        {
            uint raw;
            if (!CallAtkAcpi(AtkMethodDsts, AtkDevKbdBacklight, false, 0, out raw)) return -1;
            if ((raw & 0x00010000u) == 0) return -1; // Bit 16 indicates device presence
            return (int)(raw & 0x03u);
        }

        /// <summary>
        /// Sets ASUS keyboard backlight level (0..3) directly via ACPI EC (no admin required).
        /// </summary>
        public static bool SetKeyboardBacklightLevel(int level)
        {
            if (!IsKeyboardBacklightSupported()) return false;
            uint clamped = (uint)Math.Max(0, Math.Min(3, level));
            uint res;
            return CallAtkAcpi(AtkMethodDevs, AtkDevKbdBacklight, true, 0x80u | clamped, out res);
        }

        private static bool CallAtkAcpi(uint method, uint deviceId, bool hasArg, uint argVal, out uint result)
        {
            result = 0;
            IntPtr h = CreateFile(AtkAcpiDevicePath, 0xC0000000u, 3u, IntPtr.Zero, 3u, 0u, IntPtr.Zero);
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
                if (!DeviceIoControl(h, IoctlAtkAcpi, inBuf, (uint)inBuf.Length, outBuf, (uint)outBuf.Length, out ret, IntPtr.Zero))
                    return false;
                if (ret >= 4) result = BitConverter.ToUInt32(outBuf, 0);
                return true;
            }
            catch { return false; }
            finally { CloseHandle(h); }
        }
    }
}
