using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Windows.Forms;

namespace KiloWake.Daemon
{
    public static class DaemonProgram
    {
        public const string DaemonMutexName = "Local\\KiloWakeDaemon_V4_Mutex";

        [STAThread]
        public static void Main(string[] args)
        {
            bool wakeMode = false;
            if (args != null)
            {
                for (int i = 0; i < args.Length; i++)
                {
                    string a = (args[i] ?? string.Empty).Trim().ToLowerInvariant();
                    if (a == "--wake" || a == "-wake") wakeMode = true;
                }
            }

            if (wakeMode)
            {
                RunWakeOnAC();
                return;
            }

            bool createdNew;
            using (Mutex m = new Mutex(true, DaemonMutexName, out createdNew))
            {
                if (!createdNew) return;
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.Run(new DaemonContext());
            }
        }

        private static void RunWakeOnAC()
        {
            AppConfig cfg = AppConfig.Load();
            Thread.Sleep(800);

            if (!cfg.AutoWakeEnabled)
            {
                AppLogger.Log("WakeOnAC", "Event 105 fired, but AutoWakeEnabled=false. Skipping.", cfg.EnableLogging);
                return;
            }

            BatteryTelemetry snap = PowerEngine.GetBatteryTelemetry(cfg.BatteryThresholdPercent);
            if (!snap.IsOnAC)
            {
                AppLogger.Log("WakeOnAC", "Event 105 fired, but AC is no longer online. Skipping.", cfg.EnableLogging);
                return;
            }

            DateTime sleepTime;
            int sleepPct;
            bool hadAutoSleep = SleepSessionStore.TryConsumeSleepMarker(out sleepTime, out sleepPct);

            if (cfg.OnlyWakeIfSleptByScript && !hadAutoSleep)
            {
                AppLogger.Log("WakeOnAC", "AC returned, but OnlyWakeIfSleptByScript=true and no auto-sleep marker found. Skipping.", cfg.EnableLogging);
                return;
            }

            AppLogger.Log("WakeOnAC", string.Format("AC power restored (Battery={0}%). Waking system and display...", snap.Percent), cfg.EnableLogging);

            try
            {
                Stopwatch wakeSw = Stopwatch.StartNew();
                HardwareControl.WakeSystemAndDisplay();

                if (hadAutoSleep)
                {
                    DateTime now = DateTime.Now;
                    int recPct = (sleepPct >= 0) ? sleepPct : snap.Percent;
                    SleepSessionStore.RecordCompletedSession(sleepTime, recPct, now, snap.Percent, true);
                    AppLogger.Log("Outage", string.Format("Recovered from {0} outage ({1}% -> {2}%).",
                        SleepSessionStore.FormatDuration((now - sleepTime).TotalSeconds), recPct, snap.Percent), cfg.EnableLogging);
                }

                double netSecs = PowerEngine.WaitForNetworkReady(6);
                if (netSecs >= 0) AppLogger.Log("WakeOnAC", string.Format("Network ready in {0:0.0}s.", netSecs), cfg.EnableLogging);

                if (!string.IsNullOrWhiteSpace(cfg.PostWakeCommand))
                {
                    try
                    {
                        AppLogger.Log("WakeOnAC", "Running PostWakeCommand: " + cfg.PostWakeCommand, cfg.EnableLogging);
                        Process.Start(new ProcessStartInfo { FileName = "cmd.exe", Arguments = "/c " + cfg.PostWakeCommand, UseShellExecute = false, CreateNoWindow = true });
                    }
                    catch (Exception ex) { AppLogger.Log("WakeOnAC", "PostWakeCommand failed: " + ex.Message, cfg.EnableLogging); }
                }

                // Keep Display PowerRequest held past Windows' 5-second AC/DC Display Burst window
                // (re-pulsing user-present once mid-burst) so Windows always promotes to Active state.
                const int minBurstHoldMs = 6500;
                bool repulsed = false;
                while (wakeSw.ElapsedMilliseconds < minBurstHoldMs)
                {
                    if (!repulsed && wakeSw.ElapsedMilliseconds >= 2000)
                    {
                        repulsed = true;
                        HardwareControl.SignalUserPresent();
                    }
                    Thread.Sleep(250);
                }
            }
            finally
            {
                PowerEngine.DisposePowerRequest();
            }

            // Ensure headless daemon is running in tray
            bool running = false;
            try
            {
                Mutex ex;
                if (Mutex.TryOpenExisting(DaemonMutexName, out ex)) { running = true; ex.Close(); }
            }
            catch { }

            if (!running)
            {
                try
                {
                    Process.Start(new ProcessStartInfo { FileName = Process.GetCurrentProcess().MainModule.FileName, Arguments = "--tray", UseShellExecute = true });
                }
                catch { }
            }

            AppLogger.Log("WakeOnAC", "Wake sequence complete.", cfg.EnableLogging);
        }
    }
}
