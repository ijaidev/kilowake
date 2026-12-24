using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.Serialization;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace PowerGuard.Daemon
{
    [DataContract]
    public class DaemonStateDto
    {
        [DataMember] public BatteryTelemetry telemetry { get; set; }
        [DataMember] public BatteryHardwareInfo hardware { get; set; }
        [DataMember] public AppConfig config { get; set; }
        [DataMember] public WindowsPowerSettings windowsSettings { get; set; }
        [DataMember] public SystemHealthReport health { get; set; }
        [DataMember] public string statusText { get; set; }
        [DataMember] public string statusTone { get; set; } // green | cyan | amber | rose | neutral
        [DataMember] public string activePowerRequestMode { get; set; }
        [DataMember] public bool keyboardBacklightSupported { get; set; }
        [DataMember] public int graceCountdown { get; set; }
        [DataMember] public int testSleepCountdown { get; set; }
        [DataMember] public int snoozeRemainingMin { get; set; }
        [DataMember] public int cooldownRemainingSec { get; set; }
        [DataMember] public bool lidOpen { get; set; }
        [DataMember] public bool energySaverOn { get; set; }
        [DataMember] public double daemonRamMb { get; set; }
        [DataMember] public List<double> batteryHistory { get; set; }
        [DataMember] public List<SleepSessionRecord> sessions { get; set; }
    }

    [DataContract] public class PowerModeReq { [DataMember] public int mode { get; set; } }
    [DataContract] public class WinPowerReq { [DataMember] public string sub { get; set; } [DataMember] public string setting { get; set; } [DataMember] public bool isAc { get; set; } [DataMember] public int value { get; set; } }
    [DataContract] public class MinutesReq { [DataMember] public int minutes { get; set; } }
    [DataContract] public class SecondsReq { [DataMember] public int seconds { get; set; } }
    [DataContract] public class BoolReq { [DataMember] public bool value { get; set; } }
    [DataContract] public class TaskReq { [DataMember] public string name { get; set; } [DataMember] public bool enabled { get; set; } }
    [DataContract] public class ActionReq { [DataMember] public string action { get; set; } [DataMember] public int minutes { get; set; } }
    [DataContract] public class SimpleResp { [DataMember] public bool ok { get; set; } [DataMember] public string message { get; set; } [DataMember] public bool actual { get; set; } }
    [DataContract] public class LogsResp { [DataMember] public string[] lines { get; set; } }

    /// <summary>
    /// Thin headless daemon coordinator (~5 MB idle RAM, 0% idle CPU).
    /// Wires Win32 WM_POWERBROADCAST notifications, system tray UI, TTL caches, and the loopback JSON API
    /// to PowerArbitrator (single source of truth for power priority & AC<->DC transitions).
    /// </summary>
    public sealed class DaemonContext : ApplicationContext
    {
        private readonly object _stateLock = new object();
        private readonly string _daemonExePath;
        private readonly string _uiExePath;
        private readonly string _apiToken;
        private readonly string _apiUrl;

        private readonly PowerArbitrator _arb;
        private HiddenBroadcastForm _msgForm;
        private PowerNotificationRegistration _powerReg;
        private NotifyIcon _trayIcon;
        private GlassTrayMenu _trayMenu;
        private ToolStripMenuItem _trayToggleAutoSleep;
        private HttpListener _http;
        private Thread _httpThread;
        private System.Windows.Forms.Timer _countdownTimer;
        private System.Windows.Forms.Timer _dimTimer;
        private System.Windows.Forms.Timer _trimTimer;

        // Cached OS reads to keep /api/state latency < 10 ms & zero background overhead
        private BatteryHardwareInfo _hwInfo;
        private DateTime _lastHwRefresh = DateTime.MinValue;
        private WindowsPowerSettings _cachedWinSettings;
        private DateTime _lastWinSettingsRefresh = DateTime.MinValue;
        private bool _cachedWakeTaskEnabled;
        private bool _cachedStartupTaskEnabled;
        private DateTime _lastTaskRefresh = DateTime.MinValue;
        private DateTime _lastApiHit = DateTime.MinValue;
        private bool _trimmedSinceLastApi;
        private volatile bool _stopping;

        public DaemonContext()
        {
            _daemonExePath = Process.GetCurrentProcess().MainModule.FileName;
            _uiExePath = Path.Combine(AppConfig.BaseDir, "PowerGuard.exe");

            AppConfig initialCfg = AppConfig.Load();
            _hwInfo = PowerEngine.GetBatteryHardwareInfo();
            _lastHwRefresh = DateTime.Now;
            _cachedWinSettings = PowerEngine.GetAllWindowsPowerSettings();
            _lastWinSettingsRefresh = DateTime.Now;
            _cachedWakeTaskEnabled = PowerEngine.IsScheduledTaskEnabled(PowerEngine.WakeTaskName);
            _cachedStartupTaskEnabled = PowerEngine.IsScheduledTaskEnabled(PowerEngine.MonitorTaskName);
            _lastTaskRefresh = DateTime.Now;

            _apiToken = GenerateToken();
            _apiUrl = string.Format("http://127.0.0.1:{0}/", FindFreePort());

            // Hidden Win32 message receiver for kernel WM_POWERBROADCAST
            _msgForm = new HiddenBroadcastForm(OnPowerBroadcast);
            IntPtr hwnd = _msgForm.Handle;
            _powerReg = new PowerNotificationRegistration(hwnd);

            // Timers ONLY run when actively needed (0 CPU wakeups otherwise!)
            _countdownTimer = new System.Windows.Forms.Timer { Interval = 1000 };
            _countdownTimer.Tick += delegate { _arb.OnCountdownTick(); RefreshTrayTooltip(); };

            _dimTimer = new System.Windows.Forms.Timer { Interval = 1000 };
            _dimTimer.Tick += delegate { _arb.OnDimTimerTick(); };

            _arb = new PowerArbitrator(
                _stateLock,
                initialCfg,
                delegate { return (_msgForm != null && !_msgForm.IsDisposed) ? _msgForm.Handle : IntPtr.Zero; },
                GetCachedWinSettings,
                ShowPreSleepBalloon,
                SyncTimers);

            SetupTray();
            StartHttpServer();
            WriteEndpointFile();

            _arb.Evaluate(true);
            RefreshTrayTooltip();

            AppLogger.Log("Daemon", string.Format("PowerGuard Daemon started (PID={0}, API={1}, ModernStandby={2}, KbdBacklight={3}).",
                Process.GetCurrentProcess().Id, _apiUrl, PowerEngine.IsModernStandby(), HardwareControl.IsKeyboardBacklightSupported()),
                initialCfg.EnableLogging);

            // Auto-trim working set 3s after startup and 10s after UI closes (~5 MB idle RAM)
            bool initialTrimmed = false;
            _trimTimer = new System.Windows.Forms.Timer { Interval = 3000 };
            _trimTimer.Tick += delegate
            {
                if (!initialTrimmed)
                {
                    initialTrimmed = true;
                    _trimTimer.Interval = 10000;
                    PowerEngine.TrimMemory();
                    return;
                }
                if (!_trimmedSinceLastApi && (DateTime.Now - _lastApiHit).TotalSeconds >= 10)
                {
                    _trimmedSinceLastApi = true;
                    PowerEngine.TrimMemory();
                }
            };
            _trimTimer.Start();
        }

        private WindowsPowerSettings GetCachedWinSettings()
        {
            DateTime now = DateTime.Now;
            if ((now - _lastWinSettingsRefresh).TotalSeconds >= 4 || _cachedWinSettings == null)
            {
                _cachedWinSettings = PowerEngine.GetAllWindowsPowerSettings();
                _lastWinSettingsRefresh = now;
            }
            return _cachedWinSettings;
        }

        private void SyncTimers()
        {
            if (_msgForm == null || _msgForm.IsDisposed) return;
            if (_msgForm.InvokeRequired) { _msgForm.BeginInvoke(new Action(SyncTimers)); return; }

            bool needCountdown = _arb.NeedsCountdownTimer;
            if (needCountdown && !_countdownTimer.Enabled) _countdownTimer.Start();
            else if (!needCountdown && _countdownTimer.Enabled) _countdownTimer.Stop();

            bool needDim = _arb.NeedsDimTimer;
            if (needDim)
            {
                int desiredInterval = _arb.IsDcDimActive ? 250 : 1000;
                if (_dimTimer.Interval != desiredInterval) _dimTimer.Interval = desiredInterval;
                if (!_dimTimer.Enabled) _dimTimer.Start();
            }
            else if (_dimTimer.Enabled)
            {
                _dimTimer.Stop();
            }
        }

        private void ShowPreSleepBalloon(int pct, int graceSec)
        {
            if (_msgForm == null || _msgForm.IsDisposed || _trayIcon == null) return;
            if (_msgForm.InvokeRequired) { _msgForm.BeginInvoke(new Action(delegate { ShowPreSleepBalloon(pct, graceSec); })); return; }
            try
            {
                _trayIcon.ShowBalloonTip(4000, "PowerGuard — Low Battery",
                    string.Format("Battery at {0}%. Sleeping in {1}s — click to cancel.", pct, graceSec),
                    ToolTipIcon.Warning);
            }
            catch { }
        }

        // ==================== SYSTEM TRAY ====================

        private void SetupTray()
        {
            _trayIcon = new NotifyIcon { Text = "PowerGuard", Visible = true };
            _trayIcon.Icon = BrandIconRenderer.CreateBrandTrayIcon();
            _trayIcon.MouseUp += delegate(object sender, MouseEventArgs e)
            {
                if (e.Button == MouseButtons.Left)
                {
                    try
                    {
                        MethodInfo mi = typeof(NotifyIcon).GetMethod("ShowContextMenu", BindingFlags.Instance | BindingFlags.NonPublic);
                        if (mi != null) mi.Invoke(_trayIcon, null);
                    }
                    catch { }
                }
            };
            _trayIcon.DoubleClick += delegate { LaunchUiWindow(); };
            _trayIcon.BalloonTipClicked += delegate { LaunchUiWindow(); };

            _trayMenu = new GlassTrayMenu();
            _trayMenu.Opening += delegate { RefreshTrayMenuHeader(); };

            _trayMenu.AddGlassItem("Open PowerGuard", "open", delegate { LaunchUiWindow(); }, true, false);
            _trayToggleAutoSleep = _trayMenu.AddGlassItem("Pause Auto-Sleep", "pause", delegate { _arb.ToggleAutoSleep(); RefreshTrayTooltip(); });

            ToolStripMenuItem snz = _trayMenu.AddGlassSubmenu("Snooze Auto-Sleep", "clock");
            snz.DropDownItems.Add(GlassTrayMenu.CreateSubItem("30 minutes", "clock", delegate { _arb.SetSnooze(30); RefreshTrayTooltip(); }));
            snz.DropDownItems.Add(GlassTrayMenu.CreateSubItem("1 hour", "clock", delegate { _arb.SetSnooze(60); RefreshTrayTooltip(); }));
            snz.DropDownItems.Add(GlassTrayMenu.CreateSubItem("2 hours", "clock", delegate { _arb.SetSnooze(120); RefreshTrayTooltip(); }));
            snz.DropDownItems.Add(new ToolStripSeparator());
            snz.DropDownItems.Add(GlassTrayMenu.CreateSubItem("Resume Now", "play", delegate { _arb.SetSnooze(0); RefreshTrayTooltip(); }));

            _trayMenu.AddGlassItem("Sleep Now", "moon", delegate { _arb.TriggerManualSleep("tray"); });
            _trayMenu.AddGlassItem("Display Off", "screen", delegate { _arb.TurnDisplayOffManual(); });

            _trayMenu.AddGlassSeparator();
            _trayMenu.AddGlassItem("Exit PowerGuard", "exit", delegate { ShutdownDaemon(); }, false, true);

            _trayIcon.ContextMenuStrip = _trayMenu;
        }

        private void RefreshTrayTooltip()
        {
            if (_trayIcon == null || _msgForm == null || _msgForm.IsDisposed) return;
            if (_msgForm.InvokeRequired) { _msgForm.BeginInvoke(new Action(RefreshTrayTooltip)); return; }
            try
            {
                BatteryTelemetry snap = PowerEngine.GetBatteryTelemetry(_arb.Config.BatteryThresholdPercent);
                int pct = snap.HasBattery ? snap.Percent : 100;
                string tip = string.Format("PowerGuard: {0}% ({1})", pct, snap.StatusLabel);
                _trayIcon.Text = (tip.Length > 63) ? tip.Substring(0, 63) : tip;
            }
            catch { }
        }

        private void RefreshTrayMenuHeader()
        {
            if (_trayMenu == null) return;
            string tone = _arb.StatusTone;
            Color col = Color.FromArgb(52, 211, 153);
            if (tone == "amber") col = Color.FromArgb(251, 191, 36);
            else if (tone == "rose") col = Color.FromArgb(251, 113, 133);
            else if (tone == "cyan") col = Color.FromArgb(212, 212, 220);
            else if (tone == "neutral") col = Color.FromArgb(148, 163, 184);

            _trayMenu.UpdateStatus(_arb.LastBatteryPct, _arb.StatusText, col);
            if (_trayToggleAutoSleep != null)
            {
                bool autoOn = _arb.Config.AutoSleepEnabled;
                _trayToggleAutoSleep.Text = autoOn ? "Pause Auto-Sleep" : "Resume Auto-Sleep";
                GlassItemMeta meta = _trayToggleAutoSleep.Tag as GlassItemMeta;
                if (meta != null) meta.IconKind = autoOn ? "pause" : "play";
            }
        }

        private void LaunchUiWindow()
        {
            try
            {
                if (File.Exists(_uiExePath))
                    Process.Start(new ProcessStartInfo { FileName = _uiExePath, UseShellExecute = true });
            }
            catch { }
        }

        // ==================== WIN32 KERNEL EVENTS ====================

        private void OnPowerBroadcast(int wParam, IntPtr lParam)
        {
            if (wParam == PowerEngine.PBT_APMSUSPEND)
            {
                _arb.OnSuspendBroadcast();
            }
            else if (wParam == PowerEngine.PBT_APMRESUMESUSPEND || wParam == PowerEngine.PBT_APMRESUMEAUTOMATIC)
            {
                _arb.OnSystemResumed("KernelResume");
                RefreshTrayTooltip();
            }
            else if (wParam == PowerEngine.PBT_POWERSETTINGCHANGE && lParam != IntPtr.Zero)
            {
                try
                {
                    PowerEngine.POWERBROADCAST_SETTING_HEADER hdr =
                        (PowerEngine.POWERBROADCAST_SETTING_HEADER)Marshal.PtrToStructure(lParam, typeof(PowerEngine.POWERBROADCAST_SETTING_HEADER));

                    if (hdr.PowerSetting == PowerEngine.GUID_ACDC_POWER_SOURCE)
                    {
                        InvalidateCaches(true, false);
                        _arb.Evaluate(true);
                        RefreshTrayTooltip();
                    }
                    else if (hdr.PowerSetting == PowerEngine.GUID_BATTERY_PERCENTAGE_REMAINING)
                    {
                        _arb.Evaluate(true);
                        RefreshTrayTooltip();
                    }
                    else if (hdr.PowerSetting == PowerEngine.GUID_CONSOLE_DISPLAY_STATE)
                    {
                        _arb.OnDisplayStateChanged(hdr.Data);
                    }
                    else if (hdr.PowerSetting == PowerEngine.GUID_LIDSWITCH_STATE_CHANGE)
                    {
                        _arb.OnLidStateChanged(hdr.Data != 0);
                    }
                    else if (hdr.PowerSetting == PowerEngine.GUID_POWER_SAVING_STATUS)
                    {
                        _arb.OnEnergySaverChanged(hdr.Data != 0);
                    }
                }
                catch { }
            }
        }

        // ==================== LOCAL LOOPBACK HTTP API ====================

        private static string GenerateToken()
        {
            byte[] buf = new byte[16];
            using (RNGCryptoServiceProvider rng = new RNGCryptoServiceProvider()) rng.GetBytes(buf);
            StringBuilder sb = new StringBuilder(32);
            for (int i = 0; i < buf.Length; i++) sb.Append(buf[i].ToString("x2"));
            return sb.ToString();
        }

        private static int FindFreePort()
        {
            TcpListener l = new TcpListener(IPAddress.Loopback, 0);
            l.Start();
            int port = ((IPEndPoint)l.LocalEndpoint).Port;
            l.Stop();
            return port;
        }

        private void WriteEndpointFile()
        {
            DaemonEndpointInfo ep = new DaemonEndpointInfo
            {
                url = _apiUrl.TrimEnd('/'),
                token = _apiToken,
                pid = Process.GetCurrentProcess().Id
            };
            File.WriteAllText(AppConfig.EndpointPath, JsonHelper.Serialize(ep), Encoding.UTF8);
        }

        private void StartHttpServer()
        {
            _http = new HttpListener();
            _http.Prefixes.Add(_apiUrl);
            _http.Start();
            _httpThread = new Thread(HttpLoop) { IsBackground = true };
            _httpThread.Start();
        }

        private void HttpLoop()
        {
            while (!_stopping && _http != null && _http.IsListening)
            {
                try
                {
                    HttpListenerContext ctx = _http.GetContext();
                    ThreadPool.QueueUserWorkItem(delegate { HandleRequest(ctx); });
                }
                catch { break; }
            }
        }

        private void HandleRequest(HttpListenerContext ctx)
        {
            HttpListenerRequest req = ctx.Request;
            HttpListenerResponse res = ctx.Response;
            try
            {
                res.AddHeader("Access-Control-Allow-Origin", "*");
                res.AddHeader("Access-Control-Allow-Headers", "Content-Type, X-PG-Token");
                res.AddHeader("Access-Control-Allow-Methods", "GET, POST, OPTIONS");

                if (req.HttpMethod == "OPTIONS") { res.StatusCode = 204; res.Close(); return; }
                if (req.Headers["X-PG-Token"] != _apiToken)
                {
                    WriteJson(res, 401, JsonHelper.Serialize(new SimpleResp { ok = false, message = "Unauthorized" }));
                    return;
                }

                string path = (req.Url.AbsolutePath ?? "/").ToLowerInvariant();
                _lastApiHit = DateTime.Now;
                _trimmedSinceLastApi = false;
                string body = string.Empty;
                if (req.HasEntityBody)
                {
                    using (StreamReader sr = new StreamReader(req.InputStream, Encoding.UTF8)) body = sr.ReadToEnd();
                }

                bool logEnabled = _arb.Config.EnableLogging;

                if (path == "/api/state" && req.HttpMethod == "GET")
                {
                    WriteJson(res, 200, JsonHelper.Serialize(BuildStateSnapshot()));
                }
                else if (path == "/api/logs" && req.HttpMethod == "GET")
                {
                    string filter = req.QueryString["filter"] ?? "All";
                    WriteJson(res, 200, JsonHelper.Serialize(new LogsResp { lines = AppLogger.ReadRecentLines(80, filter) }));
                }
                else if (path == "/api/config" && req.HttpMethod == "POST")
                {
                    AppConfig incoming = JsonHelper.Deserialize<AppConfig>(body);
                    if (incoming != null)
                    {
                        _arb.UpdateConfig(incoming);
                        RefreshTrayTooltip();
                        WriteJson(res, 200, JsonHelper.Serialize(new SimpleResp { ok = true, message = "Saved" }));
                    }
                    else WriteJson(res, 400, JsonHelper.Serialize(new SimpleResp { ok = false, message = "Invalid config" }));
                }
                else if (path == "/api/power-mode" && req.HttpMethod == "POST")
                {
                    PowerModeReq pm = JsonHelper.Deserialize<PowerModeReq>(body);
                    bool ok = pm != null && PowerEngine.SetWindowsPowerMode(pm.mode);
                    InvalidateCaches(true, false);
                    AppLogger.Log("Power", "Windows Power Mode -> " + (pm != null ? pm.mode.ToString() : "?"), logEnabled);
                    WriteJson(res, 200, JsonHelper.Serialize(new SimpleResp { ok = ok, message = ok ? "Power mode updated" : "Failed" }));
                }
                else if (path == "/api/win-power" && req.HttpMethod == "POST")
                {
                    WinPowerReq wp = JsonHelper.Deserialize<WinPowerReq>(body);
                    bool ok = wp != null && PowerEngine.SetPowerValue(wp.sub, wp.setting, wp.isAc, wp.value);
                    InvalidateCaches(true, false);
                    if (wp != null) AppLogger.Log("Windows", string.Format("{0}.{1} ({2}) -> {3}", wp.sub, wp.setting, wp.isAc ? "AC" : "DC", wp.value), logEnabled);
                    WriteJson(res, 200, JsonHelper.Serialize(new SimpleResp { ok = ok, message = ok ? "Updated" : "Failed" }));
                }
                else if (path == "/api/hibernate-dc" && req.HttpMethod == "POST")
                {
                    MinutesReq mr = JsonHelper.Deserialize<MinutesReq>(body);
                    bool ok = mr != null && PowerEngine.SetBatteryHibernateMinutes(mr.minutes);
                    InvalidateCaches(true, false);
                    AppLogger.Log("Windows", "Battery Hibernate -> " + (mr != null && mr.minutes == 0 ? "Never" : (mr != null ? mr.minutes + "m" : "?")), logEnabled);
                    WriteJson(res, 200, JsonHelper.Serialize(new SimpleResp { ok = ok, message = ok ? "Updated" : "Failed" }));
                }
                else if (path == "/api/unattended-ac" && req.HttpMethod == "POST")
                {
                    SecondsReq sr = JsonHelper.Deserialize<SecondsReq>(body);
                    bool ok = sr != null && PowerEngine.SetAcUnattendedSleepSeconds(sr.seconds);
                    InvalidateCaches(true, false);
                    AppLogger.Log("Windows", "AC Unattended Sleep -> " + (sr != null ? sr.seconds + "s" : "?"), logEnabled);
                    WriteJson(res, 200, JsonHelper.Serialize(new SimpleResp { ok = ok, message = ok ? "Updated" : "Failed" }));
                }
                else if (path == "/api/wake-password" && req.HttpMethod == "POST")
                {
                    BoolReq br = JsonHelper.Deserialize<BoolReq>(body);
                    string err = null;
                    bool ok = br != null && PowerEngine.SetRequirePasswordOnWake(br.value, out err);
                    InvalidateCaches(true, false);
                    bool actual = PowerEngine.GetRequirePasswordOnWake();
                    if (ok) AppLogger.Log("Windows", "Require password on wakeup -> " + (actual ? "YES" : "NO"), logEnabled);
                    WriteJson(res, 200, JsonHelper.Serialize(new SimpleResp { ok = ok, actual = actual, message = ok ? ("Wake lock: " + (actual ? "ON" : "OFF")) : (err ?? "Cancelled") }));
                }
                else if (path == "/api/task" && req.HttpMethod == "POST")
                {
                    TaskReq tr = JsonHelper.Deserialize<TaskReq>(body);
                    bool ok = false;
                    if (tr != null && tr.name == "wake")
                    {
                        ok = PowerEngine.SetWakeOnACTask(tr.enabled, _daemonExePath);
                        AppConfig cfg = _arb.Config;
                        cfg.AutoWakeEnabled = tr.enabled;
                        _arb.UpdateConfig(cfg);
                    }
                    else if (tr != null && tr.name == "startup")
                    {
                        ok = PowerEngine.SetStartupTask(tr.enabled, _daemonExePath);
                    }
                    InvalidateCaches(false, true);
                    AppLogger.Log("Config", string.Format("Task '{0}' -> {1} (ok={2})", tr != null ? tr.name : "?", tr != null && tr.enabled, ok), logEnabled);
                    WriteJson(res, 200, JsonHelper.Serialize(new SimpleResp { ok = ok, message = ok ? "Updated" : "Task update failed" }));
                }
                else if (path == "/api/action" && req.HttpMethod == "POST")
                {
                    WriteJson(res, 200, JsonHelper.Serialize(HandleAction(JsonHelper.Deserialize<ActionReq>(body))));
                }
                else
                {
                    WriteJson(res, 404, JsonHelper.Serialize(new SimpleResp { ok = false, message = "Not found" }));
                }
            }
            catch (Exception ex)
            {
                try { WriteJson(res, 500, JsonHelper.Serialize(new SimpleResp { ok = false, message = ex.Message })); } catch { }
            }
        }

        private SimpleResp HandleAction(ActionReq ar)
        {
            if (ar == null || string.IsNullOrEmpty(ar.action)) return new SimpleResp { ok = false, message = "Missing action" };
            string a = ar.action.ToLowerInvariant();
            bool logEnabled = _arb.Config.EnableLogging;

            if (a == "sleep") { _arb.TriggerManualSleep("UI"); return new SimpleResp { ok = true, message = "Entering Modern Standby" }; }
            if (a == "test-sleep") { return new SimpleResp { ok = true, message = _arb.ToggleTestSleep() }; }
            if (a == "cancel-sleep") { _arb.CancelSleep(); return new SimpleResp { ok = true, message = "Sleep cancelled" }; }
            if (a == "lock") { PowerEngine.LockWorkStation(); return new SimpleResp { ok = true, message = "Locked" }; }
            if (a == "screen-off") { _arb.TurnDisplayOffManual(); return new SimpleResp { ok = true, message = "Display off" }; }
            if (a == "snooze") { _arb.SetSnooze(ar.minutes); return new SimpleResp { ok = true, message = ar.minutes > 0 ? ("Snoozed " + ar.minutes + "m") : "Snooze cleared" }; }
            if (a == "optimize-all")
            {
                bool ok = PowerEngine.OptimizeAllForWakeOnAC(_daemonExePath);
                InvalidateCaches(true, true);
                AppLogger.Log("Health", "OptimizeAll executed (ok=" + ok + ").", logEnabled);
                return new SimpleResp { ok = ok, message = ok ? "All settings optimized" : "Partial optimization" };
            }
            if (a == "test-hook")
            {
                string cmd = _arb.Config.PostWakeCommand;
                if (string.IsNullOrWhiteSpace(cmd)) return new SimpleResp { ok = false, message = "No command configured" };
                try
                {
                    Process.Start(new ProcessStartInfo { FileName = "cmd.exe", Arguments = "/c " + cmd, UseShellExecute = false, CreateNoWindow = true });
                    AppLogger.Log("Config", "Tested PostWakeCommand: " + cmd, logEnabled);
                    return new SimpleResp { ok = true, message = "Hook executed" };
                }
                catch (Exception ex) { return new SimpleResp { ok = false, message = ex.Message }; }
            }
            if (a == "battery-report")
            {
                string path = PowerEngine.GenerateBatteryReport();
                if (!string.IsNullOrEmpty(path))
                {
                    try { Process.Start(new ProcessStartInfo { FileName = path, UseShellExecute = true }); } catch { }
                    return new SimpleResp { ok = true, message = "Opened Battery Report" };
                }
                return new SimpleResp { ok = false, message = "Report generation failed" };
            }
            if (a == "open-folder")
            {
                try { Process.Start("explorer.exe", AppConfig.DataDir); } catch { }
                return new SimpleResp { ok = true, message = "Opened folder" };
            }
            if (a == "clear-log") { AppLogger.Clear(); return new SimpleResp { ok = true, message = "Log cleared" }; }
            if (a == "exit-daemon")
            {
                ThreadPool.QueueUserWorkItem(delegate { Thread.Sleep(150); ShutdownDaemon(); });
                return new SimpleResp { ok = true, message = "Exiting" };
            }
            return new SimpleResp { ok = false, message = "Unknown action" };
        }

        private void InvalidateCaches(bool winSettings, bool tasks)
        {
            lock (_stateLock)
            {
                if (winSettings) _lastWinSettingsRefresh = DateTime.MinValue;
                if (tasks) _lastTaskRefresh = DateTime.MinValue;
            }
        }

        private DaemonStateDto BuildStateSnapshot()
        {
            AppConfig cfg = _arb.Config;
            BatteryTelemetry tel = PowerEngine.GetBatteryTelemetry(cfg.BatteryThresholdPercent);
            DateTime now = DateTime.Now;

            if ((now - _lastHwRefresh).TotalSeconds >= 15)
            {
                BatteryHardwareInfo hw = PowerEngine.GetBatteryHardwareInfo();
                if (hw.Available) _hwInfo = hw;
                _lastHwRefresh = now;
            }
            WindowsPowerSettings ws = GetCachedWinSettings();
            if ((now - _lastTaskRefresh).TotalSeconds >= 30)
            {
                _cachedWakeTaskEnabled = PowerEngine.IsScheduledTaskEnabled(PowerEngine.WakeTaskName);
                _cachedStartupTaskEnabled = PowerEngine.IsScheduledTaskEnabled(PowerEngine.MonitorTaskName);
                _lastTaskRefresh = now;
            }

            SystemHealthReport health = new SystemHealthReport
            {
                IsModernStandby = PowerEngine.IsModernStandby(),
                WakeTaskEnabled = _cachedWakeTaskEnabled,
                StartupTaskEnabled = _cachedStartupTaskEnabled,
                BatteryHibernateMinutes = ws.HibernateTimeoutDcMin,
                AcUnattendedSleepSeconds = ws.AcUnattendedSleepSec,
                RequirePasswordOnWake = ws.RequirePasswordOnWake
            };

            return new DaemonStateDto
            {
                telemetry = tel,
                hardware = _hwInfo,
                config = cfg,
                windowsSettings = ws,
                health = health,
                statusText = _arb.StatusText,
                statusTone = _arb.StatusTone,
                activePowerRequestMode = PowerEngine.ActivePowerRequestMode,
                keyboardBacklightSupported = HardwareControl.IsKeyboardBacklightSupported(),
                graceCountdown = _arb.GraceCountdown,
                testSleepCountdown = _arb.TestSleepCountdown,
                snoozeRemainingMin = _arb.SnoozeRemainingMin,
                cooldownRemainingSec = _arb.CooldownRemainingSec,
                lidOpen = _arb.LidOpen,
                energySaverOn = _arb.EnergySaverOn,
                daemonRamMb = Math.Round(Process.GetCurrentProcess().WorkingSet64 / (1024.0 * 1024.0), 1),
                batteryHistory = _arb.SnapshotBatteryHistory(tel),
                sessions = SleepSessionStore.Load().Sessions
            };
        }

        private static void WriteJson(HttpListenerResponse res, int status, string json)
        {
            byte[] bytes = Encoding.UTF8.GetBytes(json);
            res.StatusCode = status;
            res.ContentType = "application/json; charset=utf-8";
            res.ContentLength64 = bytes.Length;
            res.OutputStream.Write(bytes, 0, bytes.Length);
            res.Close();
        }

        public void ShutdownDaemon()
        {
            if (_msgForm != null && _msgForm.InvokeRequired) { _msgForm.BeginInvoke(new Action(ShutdownDaemon)); return; }
            _stopping = true;
            try { if (_http != null) { _http.Stop(); _http.Close(); } } catch { }
            try { if (File.Exists(AppConfig.EndpointPath)) File.Delete(AppConfig.EndpointPath); } catch { }
            try { _countdownTimer.Stop(); } catch { }
            try { _dimTimer.Stop(); } catch { }
            try { _trimTimer.Stop(); } catch { }
            if (_powerReg != null) { _powerReg.Dispose(); _powerReg = null; }
            _arb.Shutdown();
            PowerEngine.DisposePowerRequest();
            if (_trayIcon != null) { _trayIcon.Visible = false; _trayIcon.Dispose(); _trayIcon = null; }
            if (_msgForm != null) { _msgForm.Dispose(); _msgForm = null; }
            AppLogger.Log("Daemon", "PowerGuard Daemon stopped.", _arb.Config.EnableLogging);
            ExitThread();
        }

        private sealed class HiddenBroadcastForm : Form
        {
            private readonly Action<int, IntPtr> _onBroadcast;
            public HiddenBroadcastForm(Action<int, IntPtr> onBroadcast)
            {
                _onBroadcast = onBroadcast;
                ShowInTaskbar = false;
                FormBorderStyle = FormBorderStyle.None;
                Size = new Size(0, 0);
                Opacity = 0;
            }
            protected override void WndProc(ref Message m)
            {
                if (m.Msg == PowerEngine.WM_POWERBROADCAST && _onBroadcast != null)
                {
                    _onBroadcast(m.WParam.ToInt32(), m.LParam);
                }
                base.WndProc(ref m);
            }
        }
    }
}
