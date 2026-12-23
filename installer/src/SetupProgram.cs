using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace PowerGuard.Setup
{
    public static class SetupProgram
    {
        public const string AppName = "PowerGuard";
        public const string Publisher = "ijaidev";
        public const string RepoUrl = "https://github.com/ijaidev/powerguard";
        public const string UninstallRegPath = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\PowerGuard";
        public const string MonitorTaskName = "BatteryAutoSleep_Monitor";
        public const string WakeTaskName = "BatteryAutoSleep_WakeOnAC";
        public const string PayloadResourceName = "PowerGuard.Payload.zip";

        public static string InstallDir
        {
            get
            {
                return Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "Programs", AppName);
            }
        }

        public static string DataDir
        {
            get
            {
                return Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    AppName);
            }
        }

        public static string StartMenuShortcutPath
        {
            get
            {
                return Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.Programs),
                    AppName + ".lnk");
            }
        }

        public static string DesktopShortcutPath
        {
            get
            {
                return Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
                    AppName + ".lnk");
            }
        }

        public static string GetAppVersion()
        {
            try
            {
                object[] attrs = Assembly.GetExecutingAssembly().GetCustomAttributes(typeof(AssemblyInformationalVersionAttribute), false);
                if (attrs != null && attrs.Length > 0)
                {
                    string v = ((AssemblyInformationalVersionAttribute)attrs[0]).InformationalVersion;
                    if (!string.IsNullOrWhiteSpace(v)) return v.Trim();
                }
                Version ver = Assembly.GetExecutingAssembly().GetName().Version;
                if (ver != null) return string.Format("{0}.{1}.{2}", ver.Major, ver.Minor, ver.Build);
            }
            catch { }
            return "0.1.0";
        }

        [STAThread]
        public static int Main(string[] args)
        {
            bool silent = false;
            bool forceUninstall = false;
            bool noDesktop = false;
            bool noLaunch = false;
            bool purgeData = false;

            if (args != null)
            {
                for (int i = 0; i < args.Length; i++)
                {
                    string a = (args[i] ?? string.Empty).Trim().ToLowerInvariant();
                    if (a == "/s" || a == "-s" || a == "--silent" || a == "/silent" || a == "--quiet") silent = true;
                    else if (a == "--uninstall" || a == "/uninstall") forceUninstall = true;
                    else if (a == "--no-desktop") noDesktop = true;
                    else if (a == "--no-launch") noLaunch = true;
                    else if (a == "--purge-data") purgeData = true;
                }
            }

            bool isUninstaller = forceUninstall || !HasEmbeddedPayload();

            if (silent)
            {
                try
                {
                    if (isUninstaller)
                    {
                        SetupEngine.PerformUninstall(purgeData, delegate { });
                    }
                    else
                    {
                        InstallOptions opts = new InstallOptions
                        {
                            StartMenuShortcut = true,
                            DesktopShortcut = !noDesktop,
                            StartAtLogin = true,
                            ArmWakeOnAc = true,
                            LaunchAfter = !noLaunch
                        };
                        SetupEngine.PerformInstall(opts, delegate { });
                    }
                    return 0;
                }
                catch (Exception ex)
                {
                    Console.Error.WriteLine("PowerGuard Setup error: " + ex.Message);
                    return 1;
                }
            }

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new SetupForm(isUninstaller));
            return 0;
        }

        public static bool HasEmbeddedPayload()
        {
            return Assembly.GetExecutingAssembly().GetManifestResourceInfo(PayloadResourceName) != null;
        }
    }

    public sealed class InstallOptions
    {
        public bool StartMenuShortcut { get; set; }
        public bool DesktopShortcut { get; set; }
        public bool StartAtLogin { get; set; }
        public bool ArmWakeOnAc { get; set; }
        public bool LaunchAfter { get; set; }
    }

    public static class SetupEngine
    {
        public static bool IsAlreadyInstalled()
        {
            return File.Exists(Path.Combine(SetupProgram.InstallDir, "PowerGuard.exe"));
        }

        public static string GetInstalledVersion()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(SetupProgram.UninstallRegPath, false))
                {
                    if (key != null)
                    {
                        object v = key.GetValue("DisplayVersion");
                        if (v != null) return v.ToString();
                    }
                }
            }
            catch { }
            return null;
        }

        public static void PerformInstall(InstallOptions opts, Action<int, string> progress)
        {
            string installDir = SetupProgram.InstallDir;
            string dataDir = SetupProgram.DataDir;
            string version = SetupProgram.GetAppVersion();

            progress(8, "Checking existing installation...");
            string legacyExeDir = TryGetExistingTaskDir();

            progress(18, "Stopping running PowerGuard processes...");
            StopRunningProcesses();

            progress(30, "Preparing installation directory...");
            Directory.CreateDirectory(installDir);
            Directory.CreateDirectory(dataDir);

            // Preserve any existing user settings from previous portable/dev task directory
            if (!string.IsNullOrEmpty(legacyExeDir) && Directory.Exists(legacyExeDir))
            {
                MigrateUserFiles(legacyExeDir, dataDir);
            }

            // Clean old hashed Vite bundles so upgrades leave zero stale web assets
            string webDir = Path.Combine(installDir, "web");
            if (Directory.Exists(webDir))
            {
                try { Directory.Delete(webDir, true); } catch { }
            }

            progress(48, "Extracting PowerGuard v" + version + "...");
            ExtractPayload(installDir);

            progress(66, "Creating shortcuts...");
            string mainExe = Path.Combine(installDir, "PowerGuard.exe");
            string daemonExe = Path.Combine(installDir, "PowerGuard.Daemon.exe");
            string uninstallExe = Path.Combine(installDir, "Uninstall.exe");

            if (opts.StartMenuShortcut)
            {
                CreateShortcut(SetupProgram.StartMenuShortcutPath, mainExe, installDir, "PowerGuard — Intelligent Windows Power Manager");
            }
            if (opts.DesktopShortcut)
            {
                CreateShortcut(SetupProgram.DesktopShortcutPath, mainExe, installDir, "PowerGuard — Intelligent Windows Power Manager");
            }

            progress(78, "Registering in Windows Installed Apps...");
            WriteUninstallRegistry(installDir, mainExe, uninstallExe, version);

            progress(88, "Configuring background daemon & Modern Standby wake...");
            if (opts.StartAtLogin) RegisterScheduledTask(SetupProgram.MonitorTaskName, BuildMonitorTaskXml(daemonExe));
            if (opts.ArmWakeOnAc)
            {
                RegisterScheduledTask(SetupProgram.WakeTaskName, BuildWakeTaskXml(daemonExe));
                RunHidden("powercfg.exe", "/change hibernate-timeout-dc 0");
                RunHidden("powercfg.exe", "/setacvalueindex SCHEME_CURRENT SUB_SLEEP 7bc4a2f9-d8fc-4469-b07b-33eb785aaca0 0");
                RunHidden("powercfg.exe", "/setactive SCHEME_CURRENT");
            }

            progress(96, "Finalizing...");
            if (opts.LaunchAfter && File.Exists(mainExe))
            {
                Process.Start(new ProcessStartInfo { FileName = mainExe, WorkingDirectory = installDir, UseShellExecute = true });
            }

            progress(100, "PowerGuard v" + version + " installed successfully.");
        }

        public static void PerformUninstall(bool purgeData, Action<int, string> progress)
        {
            string installDir = SetupProgram.InstallDir;
            string dataDir = SetupProgram.DataDir;

            progress(15, "Stopping PowerGuard processes...");
            StopRunningProcesses();

            progress(35, "Removing scheduled tasks...");
            DeleteScheduledTask(SetupProgram.MonitorTaskName);
            DeleteScheduledTask(SetupProgram.WakeTaskName);

            progress(55, "Removing shortcuts...");
            SafeDeleteFile(SetupProgram.StartMenuShortcutPath);
            SafeDeleteFile(SetupProgram.DesktopShortcutPath);

            progress(72, "Unregistering from Windows Installed Apps...");
            try { Registry.CurrentUser.DeleteSubKeyTree(SetupProgram.UninstallRegPath, false); } catch { }

            if (purgeData && Directory.Exists(dataDir))
            {
                progress(85, "Removing user settings and logs...");
                try { Directory.Delete(dataDir, true); } catch { }
            }

            progress(95, "Removing application files...");
            ScheduleSelfDirectoryDelete(installDir);

            progress(100, "PowerGuard has been uninstalled.");
        }

        private static void StopRunningProcesses()
        {
            string[] names = new string[] { "PowerGuard", "PowerGuard.Daemon" };
            for (int n = 0; n < names.Length; n++)
            {
                try
                {
                    Process[] procs = Process.GetProcessesByName(names[n]);
                    for (int i = 0; i < procs.Length; i++)
                    {
                        try
                        {
                            if (procs[i].Id == Process.GetCurrentProcess().Id) continue;
                            procs[i].Kill();
                            procs[i].WaitForExit(3000);
                        }
                        catch { }
                        finally { procs[i].Dispose(); }
                    }
                }
                catch { }
            }
            Thread.Sleep(350);
        }

        private static void ExtractPayload(string targetDir)
        {
            using (Stream resStream = Assembly.GetExecutingAssembly().GetManifestResourceStream(SetupProgram.PayloadResourceName))
            {
                if (resStream == null) throw new InvalidOperationException("Embedded installer payload not found.");
                using (ZipArchive archive = new ZipArchive(resStream, ZipArchiveMode.Read))
                {
                    string fullRoot = Path.GetFullPath(targetDir);
                    if (!fullRoot.EndsWith(Path.DirectorySeparatorChar.ToString())) fullRoot += Path.DirectorySeparatorChar;

                    for (int i = 0; i < archive.Entries.Count; i++)
                    {
                        ZipArchiveEntry entry = archive.Entries[i];
                        string rel = entry.FullName.Replace('/', Path.DirectorySeparatorChar);
                        if (string.IsNullOrEmpty(rel)) continue;

                        string destPath = Path.GetFullPath(Path.Combine(targetDir, rel));
                        if (!destPath.StartsWith(fullRoot, StringComparison.OrdinalIgnoreCase)) continue;

                        if (entry.FullName.EndsWith("/") || entry.FullName.EndsWith("\\"))
                        {
                            Directory.CreateDirectory(destPath);
                            continue;
                        }

                        string parent = Path.GetDirectoryName(destPath);
                        if (!string.IsNullOrEmpty(parent)) Directory.CreateDirectory(parent);

                        using (Stream entryStream = entry.Open())
                        using (FileStream fs = new FileStream(destPath, FileMode.Create, FileAccess.Write, FileShare.None))
                        {
                            entryStream.CopyTo(fs);
                        }
                    }
                }
            }
        }

        private static void MigrateUserFiles(string srcDir, string dstDir)
        {
            try
            {
                if (string.Equals(srcDir.TrimEnd('\\'), dstDir.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase)) return;
                string[] files = new string[] { "config.json", "sessions.json", "powerguard.log" };
                for (int i = 0; i < files.Length; i++)
                {
                    string src = Path.Combine(srcDir, files[i]);
                    string dst = Path.Combine(dstDir, files[i]);
                    if (File.Exists(src) && !File.Exists(dst))
                    {
                        try { File.Copy(src, dst, false); } catch { }
                    }
                }
            }
            catch { }
        }

        private static void WriteUninstallRegistry(string installDir, string mainExe, string uninstallExe, string version)
        {
            long totalBytes = 0;
            try
            {
                string[] files = Directory.GetFiles(installDir, "*", SearchOption.AllDirectories);
                for (int i = 0; i < files.Length; i++) totalBytes += new FileInfo(files[i]).Length;
            }
            catch { }
            int sizeKb = Math.Max(512, (int)Math.Ceiling(totalBytes / 1024.0));

            using (RegistryKey key = Registry.CurrentUser.CreateSubKey(SetupProgram.UninstallRegPath))
            {
                if (key == null) return;
                key.SetValue("DisplayName", SetupProgram.AppName, RegistryValueKind.String);
                key.SetValue("DisplayVersion", version, RegistryValueKind.String);
                key.SetValue("Publisher", SetupProgram.Publisher, RegistryValueKind.String);
                key.SetValue("DisplayIcon", mainExe + ",0", RegistryValueKind.String);
                key.SetValue("InstallLocation", installDir, RegistryValueKind.String);
                key.SetValue("UninstallString", "\"" + uninstallExe + "\"", RegistryValueKind.String);
                key.SetValue("QuietUninstallString", "\"" + uninstallExe + "\" --silent", RegistryValueKind.String);
                key.SetValue("InstallDate", DateTime.Now.ToString("yyyyMMdd"), RegistryValueKind.String);
                key.SetValue("URLInfoAbout", SetupProgram.RepoUrl, RegistryValueKind.String);
                key.SetValue("EstimatedSize", sizeKb, RegistryValueKind.DWord);
                key.SetValue("NoModify", 1, RegistryValueKind.DWord);
                key.SetValue("NoRepair", 1, RegistryValueKind.DWord);
            }
        }

        private static void CreateShortcut(string shortcutPath, string targetPath, string workingDir, string description)
        {
            object shellObj = null, linkObj = null;
            try
            {
                string dir = Path.GetDirectoryName(shortcutPath);
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                Type t = Type.GetTypeFromProgID("WScript.Shell");
                shellObj = Activator.CreateInstance(t);
                dynamic shell = shellObj;
                linkObj = shell.CreateShortcut(shortcutPath);
                dynamic link = linkObj;
                link.TargetPath = targetPath;
                link.WorkingDirectory = workingDir;
                link.Description = description;
                link.IconLocation = targetPath + ",0";
                link.Save();
            }
            finally
            {
                ReleaseCom(linkObj);
                ReleaseCom(shellObj);
            }
        }

        private static string TryGetExistingTaskDir()
        {
            object svcObj = null, folderObj = null, taskObj = null;
            try
            {
                Type t = Type.GetTypeFromProgID("Schedule.Service");
                if (t == null) return null;
                svcObj = Activator.CreateInstance(t);
                dynamic svc = svcObj;
                svc.Connect();
                folderObj = svc.GetFolder("\\");
                dynamic folder = folderObj;
                taskObj = folder.GetTask(SetupProgram.MonitorTaskName);
                dynamic task = taskObj;
                string xml = (string)task.Xml;
                int a = xml.IndexOf("<Command>", StringComparison.OrdinalIgnoreCase);
                int b = xml.IndexOf("</Command>", StringComparison.OrdinalIgnoreCase);
                if (a >= 0 && b > a)
                {
                    string cmd = xml.Substring(a + 9, b - (a + 9)).Trim().Trim('"');
                    if (File.Exists(cmd)) return Path.GetDirectoryName(cmd);
                }
            }
            catch { }
            finally { ReleaseCom(taskObj); ReleaseCom(folderObj); ReleaseCom(svcObj); }
            return null;
        }

        private static void RegisterScheduledTask(string name, string xml)
        {
            object svcObj = null, folderObj = null;
            try
            {
                Type t = Type.GetTypeFromProgID("Schedule.Service");
                svcObj = Activator.CreateInstance(t);
                dynamic svc = svcObj;
                svc.Connect();
                folderObj = svc.GetFolder("\\");
                dynamic folder = folderObj;
                folder.RegisterTask(name, xml, 6, null, null, 3, null);
            }
            finally { ReleaseCom(folderObj); ReleaseCom(svcObj); }
        }

        private static void DeleteScheduledTask(string name)
        {
            object svcObj = null, folderObj = null;
            try
            {
                Type t = Type.GetTypeFromProgID("Schedule.Service");
                svcObj = Activator.CreateInstance(t);
                dynamic svc = svcObj;
                svc.Connect();
                folderObj = svc.GetFolder("\\");
                dynamic folder = folderObj;
                folder.DeleteTask(name, 0);
            }
            catch { }
            finally { ReleaseCom(folderObj); ReleaseCom(svcObj); }
        }

        private static string BuildMonitorTaskXml(string daemonExe)
        {
            string u = SecurityElement.Escape(Environment.UserDomainName + "\\" + Environment.UserName);
            string e = SecurityElement.Escape(daemonExe);
            return "<?xml version=\"1.0\" encoding=\"UTF-16\"?>\r\n" +
                "<Task version=\"1.2\" xmlns=\"http://schemas.microsoft.com/windows/2004/02/mit/task\">\r\n" +
                "  <RegistrationInfo><Author>" + u + "</Author><Description>Starts headless PowerGuard Daemon in the system tray at login.</Description></RegistrationInfo>\r\n" +
                "  <Triggers><LogonTrigger><Enabled>true</Enabled><UserId>" + u + "</UserId></LogonTrigger></Triggers>\r\n" +
                "  <Principals><Principal id=\"Author\"><UserId>" + u + "</UserId><LogonType>InteractiveToken</LogonType><RunLevel>LeastPrivilege</RunLevel></Principal></Principals>\r\n" +
                "  <Settings><MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy><DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries><StopIfGoingOnBatteries>false</StopIfGoingOnBatteries><AllowHardTerminate>true</AllowHardTerminate><StartWhenAvailable>true</StartWhenAvailable><AllowStartOnDemand>true</AllowStartOnDemand><Enabled>true</Enabled><ExecutionTimeLimit>PT0S</ExecutionTimeLimit><Priority>7</Priority><RestartOnFailure><Interval>PT1M</Interval><Count>3</Count></RestartOnFailure></Settings>\r\n" +
                "  <Actions Context=\"Author\"><Exec><Command>" + e + "</Command><Arguments>--tray</Arguments></Exec></Actions>\r\n" +
                "</Task>";
        }

        private static string BuildWakeTaskXml(string daemonExe)
        {
            string u = SecurityElement.Escape(Environment.UserDomainName + "\\" + Environment.UserName);
            string e = SecurityElement.Escape(daemonExe);
            string q = SecurityElement.Escape("<QueryList><Query Id=\"0\" Path=\"System\"><Select Path=\"System\">*[System[Provider[@Name='Microsoft-Windows-Kernel-Power'] and EventID=105] and EventData[Data[@Name='AcOnline']='true']]</Select></Query></QueryList>");
            return "<?xml version=\"1.0\" encoding=\"UTF-16\"?>\r\n" +
                "<Task version=\"1.2\" xmlns=\"http://schemas.microsoft.com/windows/2004/02/mit/task\">\r\n" +
                "  <RegistrationInfo><Author>" + u + "</Author><Description>Wakes laptop out of Modern Standby when AC power reconnects.</Description></RegistrationInfo>\r\n" +
                "  <Triggers><EventTrigger><Enabled>true</Enabled><Subscription>" + q + "</Subscription></EventTrigger></Triggers>\r\n" +
                "  <Principals><Principal id=\"Author\"><UserId>" + u + "</UserId><LogonType>InteractiveToken</LogonType><RunLevel>LeastPrivilege</RunLevel></Principal></Principals>\r\n" +
                "  <Settings><MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy><DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries><StopIfGoingOnBatteries>false</StopIfGoingOnBatteries><AllowHardTerminate>true</AllowHardTerminate><StartWhenAvailable>false</StartWhenAvailable><AllowStartOnDemand>true</AllowStartOnDemand><Enabled>true</Enabled><WakeToRun>true</WakeToRun><ExecutionTimeLimit>PT2M</ExecutionTimeLimit><Priority>5</Priority></Settings>\r\n" +
                "  <Actions Context=\"Author\"><Exec><Command>" + e + "</Command><Arguments>--wake</Arguments></Exec></Actions>\r\n" +
                "</Task>";
        }

        private static void ScheduleSelfDirectoryDelete(string dir)
        {
            if (!Directory.Exists(dir)) return;
            try
            {
                string args = string.Format("/c ping 127.0.0.1 -n 3 > nul & rmdir /s /q \"{0}\"", dir);
                Process.Start(new ProcessStartInfo
                {
                    FileName = "cmd.exe",
                    Arguments = args,
                    WindowStyle = ProcessWindowStyle.Hidden,
                    CreateNoWindow = true,
                    UseShellExecute = false
                });
            }
            catch { }
        }

        private static void RunHidden(string fileName, string arguments)
        {
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo { FileName = fileName, Arguments = arguments, UseShellExecute = false, CreateNoWindow = true };
                using (Process p = Process.Start(psi)) { if (p != null) p.WaitForExit(8000); }
            }
            catch { }
        }

        private static void SafeDeleteFile(string path)
        {
            try { if (File.Exists(path)) File.Delete(path); } catch { }
        }

        private static void ReleaseCom(object o)
        {
            if (o != null && Marshal.IsComObject(o))
            {
                try { Marshal.FinalReleaseComObject(o); } catch { }
            }
        }
    }

    public sealed class SetupForm : Form
    {
        private const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;
        private const int DWMWA_WINDOW_CORNER_PREFERENCE = 33;
        private const int DWMWA_BORDER_COLOR = 34;
        private const int WM_NCLBUTTONDOWN = 0x00A1;
        private const int HTCAPTION = 2;

        [DllImport("dwmapi.dll", PreserveSig = true)]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);
        [DllImport("user32.dll")] private static extern bool ReleaseCapture();
        [DllImport("user32.dll")] private static extern IntPtr SendMessage(IntPtr hWnd, int Msg, int wParam, int lParam);

        private readonly bool _isUninstaller;
        private readonly float _dpi;
        private readonly bool _isUpdate;
        private readonly string _version;

        private CheckBox _chkStartMenu;
        private CheckBox _chkDesktop;
        private CheckBox _chkLogin;
        private CheckBox _chkWake;
        private CheckBox _chkLaunch;
        private CheckBox _chkPurgeData;
        private Label _statusLabel;
        private Panel _progressTrack;
        private Panel _progressFill;
        private Button _primaryBtn;
        private Button _cancelBtn;
        private int _progressPct;
        private bool _running;
        private bool _completed;

        public SetupForm(bool isUninstaller)
        {
            _isUninstaller = isUninstaller;
            _version = SetupProgram.GetAppVersion();
            _isUpdate = !isUninstaller && SetupEngine.IsAlreadyInstalled();

            using (Graphics dg = Graphics.FromHwnd(IntPtr.Zero))
            {
                _dpi = Math.Max(1.0f, dg.DpiX / 96.0f);
            }

            Text = isUninstaller ? "Uninstall PowerGuard" : "PowerGuard Setup";
            StartPosition = FormStartPosition.CenterScreen;
            FormBorderStyle = FormBorderStyle.None;
            ClientSize = new Size(S(480), S(isUninstaller ? 310 : 440));
            BackColor = Color.FromArgb(12, 14, 19);
            ForeColor = Color.FromArgb(244, 244, 248);
            DoubleBuffered = true;
            Font = new Font("Segoe UI", 9.5f, FontStyle.Regular);
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

            BuildUi();
        }

        private int S(int px) { return (int)Math.Round(px * _dpi); }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            try
            {
                int dark = 1;
                DwmSetWindowAttribute(Handle, DWMWA_USE_IMMERSIVE_DARK_MODE, ref dark, sizeof(int));
                int round = 2;
                DwmSetWindowAttribute(Handle, DWMWA_WINDOW_CORNER_PREFERENCE, ref round, sizeof(int));
                int border = 0x003C322E;
                DwmSetWindowAttribute(Handle, DWMWA_BORDER_COLOR, ref border, sizeof(int));
            }
            catch { }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            // Subtle dark radial top highlight
            using (LinearGradientBrush bg = new LinearGradientBrush(
                ClientRectangle,
                Color.FromArgb(22, 25, 34),
                Color.FromArgb(10, 11, 16),
                LinearGradientMode.Vertical))
            {
                g.FillRectangle(bg, ClientRectangle);
            }

            // Crisp brand shield in top-left header
            DrawShield(g, S(26), S(24), S(38));

            // Hairline divider under header
            using (Pen p = new Pen(Color.FromArgb(24, 255, 255, 255), 1f))
            {
                g.DrawLine(p, S(26), S(82), ClientSize.Width - S(26), S(82));
            }
        }

        private static void DrawShield(Graphics g, int x, int y, int size)
        {
            float s = size / 36f;
            using (GraphicsPath shield = new GraphicsPath())
            {
                shield.AddLine(x + 18f * s, y + 2.5f * s, x + 31f * s, y + 8.6f * s);
                shield.AddLine(x + 31f * s, y + 8.6f * s, x + 31f * s, y + 18.8f * s);
                shield.AddBezier(
                    x + 31f * s, y + 18.8f * s,
                    x + 31f * s, y + 26.2f * s,
                    x + 25.4f * s, y + 31.4f * s,
                    x + 18f * s, y + 33.8f * s);
                shield.AddBezier(
                    x + 18f * s, y + 33.8f * s,
                    x + 10.6f * s, y + 31.4f * s,
                    x + 5f * s, y + 26.2f * s,
                    x + 5f * s, y + 18.8f * s);
                shield.AddLine(x + 5f * s, y + 18.8f * s, x + 5f * s, y + 8.6f * s);
                shield.CloseFigure();

                RectangleF rect = new RectangleF(x, y, Math.Max(1f, size), Math.Max(1f, size));
                using (LinearGradientBrush fill = new LinearGradientBrush(
                    rect,
                    Color.FromArgb(255, 34, 38, 48),
                    Color.FromArgb(255, 11, 13, 19),
                    LinearGradientMode.Vertical))
                using (Pen rim = new Pen(Color.FromArgb(225, 228, 228, 236), Math.Max(1.3f, 1.65f * s)))
                {
                    rim.LineJoin = LineJoin.Round;
                    g.FillPath(fill, shield);
                    g.DrawPath(rim, shield);
                }
            }

            PointF[] bolt = new PointF[]
            {
                new PointF(x + 19.8f * s, y + 8.8f * s),
                new PointF(x + 12.2f * s, y + 19.0f * s),
                new PointF(x + 17.6f * s, y + 19.0f * s),
                new PointF(x + 16.2f * s, y + 27.2f * s),
                new PointF(x + 23.8f * s, y + 17.0f * s),
                new PointF(x + 18.4f * s, y + 17.0f * s)
            };
            using (SolidBrush boltB = new SolidBrush(Color.FromArgb(250, 250, 252)))
            {
                g.FillPolygon(boltB, bolt);
            }
        }

        private void BuildUi()
        {
            MouseDown += delegate(object sender, MouseEventArgs e)
            {
                if (e.Button == MouseButtons.Left) { ReleaseCapture(); SendMessage(Handle, WM_NCLBUTTONDOWN, HTCAPTION, 0); }
            };

            // Close button (top-right)
            Button closeBtn = new Button
            {
                Text = "✕",
                FlatStyle = FlatStyle.Flat,
                ForeColor = Color.FromArgb(161, 161, 170),
                BackColor = Color.Transparent,
                Size = new Size(S(32), S(32)),
                Location = new Point(ClientSize.Width - S(46), S(16)),
                Cursor = Cursors.Hand,
                TabStop = false
            };
            closeBtn.FlatAppearance.BorderSize = 0;
            closeBtn.FlatAppearance.MouseOverBackColor = Color.FromArgb(200, 225, 29, 72);
            closeBtn.Click += delegate { if (!_running) Close(); };
            Controls.Add(closeBtn);

            Label title = new Label
            {
                Text = _isUninstaller ? "Uninstall PowerGuard" : (_isUpdate ? "Update PowerGuard" : "Install PowerGuard"),
                Font = new Font("Segoe UI Semibold", 13.5f, FontStyle.Bold),
                ForeColor = Color.White,
                BackColor = Color.Transparent,
                AutoSize = true,
                Location = new Point(S(76), S(23))
            };
            Controls.Add(title);

            string existingVer = SetupEngine.GetInstalledVersion();
            string subText = _isUninstaller
                ? "Remove PowerGuard, shortcuts, and background tasks"
                : (_isUpdate && !string.IsNullOrEmpty(existingVer)
                    ? string.Format("v{0} → v{1} · Settings & history preserved", existingVer, _version)
                    : string.Format("v{0} · Lightweight Windows Power Automation", _version));

            Label subtitle = new Label
            {
                Text = subText,
                Font = new Font("Segoe UI", 8.8f),
                ForeColor = Color.FromArgb(161, 161, 170),
                BackColor = Color.Transparent,
                AutoSize = true,
                Location = new Point(S(77), S(49))
            };
            Controls.Add(subtitle);

            int y = S(98);

            if (_isUninstaller)
            {
                Label desc = new Label
                {
                    Text = "PowerGuard will stop the background tray daemon, remove its scheduled tasks and shortcuts, and delete files from:\n" + SetupProgram.InstallDir,
                    ForeColor = Color.FromArgb(212, 212, 216),
                    BackColor = Color.Transparent,
                    Size = new Size(ClientSize.Width - S(52), S(62)),
                    Location = new Point(S(26), y)
                };
                Controls.Add(desc);
                y += S(70);

                _chkPurgeData = MakeCheck("Also delete saved settings, logs & outage history", false, S(26), y);
                Controls.Add(_chkPurgeData);
                y += S(38);
            }
            else
            {
                Label pathLabel = new Label
                {
                    Text = "Install folder:  " + SetupProgram.InstallDir,
                    Font = new Font("Segoe UI", 8.5f),
                    ForeColor = Color.FromArgb(148, 163, 184),
                    BackColor = Color.Transparent,
                    AutoSize = true,
                    Location = new Point(S(26), y)
                };
                Controls.Add(pathLabel);
                y += S(30);

                _chkStartMenu = MakeCheck("Add PowerGuard to Start Menu", true, S(26), y); Controls.Add(_chkStartMenu); y += S(32);
                _chkDesktop   = MakeCheck("Create Desktop shortcut", true, S(26), y); Controls.Add(_chkDesktop); y += S(32);
                _chkLogin     = MakeCheck("Start headless tray daemon at Windows login (~5 MB RAM)", true, S(26), y); Controls.Add(_chkLogin); y += S(32);
                _chkWake      = MakeCheck("Arm automatic Wake-on-AC (Modern Standby Event 105)", true, S(26), y); Controls.Add(_chkWake); y += S(32);
                _chkLaunch    = MakeCheck("Launch PowerGuard after installation", true, S(26), y); Controls.Add(_chkLaunch); y += S(38);
            }

            _statusLabel = new Label
            {
                Text = _isUninstaller ? "Ready to uninstall." : "Ready to install. No administrator rights required.",
                Font = new Font("Segoe UI", 8.8f),
                ForeColor = Color.FromArgb(161, 161, 170),
                BackColor = Color.Transparent,
                Size = new Size(ClientSize.Width - S(52), S(22)),
                Location = new Point(S(26), y)
            };
            Controls.Add(_statusLabel);
            y += S(26);

            _progressTrack = new Panel
            {
                BackColor = Color.FromArgb(30, 34, 44),
                Size = new Size(ClientSize.Width - S(52), S(6)),
                Location = new Point(S(26), y)
            };
            _progressFill = new Panel
            {
                BackColor = _isUninstaller ? Color.FromArgb(244, 63, 94) : Color.FromArgb(52, 211, 153),
                Size = new Size(0, S(6)),
                Location = new Point(0, 0)
            };
            _progressTrack.Controls.Add(_progressFill);
            Controls.Add(_progressTrack);

            int btnY = ClientSize.Height - S(58);
            _primaryBtn = new Button
            {
                Text = _isUninstaller ? "Uninstall" : (_isUpdate ? "Update Now" : "Install"),
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI Semibold", 9.5f, FontStyle.Bold),
                BackColor = _isUninstaller ? Color.FromArgb(225, 29, 72) : Color.FromArgb(244, 244, 248),
                ForeColor = _isUninstaller ? Color.White : Color.FromArgb(12, 14, 19),
                Size = new Size(S(126), S(36)),
                Location = new Point(ClientSize.Width - S(152), btnY),
                Cursor = Cursors.Hand
            };
            _primaryBtn.FlatAppearance.BorderSize = 0;
            _primaryBtn.Click += PrimaryBtn_Click;
            Controls.Add(_primaryBtn);

            _cancelBtn = new Button
            {
                Text = "Cancel",
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9.2f),
                BackColor = Color.FromArgb(26, 29, 38),
                ForeColor = Color.FromArgb(212, 212, 216),
                Size = new Size(S(96), S(36)),
                Location = new Point(ClientSize.Width - S(258), btnY),
                Cursor = Cursors.Hand
            };
            _cancelBtn.FlatAppearance.BorderColor = Color.FromArgb(52, 56, 68);
            _cancelBtn.FlatAppearance.BorderSize = 1;
            _cancelBtn.Click += delegate { if (!_running) Close(); };
            Controls.Add(_cancelBtn);
        }

        private CheckBox MakeCheck(string text, bool checkedByDefault, int x, int y)
        {
            return new CheckBox
            {
                Text = text,
                Checked = checkedByDefault,
                ForeColor = Color.FromArgb(228, 228, 231),
                BackColor = Color.Transparent,
                AutoSize = true,
                Location = new Point(x, y),
                Cursor = Cursors.Hand
            };
        }

        private void PrimaryBtn_Click(object sender, EventArgs e)
        {
            if (_completed) { Close(); return; }
            if (_running) return;
            _running = true;

            _primaryBtn.Enabled = false;
            _cancelBtn.Enabled = false;
            SetCheckboxesEnabled(false);

            bool purge = _isUninstaller && _chkPurgeData != null && _chkPurgeData.Checked;
            InstallOptions opts = _isUninstaller ? null : new InstallOptions
            {
                StartMenuShortcut = _chkStartMenu.Checked,
                DesktopShortcut = _chkDesktop.Checked,
                StartAtLogin = _chkLogin.Checked,
                ArmWakeOnAc = _chkWake.Checked,
                LaunchAfter = _chkLaunch.Checked
            };

            Thread worker = new Thread(delegate()
            {
                try
                {
                    if (_isUninstaller) SetupEngine.PerformUninstall(purge, UpdateProgress);
                    else SetupEngine.PerformInstall(opts, UpdateProgress);

                    BeginInvoke(new Action(delegate
                    {
                        _running = false;
                        _completed = true;
                        _primaryBtn.Text = "Finish";
                        _primaryBtn.BackColor = Color.FromArgb(52, 211, 153);
                        _primaryBtn.ForeColor = Color.FromArgb(10, 12, 17);
                        _primaryBtn.Enabled = true;
                        _cancelBtn.Visible = false;
                        _statusLabel.ForeColor = Color.FromArgb(110, 231, 183);
                    }));
                }
                catch (Exception ex)
                {
                    BeginInvoke(new Action(delegate
                    {
                        _running = false;
                        _primaryBtn.Enabled = true;
                        _cancelBtn.Enabled = true;
                        SetCheckboxesEnabled(true);
                        _statusLabel.ForeColor = Color.FromArgb(251, 113, 133);
                        _statusLabel.Text = "Error: " + ex.Message;
                    }));
                }
            }) { IsBackground = true };
            worker.Start();
        }

        private void SetCheckboxesEnabled(bool enabled)
        {
            if (_chkStartMenu != null) _chkStartMenu.Enabled = enabled;
            if (_chkDesktop != null) _chkDesktop.Enabled = enabled;
            if (_chkLogin != null) _chkLogin.Enabled = enabled;
            if (_chkWake != null) _chkWake.Enabled = enabled;
            if (_chkLaunch != null) _chkLaunch.Enabled = enabled;
            if (_chkPurgeData != null) _chkPurgeData.Enabled = enabled;
        }

        private void UpdateProgress(int pct, string msg)
        {
            if (IsDisposed) return;
            BeginInvoke(new Action(delegate
            {
                _progressPct = Math.Max(0, Math.Min(100, pct));
                _progressFill.Width = (int)Math.Round(_progressTrack.Width * (_progressPct / 100.0));
                _statusLabel.Text = msg;
            }));
        }
    }
}
