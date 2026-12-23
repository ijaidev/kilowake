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
                    // Another instance is already running — ask it to show its window unless launched with --tray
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

            // Wait briefly so rapid power flickers settle
            Thread.Sleep(1000);

            if (!cfg.AutoWakeEnabled)
            {
                AppLogger.Log("WakeOnAC", "Event 105 fired, but AutoWakeEnabled=false. Skipping.", cfg.EnableLogging);
                return;
            }

            BatterySnapshot snap = SystemPower.GetBatterySnapshot();
            if (!snap.IsOnAC)
            {
                AppLogger.Log("WakeOnAC", "Event 105 fired, but AC is no longer online. Skipping.", cfg.EnableLogging);
                return;
            }

            if (cfg.OnlyWakeIfSleptByScript && !File.Exists(AppConfig.AutoSleepMarkerPath))
            {
                AppLogger.Log("WakeOnAC", "AC returned, but OnlyWakeIfSleptByScript=true and no auto-sleep marker found. Skipping.", cfg.EnableLogging);
                return;
            }

            AppLogger.Log("WakeOnAC", string.Format("AC power restored (Battery={0}%). Waking system and display...", snap.Percent), cfg.EnableLogging);

            try
            {
                SystemPower.WakeSystemAndDisplay();
                Thread.Sleep(5000);
            }
            finally
            {
                SystemPower.ReleaseWakeRequest();
            }

            try
            {
                if (File.Exists(AppConfig.AutoSleepMarkerPath))
                {
                    File.Delete(AppConfig.AutoSleepMarkerPath);
                }
            }
            catch
            {
            }

            // Ensure PowerGuard tray monitor is running so KeepAwakeOnAC stays active after wake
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
