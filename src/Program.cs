using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Windows;

namespace PowerGuard
{
    public static class Program
    {
        private const string MutexName = "Local\\PowerGuardDesktopApp_Mutex";
        private const string ShowEventName = "Local\\PowerGuardDesktopApp_ShowWindow";

        [STAThread]
        public static void Main(string[] args)
        {
            bool wakeMode = false;
            bool trayMode = false;

            if (args != null)
            {
                for (int i = 0; i < args.Length; i++)
                {
                    string a = (args[i] ?? string.Empty).Trim().ToLowerInvariant();
                    if (a == "--wake" || a == "-wake") wakeMode = true;
                    if (a == "--tray" || a == "-tray") trayMode = true;
                }
            }

            if (wakeMode)
            {
                RunWakeOnAC();
                return;
            }

            bool createdNew;
            using (Mutex mutex = new Mutex(true, MutexName, out createdNew))
            {
                if (!createdNew)
                {
                    if (!trayMode)
                    {
                        try
                        {
                            using (EventWaitHandle showEvt = EventWaitHandle.OpenExisting(ShowEventName))
                            {
                                showEvt.Set();
                            }
                        }
                        catch
                        {
                        }
                    }
                    return;
                }

                using (EventWaitHandle showEvt = new EventWaitHandle(false, EventResetMode.AutoReset, ShowEventName))
                {
                    Application app = new Application();
                    app.ShutdownMode = ShutdownMode.OnExplicitShutdown;

                    MainWindow win = new MainWindow(trayMode);

                    Thread listener = new Thread(delegate()
                    {
                        while (true)
                        {
                            try
                            {
                                showEvt.WaitOne();
                                win.Dispatcher.BeginInvoke(new Action(delegate()
                                {
                                    win.ShowAndActivate();
                                }));
                            }
                            catch
                            {
                                break;
                            }
                        }
                    });
                    listener.IsBackground = true;
                    listener.Start();

                    if (!trayMode)
                    {
                        win.Show();
                    }

                    app.Run();
                }
            }
        }

        private static void RunWakeOnAC()
        {
            AppConfig cfg = AppConfig.Load();

            // Let rapid power flickers settle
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
            bool hadAutoSleep = SleepSessionStore.TryReadSleepMarker(out sleepTime, out sleepPct);

            if (cfg.OnlyWakeIfSleptByScript && !hadAutoSleep)
            {
                AppLogger.Log("WakeOnAC", "AC returned, but OnlyWakeIfSleptByScript=true and no auto-sleep marker found. Skipping.", cfg.EnableLogging);
                return;
            }

            AppLogger.Log("WakeOnAC", string.Format("AC power restored (Battery={0}%). Waking system and display...", snap.Percent), cfg.EnableLogging);

            try
            {
                PowerEngine.WakeSystemAndDisplay();

                if (hadAutoSleep)
                {
                    DateTime now = DateTime.Now;
                    int recordedSleepPct = (sleepPct >= 0) ? sleepPct : snap.Percent;
                    SleepSessionStore.RecordCompletedSession(sleepTime, recordedSleepPct, now, snap.Percent, true);
                    SleepSessionStore.ClearSleepMarker();
                    AppLogger.Log("Outage", string.Format("Recovered from {0} outage ({1}% -> {2}%).",
                        SleepSessionStore.FormatDuration((now - sleepTime).TotalSeconds), recordedSleepPct, snap.Percent), cfg.EnableLogging);
                }

                // Wait briefly for Modern Standby exit & network reconnect
                double netSecs = PowerEngine.WaitForNetworkReady(6);
                if (netSecs >= 0)
                {
                    AppLogger.Log("WakeOnAC", string.Format("Network ready in {0:0.0}s.", netSecs), cfg.EnableLogging);
                }
                else
                {
                    Thread.Sleep(1500);
                }

                // Optional post-wake command/script hook
                if (!string.IsNullOrWhiteSpace(cfg.PostWakeCommand))
                {
                    try
                    {
                        AppLogger.Log("WakeOnAC", "Running PostWakeCommand: " + cfg.PostWakeCommand, cfg.EnableLogging);
                        ProcessStartInfo cmdPsi = new ProcessStartInfo();
                        cmdPsi.FileName = "cmd.exe";
                        cmdPsi.Arguments = "/c " + cfg.PostWakeCommand;
                        cmdPsi.UseShellExecute = false;
                        cmdPsi.CreateNoWindow = true;
                        Process.Start(cmdPsi);
                    }
                    catch (Exception ex)
                    {
                        AppLogger.Log("WakeOnAC", "PostWakeCommand failed: " + ex.Message, cfg.EnableLogging);
                    }
                }
            }
            finally
            {
                PowerEngine.DisposePowerRequest();
            }

            // Ensure PowerGuard tray monitor is running so KeepAwakeOnAC stays active
            bool alreadyRunning = false;
            try
            {
                Mutex existing;
                if (Mutex.TryOpenExisting(MutexName, out existing))
                {
                    alreadyRunning = true;
                    existing.Close();
                }
            }
            catch
            {
            }

            if (!alreadyRunning)
            {
                try
                {
                    string exePath = Process.GetCurrentProcess().MainModule.FileName;
                    ProcessStartInfo psi = new ProcessStartInfo();
                    psi.FileName = exePath;
                    psi.Arguments = "--tray";
                    psi.UseShellExecute = true;
                    Process.Start(psi);
                }
                catch
                {
                }
            }

            AppLogger.Log("WakeOnAC", "Wake sequence complete.", cfg.EnableLogging);
        }
    }
}
