using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;

namespace PowerGuard.Host
{
    public static class HostProgram
    {
        private const string UiMutexName = "Local\\PowerGuardUI_V4_Mutex";
        private const string ShowUiEventName = "Local\\PowerGuardUI_V4_ShowEvent";

        [DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr hWnd);

        [STAThread]
        public static void Main(string[] args)
        {
            string baseDir = AppDomain.CurrentDomain.BaseDirectory;
            string dataDir = ResolveDataDir(baseDir);
            string daemonExe = Path.Combine(baseDir, "PowerGuard.Daemon.exe");

            // Forward legacy --tray or --wake flags straight to the lightweight headless daemon!
            if (args != null)
            {
                for (int i = 0; i < args.Length; i++)
                {
                    string a = (args[i] ?? string.Empty).Trim().ToLowerInvariant();
                    if (a == "--tray" || a == "-tray" || a == "--wake" || a == "-wake")
                    {
                        if (File.Exists(daemonExe))
                        {
                            Process.Start(new ProcessStartInfo { FileName = daemonExe, Arguments = args[i], UseShellExecute = true });
                        }
                        return;
                    }
                }
            }

            bool createdNew;
            using (Mutex mutex = new Mutex(true, UiMutexName, out createdNew))
            {
                if (!createdNew)
                {
                    try
                    {
                        using (EventWaitHandle evt = EventWaitHandle.OpenExisting(ShowUiEventName)) evt.Set();
                    }
                    catch { }
                    return;
                }

                // Ensure headless daemon is running and get its local loopback endpoint
                string url, token;
                if (!EnsureDaemonRunning(dataDir, daemonExe, out url, out token))
                {
                    MessageBox.Show("Could not start PowerGuard.Daemon.exe.", "PowerGuard", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }

                string webDir = Path.Combine(baseDir, "web");
                if (!Directory.Exists(webDir) || !File.Exists(Path.Combine(webDir, "index.html")))
                {
                    MessageBox.Show("Web UI assets not found in:\n" + webDir, "PowerGuard", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }

                string backdrop = ReadBackdropPreference(Path.Combine(dataDir, "config.json"));

                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);

                using (EventWaitHandle showEvt = new EventWaitHandle(false, EventResetMode.AutoReset, ShowUiEventName))
                {
                    WebViewHostForm form = new WebViewHostForm(url, token, webDir, backdrop);
                    Thread t = new Thread(delegate()
                    {
                        while (true)
                        {
                            try
                            {
                                showEvt.WaitOne();
                                if (!form.IsDisposed && form.IsHandleCreated)
                                {
                                    form.BeginInvoke(new Action(delegate
                                    {
                                        if (form.WindowState == FormWindowState.Minimized) form.WindowState = FormWindowState.Normal;
                                        form.Activate();
                                        SetForegroundWindow(form.Handle);
                                    }));
                                }
                            }
                            catch { break; }
                        }
                    }) { IsBackground = true };
                    t.Start();

                    Application.Run(form);
                }
            }
        }

        private static string ResolveDataDir(string baseDir)
        {
            if (File.Exists(Path.Combine(baseDir, "portable.flag"))) return baseDir;
            string dir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "PowerGuard");
            try { Directory.CreateDirectory(dir); } catch { }
            return dir;
        }

        private static bool EnsureDaemonRunning(string dataDir, string daemonExe, out string url, out string token)
        {
            url = string.Empty;
            token = string.Empty;
            string epPath = Path.Combine(dataDir, "daemon-endpoint.json");

            if (TryReadValidEndpoint(epPath, out url, out token)) return true;

            if (!File.Exists(daemonExe)) return false;
            try
            {
                Process.Start(new ProcessStartInfo { FileName = daemonExe, Arguments = "--tray", UseShellExecute = true });
            }
            catch { return false; }

            for (int i = 0; i < 40; i++)
            {
                Thread.Sleep(100);
                if (TryReadValidEndpoint(epPath, out url, out token)) return true;
            }
            return false;
        }

        private static bool TryReadValidEndpoint(string epPath, out string url, out string token)
        {
            url = string.Empty; token = string.Empty;
            try
            {
                if (!File.Exists(epPath)) return false;
                string raw = File.ReadAllText(epPath, Encoding.UTF8);
                Match mUrl = Regex.Match(raw, "\"url\"\\s*:\\s*\"([^\"]+)\"");
                Match mTok = Regex.Match(raw, "\"token\"\\s*:\\s*\"([^\"]+)\"");
                Match mPid = Regex.Match(raw, "\"pid\"\\s*:\\s*(\\d+)");
                if (!mUrl.Success || !mTok.Success || !mPid.Success) return false;

                int pid = int.Parse(mPid.Groups[1].Value);
                Process p = Process.GetProcessById(pid);
                if (p == null || p.HasExited) return false;

                url = mUrl.Groups[1].Value;
                token = mTok.Groups[1].Value;
                return true;
            }
            catch { return false; }
        }

        private static string ReadBackdropPreference(string configPath)
        {
            try
            {
                if (!File.Exists(configPath)) return "Acrylic";
                string raw = File.ReadAllText(configPath, Encoding.UTF8);
                Match m = Regex.Match(raw, "\"BackdropStyle\"\\s*:\\s*\"([^\"]+)\"");
                if (m.Success) return m.Groups[1].Value;
            }
            catch { }
            return "Acrylic";
        }
    }
}
