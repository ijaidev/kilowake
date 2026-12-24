using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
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
    /// Ultra-lightweight headless tray daemon (~8-12 MB RAM, 0% idle CPU).
    /// Receives kernel WM_POWERBROADCAST push events & serves local loopback JSON API to the WebView2 UI.
    /// </summary>
    public sealed class DaemonContext : ApplicationContext
    {
        private readonly object _stateLock = new object();
        private readonly string _daemonExePath;
        private readonly string _uiExePath;
        private readonly string _apiToken;
        private readonly string _apiUrl;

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

        private AppConfig _config;
        private BatteryHardwareInfo _hwInfo;
        private DateTime _lastHwRefresh = DateTime.MinValue;
        private WindowsPowerSettings _cachedWinSettings;
        private DateTime _lastWinSettingsRefresh = DateTime.MinValue;
        private bool _cachedWakeTaskEnabled;
        private bool _cachedStartupTaskEnabled;
        private DateTime _lastTaskRefresh = DateTime.MinValue;
        private DateTime _lastApiHit = DateTime.MinValue;
        private bool _trimmedSinceLastApi;
        private bool _keepAwakeActive;
        private string _keepAwakeAppliedMode = string.Empty;
        private bool _batteryDimEligible;
        private bool _batteryDimActive;
        private int _savedBrightness = -1;
        private uint _dimStartInputTick;
        private bool _inModernStandbySleep;
        private uint _sleepStartInputTick;
        private int _graceCountdown = -1;
        private int _testSleepCountdown = -1;
        private DateTime _cooldownUntil = DateTime.MinValue;
        private DateTime _snoozeUntil = DateTime.MinValue;
        private bool _lidOpen = true;
        private bool _energySaverOn;
        private int _displayState = 1;
        private string _statusText = "Monitoring";
        private string _statusTone = "cyan";
        private int _lastBatteryPct = 100;
        private readonly List<double> _batteryHistory = new List<double>();
        private DateTime _lastHistorySample = DateTime.MinValue;
        private volatile bool _stopping;

        public DaemonContext()
        {
            _daemonExePath = Process.GetCurrentProcess().MainModule.FileName;
            _uiExePath = Path.Combine(AppConfig.BaseDir, "PowerGuard.exe");
            _config = AppConfig.Load();
            _hwInfo = PowerEngine.GetBatteryHardwareInfo();
            _lastHwRefresh = DateTime.Now;
            _cachedWinSettings = PowerEngine.GetAllWindowsPowerSettings();
            _lastWinSettingsRefresh = DateTime.Now;
            _cachedWakeTaskEnabled = PowerEngine.IsScheduledTaskEnabled(PowerEngine.WakeTaskName);
            _cachedStartupTaskEnabled = PowerEngine.IsScheduledTaskEnabled(PowerEngine.MonitorTaskName);
            _lastTaskRefresh = DateTime.Now;

            _apiToken = GenerateToken();
            int port = FindFreePort();
            _apiUrl = string.Format("http://127.0.0.1:{0}/", port);

            // Hidden Win32 message receiver for kernel WM_POWERBROADCAST
            _msgForm = new HiddenBroadcastForm(OnPowerBroadcast);
            IntPtr h = _msgForm.Handle;
            _powerReg = new PowerNotificationRegistration(h);

            // Timer ONLY runs during active countdowns (0 CPU wakeups otherwise!)
            _countdownTimer = new System.Windows.Forms.Timer { Interval = 1000 };
            _countdownTimer.Tick += delegate { OnCountdownTick(); };

            // Lightweight DC idle-dim timer (ONLY runs when Keep Awake on Battery is active in Background mode!)
            _dimTimer = new System.Windows.Forms.Timer { Interval = 1000 };
            _dimTimer.Tick += delegate { OnBatteryDimTick(); };

            SetupTray();
            StartHttpServer();
            WriteEndpointFile();

            EvaluatePowerState(true);

            AppLogger.Log("Daemon", string.Format("PowerGuard Daemon started (PID={0}, API={1}, ModernStandby={2}).",
                Process.GetCurrentProcess().Id, _apiUrl, PowerEngine.IsModernStandby()), _config.EnableLogging);

            // Trim once 3s after startup, and auto-trim again 12s after UI closes so tray RAM stays ~3-10 MB!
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

            _trayToggleAutoSleep = _trayMenu.AddGlassItem(
                _config.AutoSleepEnabled ? "Pause Auto-Sleep" : "Resume Auto-Sleep",
                _config.AutoSleepEnabled ? "pause" : "play",
                delegate
                {
                    lock (_stateLock)
                    {
                        _config.AutoSleepEnabled = !_config.AutoSleepEnabled;
                        _graceCountdown = -1;
                        _snoozeUntil = DateTime.MinValue;
                        _config.Save();
                    }
                    EvaluatePowerState(false);
                });

            ToolStripMenuItem snz = _trayMenu.AddGlassSubmenu("Snooze Auto-Sleep", "clock");
            snz.DropDownItems.Add(GlassTrayMenu.CreateSubItem("30 minutes", "clock", delegate { SetSnooze(30); }));
            snz.DropDownItems.Add(GlassTrayMenu.CreateSubItem("1 hour", "clock", delegate { SetSnooze(60); }));
            snz.DropDownItems.Add(GlassTrayMenu.CreateSubItem("2 hours", "clock", delegate { SetSnooze(120); }));
            snz.DropDownItems.Add(new ToolStripSeparator());
            snz.DropDownItems.Add(GlassTrayMenu.CreateSubItem("Resume Now", "play", delegate { SetSnooze(0); }));

            _trayMenu.AddGlassItem("Sleep Now", "moon", delegate
            {
                BatteryTelemetry s = PowerEngine.GetBatteryTelemetry(_config.BatteryThresholdPercent);
                AppLogger.Log("Power", "Manual Modern Standby triggered from tray.", _config.EnableLogging);
                ExitBatteryDim("ManualSleep");
                _keepAwakeActive = false;
                _inModernStandbySleep = false;
                PowerEngine.TriggerSleep(_msgForm.Handle, s.Percent, false);
                SyncCountdownTimer();
            });

            _trayMenu.AddGlassItem("Display Off", "screen", delegate { PowerEngine.TurnScreenOff(_msgForm.Handle); });

            _trayMenu.AddGlassSeparator();
            _trayMenu.AddGlassItem("Exit PowerGuard", "exit", delegate { ShutdownDaemon(); }, false, true);

            _trayIcon.ContextMenuStrip = _trayMenu;
        }

        private void RefreshTrayMenuHeader()
        {
            if (_trayMenu == null) return;
            Color col = Color.FromArgb(52, 211, 153);
            if (_statusTone == "amber") col = Color.FromArgb(251, 191, 36);
            else if (_statusTone == "rose") col = Color.FromArgb(251, 113, 133);
            else if (_statusTone == "cyan") col = Color.FromArgb(212, 212, 220);
            else if (_statusTone == "neutral") col = Color.FromArgb(148, 163, 184);

            _trayMenu.UpdateStatus(_lastBatteryPct, _statusText, col);
            if (_trayToggleAutoSleep != null)
            {
                _trayToggleAutoSleep.Text = _config.AutoSleepEnabled ? "Pause Auto-Sleep" : "Resume Auto-Sleep";
                GlassItemMeta meta = _trayToggleAutoSleep.Tag as GlassItemMeta;
                if (meta != null) meta.IconKind = _config.AutoSleepEnabled ? "pause" : "play";
            }
        }

        private void LaunchUiWindow()
        {
            try
            {
                if (File.Exists(_uiExePath))
                {
                    Process.Start(new ProcessStartInfo { FileName = _uiExePath, UseShellExecute = true });
                }
            }
            catch { }
        }

        private void OnPowerBroadcast(int wParam, IntPtr lParam)
        {
            if (wParam == PowerEngine.PBT_APMSUSPEND)
            {
                // If user manually put the system to sleep, restore brightness if dimmed,
                // clear any stale auto-sleep marker, and release KeepAwake.
                ExitBatteryDim("ManualSleep");
                if (!_inModernStandbySleep)
                {
                    SleepSessionStore.ClearSleepMarker();
                    if (_keepAwakeActive)
                    {
                        PowerEngine.SetKeepAwake(false, "Display");
                        _keepAwakeActive = false;
                        _keepAwakeAppliedMode = string.Empty;
                    }
                }
            }
            else if (wParam == PowerEngine.PBT_APMRESUMESUSPEND || wParam == PowerEngine.PBT_APMRESUMEAUTOMATIC)
            {
                OnSystemResumed("KernelResume");
            }
            else if (wParam == PowerEngine.PBT_POWERSETTINGCHANGE && lParam != IntPtr.Zero)
            {
                try
                {
                    PowerEngine.POWERBROADCAST_SETTING_HEADER hdr =
                        (PowerEngine.POWERBROADCAST_SETTING_HEADER)Marshal.PtrToStructure(lParam, typeof(PowerEngine.POWERBROADCAST_SETTING_HEADER));

                    if (hdr.PowerSetting == PowerEngine.GUID_ACDC_POWER_SOURCE || hdr.PowerSetting == PowerEngine.GUID_BATTERY_PERCENTAGE_REMAINING)
                    {
                        if (hdr.PowerSetting == PowerEngine.GUID_ACDC_POWER_SOURCE) InvalidateCaches(true, false);
                        EvaluatePowerState(true);
                    }
                    else if (hdr.PowerSetting == PowerEngine.GUID_CONSOLE_DISPLAY_STATE)
                    {
                        int prev = _displayState;
                        _displayState = hdr.Data;
                        if (prev == 0 && _displayState == 1)
                        {
                            if (_inModernStandbySleep) OnSystemResumed("DisplayWake");
                            else EvaluatePowerState(true);
                        }
                    }
                    else if (hdr.PowerSetting == PowerEngine.GUID_LIDSWITCH_STATE_CHANGE) _lidOpen = (hdr.Data != 0);
                    else if (hdr.PowerSetting == PowerEngine.GUID_POWER_SAVING_STATUS) _energySaverOn = (hdr.Data != 0);
                }
                catch { }
            }
        }

        private void OnSystemResumed(string source)
        {
            BatteryTelemetry after = PowerEngine.GetBatteryTelemetry(_config.BatteryThresholdPercent);
            bool wasAutoSlept = _inModernStandbySleep;
            _inModernStandbySleep = false;
            _cooldownUntil = DateTime.Now.AddSeconds(Math.Max(15, _config.PostWakeCooldownSeconds));

            DateTime st; int sp;
            if (wasAutoSlept && !after.IsOnAC && SleepSessionStore.TryReadSleepMarker(out st, out sp))
            {
                SleepSessionStore.RecordCompletedSession(st, sp >= 0 ? sp : after.Percent, DateTime.Now, after.Percent, false);
                SleepSessionStore.ClearSleepMarker();
            }

            AppLogger.Log("Monitor", string.Format("Resumed ({0}) — IsOnAC={1}, Battery={2}%.", source, after.IsOnAC, after.Percent), _config.EnableLogging);
            EvaluatePowerState(true);
            SyncCountdownTimer();
        }

        private void SyncCountdownTimer()
        {
            if (_msgForm.InvokeRequired) { _msgForm.BeginInvoke(new Action(SyncCountdownTimer)); return; }
            bool need = (_graceCountdown >= 0) || (_testSleepCountdown > 0) || (DateTime.Now < _cooldownUntil) || (DateTime.Now < _snoozeUntil) || _inModernStandbySleep;
            if (need && !_countdownTimer.Enabled) _countdownTimer.Start();
            else if (!need && _countdownTimer.Enabled) _countdownTimer.Stop();

            bool needDim = _batteryDimEligible || _batteryDimActive;
            if (needDim)
            {
                int desiredInterval = _batteryDimActive ? 250 : 1000;
                if (_dimTimer.Interval != desiredInterval) _dimTimer.Interval = desiredInterval;
                if (!_dimTimer.Enabled) _dimTimer.Start();
            }
            else if (_dimTimer.Enabled)
            {
                _dimTimer.Stop();
            }
        }

        private void EnterBatteryDim(string reason)
        {
            if (_batteryDimActive) return;
            int current = PowerEngine.GetScreenBrightness();
            _savedBrightness = (current >= 0) ? current : 50;
            if (PowerEngine.SetScreenBrightness(0))
            {
                _batteryDimActive = true;
                _dimStartInputTick = PowerEngine.GetLastInputTick();
                AppLogger.Log("Power", string.Format("Battery Background mode — dimmed screen to 0% ({0}, saved {1}%).", reason, _savedBrightness), _config.EnableLogging);
                SyncCountdownTimer();
            }
        }

        private void ExitBatteryDim(string reason)
        {
            if (!_batteryDimActive) return;
            int target = (_savedBrightness >= 0) ? _savedBrightness : 50;
            PowerEngine.SetScreenBrightness(target);
            _batteryDimActive = false;
            _savedBrightness = -1;
            AppLogger.Log("Power", string.Format("Restored screen brightness to {0}% ({1}).", target, reason), _config.EnableLogging);
            SyncCountdownTimer();
        }

        private void OnBatteryDimTick()
        {
            lock (_stateLock)
            {
                if (!_batteryDimEligible)
                {
                    ExitBatteryDim("ModeInactive");
                    return;
                }

                if (_batteryDimActive)
                {
                    if (PowerEngine.GetLastInputTick() != _dimStartInputTick)
                    {
                        ExitBatteryDim("UserInput");
                        _statusText = "Awake · Sleep <= " + _config.BatteryThresholdPercent + "%";
                    }
                    return;
                }

                if ((DateTime.Now - _lastWinSettingsRefresh).TotalSeconds >= 10 || _cachedWinSettings == null)
                {
                    _cachedWinSettings = PowerEngine.GetAllWindowsPowerSettings();
                    _lastWinSettingsRefresh = DateTime.Now;
                }
                int timeoutSec = (_cachedWinSettings != null) ? _cachedWinSettings.DisplayTimeoutDcSec : 180;
                if (timeoutSec <= 0) return; // Windows On Battery Display Off = Never -> do not auto-dim

                uint idleMs = unchecked((uint)Environment.TickCount - PowerEngine.GetLastInputTick());
                if (idleMs >= (uint)(timeoutSec * 1000))
                {
                    EnterBatteryDim(string.Format("Idle {0}s matching DC Display Off", timeoutSec));
                    _statusText = "Dimmed · Sleep <= " + _config.BatteryThresholdPercent + "%";
                }
            }
        }

        private void OnCountdownTick()
        {
            if (_testSleepCountdown > 0)
            {
                _testSleepCountdown--;
                if (_testSleepCountdown > 0) return;
                _testSleepCountdown = -1;
                BatteryTelemetry s = PowerEngine.GetBatteryTelemetry(_config.BatteryThresholdPercent);
                AppLogger.Log("Health", "Running user-initiated Modern Standby test...", _config.EnableLogging);
                ExitBatteryDim("TestSleep");
                _keepAwakeActive = false;
                _inModernStandbySleep = PowerEngine.TriggerSleep(_msgForm.Handle, s.Percent, true);
                _sleepStartInputTick = PowerEngine.GetLastInputTick();
                SyncCountdownTimer();
                return;
            }
            EvaluatePowerState(false);
            SyncCountdownTimer();
        }

        private void SetSnooze(int mins)
        {
            lock (_stateLock)
            {
                if (mins <= 0) { _snoozeUntil = DateTime.MinValue; AppLogger.Log("Monitor", "Snooze cleared.", _config.EnableLogging); }
                else { _snoozeUntil = DateTime.Now.AddMinutes(mins); _graceCountdown = -1; AppLogger.Log("Monitor", "Auto-Sleep snoozed for " + mins + "m.", _config.EnableLogging); }
            }
            EvaluatePowerState(false);
            SyncCountdownTimer();
        }

        private void EvaluatePowerState(bool fromKernelEvent)
        {
            if (_msgForm.InvokeRequired) { _msgForm.BeginInvoke(new Action(delegate { EvaluatePowerState(fromKernelEvent); })); return; }

            BatteryTelemetry snap = PowerEngine.GetBatteryTelemetry(_config.BatteryThresholdPercent);
            lock (_stateLock)
            {
                if (snap.HasBattery && ((DateTime.Now - _lastHistorySample).TotalSeconds >= 15 || _batteryHistory.Count == 0))
                {
                    _lastHistorySample = DateTime.Now;
                    _batteryHistory.Add(snap.ExactPercent);
                    while (_batteryHistory.Count > 60) _batteryHistory.RemoveAt(0);
                }

                // 1. Named Kernel PowerRequest (AC + optional Battery sub-setting)
                // Safety guarantees:
                //  - Never acquires Display/System request while screen is off from manual sleep.
                //  - On Battery, ALWAYS releases at/below Auto-Sleep threshold AND above Windows Critical Battery safety floor.
                int pct = snap.HasBattery ? snap.Percent : 100;
                bool isSnoozed = (DateTime.Now < _snoozeUntil);
                int critFloor = Math.Max(15, (_cachedWinSettings != null ? _cachedWinSettings.CriticalBatteryPercentDc : 15) + 3);

                bool sleepingManually = (_displayState == 0) && !_inModernStandbySleep && !_keepAwakeActive;
                bool suppressAcWake = snap.IsOnAC && sleepingManually && _config.OnlyWakeIfSleptByScript;
                bool suppressDcWake = snap.IsUnplugged && sleepingManually;

                bool keepOnAc = _config.KeepAwakeOnAC && snap.IsOnAC && !suppressAcWake;
                bool batterySafe = snap.HasBattery && (
                    (_config.AutoSleepEnabled && !isSnoozed)
                        ? (pct > _config.BatteryThresholdPercent && pct > critFloor)
                        : (pct > critFloor)
                );
                bool keepOnBattery = _config.KeepAwakeOnAC
                    && _config.KeepAwakeOnBattery
                    && snap.IsUnplugged
                    && !_inModernStandbySleep
                    && _graceCountdown < 0
                    && !suppressDcWake
                    && batterySafe;

                bool shouldKeep = keepOnAc || keepOnBattery;
                bool wantBatteryDim = keepOnBattery && (_config.KeepAwakeMode == "Execution");
                _batteryDimEligible = wantBatteryDim;

                // On Modern Standby DC, Windows forces sleep if hardware display is off.
                // So Battery + Background mode holds Display PowerRequest ("Display (Dim)") and dims brightness to 0%
                // after Windows' On Battery Display Off timeout instead of turning the panel off!
                string effectiveMode = wantBatteryDim ? "Display (Dim)" : _config.KeepAwakeMode;
                bool wasScreenOffBackgroundOnAc = (_displayState == 0) && _keepAwakeActive && (_keepAwakeAppliedMode == "Execution");

                if (!wantBatteryDim && _batteryDimActive)
                {
                    ExitBatteryDim(snap.IsOnAC ? "ACRestored" : "BatteryRuleChanged");
                }

                if (shouldKeep != _keepAwakeActive || (shouldKeep && _keepAwakeAppliedMode != effectiveMode))
                {
                    PowerEngine.SetKeepAwake(shouldKeep, effectiveMode);
                    _keepAwakeActive = shouldKeep;
                    _keepAwakeAppliedMode = shouldKeep ? effectiveMode : string.Empty;
                    string logMsg = !shouldKeep
                        ? "Kernel PowerRequest released."
                        : (snap.IsOnAC
                            ? ("AC connected — holding kernel PowerRequest (" + effectiveMode + ").")
                            : string.Format("On battery ({0}%) — holding kernel PowerRequest ({1}) until <= {2}%.", pct, effectiveMode, _config.BatteryThresholdPercent));
                    AppLogger.Log("Power", logMsg, _config.EnableLogging);

                    // If AC just dropped while screen was off in AC Background mode, immediately wake the display
                    // straight into 0% dimmed state so Windows doesn't drop into Disconnected Modern Standby sleep!
                    if (wantBatteryDim && wasScreenOffBackgroundOnAc)
                    {
                        EnterBatteryDim("ACUnpluggedWhileScreenOff");
                        PowerEngine.WakeDisplayOnly();
                        _dimStartInputTick = PowerEngine.GetLastInputTick();
                    }
                }
                SyncCountdownTimer();

                // 2. Tray tooltip & themed menu status update (icon stays consistent brand shield)
                _lastBatteryPct = pct;

                if (_trayIcon != null)
                {
                    string tip = string.Format("PowerGuard: {0}% ({1})", pct, snap.StatusLabel);
                    _trayIcon.Text = (tip.Length > 63) ? tip.Substring(0, 63) : tip;
                }

                // 3. State Machine
                if (!_config.AutoSleepEnabled)
                {
                    _graceCountdown = -1;
                    _statusText = shouldKeep ? "Keeping Awake · Paused" : "Auto-Sleep Paused";
                    _statusTone = "neutral";
                    return;
                }
                if (isSnoozed)
                {
                    _graceCountdown = -1;
                    int rem = Math.Max(1, (int)Math.Ceiling((_snoozeUntil - DateTime.Now).TotalMinutes));
                    _statusText = "Snoozed (" + rem + "m)";
                    _statusTone = "cyan";
                    return;
                }
                if (snap.IsOnAC)
                {
                    _inModernStandbySleep = false;
                    if (_graceCountdown >= 0) { _graceCountdown = -1; AppLogger.Log("Monitor", "AC reconnected during grace — sleep cancelled.", _config.EnableLogging); }
                    _statusText = shouldKeep ? (_config.KeepAwakeMode == "Execution" ? "Background Active" : "Keeping Awake") : "Monitoring";
                    _statusTone = shouldKeep ? "green" : "cyan";
                    SyncCountdownTimer();
                    return;
                }
                if (_inModernStandbySleep)
                {
                    if (PowerEngine.GetLastInputTick() != _sleepStartInputTick) OnSystemResumed("UserInput");
                    else { _statusText = "Modern Standby"; _statusTone = "cyan"; return; }
                }
                if (DateTime.Now < _cooldownUntil)
                {
                    int rem = (int)Math.Ceiling((_cooldownUntil - DateTime.Now).TotalSeconds);
                    _statusText = "Cooldown " + rem + "s";
                    _statusTone = "amber";
                    return;
                }

                if (snap.HasBattery && snap.IsUnplugged && pct <= _config.BatteryThresholdPercent)
                {
                    if (_graceCountdown < 0)
                    {
                        _graceCountdown = Math.Max(0, _config.GracePeriodSeconds);
                        AppLogger.Log("Monitor", string.Format("Unplugged at {0}% (<= {1}%). Starting {2}s grace countdown...", pct, _config.BatteryThresholdPercent, _graceCountdown), _config.EnableLogging);
                        if (_config.NotifyBeforeSleep && _trayIcon != null && _graceCountdown >= 3)
                        {
                            _trayIcon.ShowBalloonTip(4000, "PowerGuard — Low Battery", string.Format("Battery at {0}%. Sleeping in {1}s — click to cancel.", pct, _graceCountdown), ToolTipIcon.Warning);
                        }
                        SyncCountdownTimer();
                    }
                    if (_graceCountdown > 0)
                    {
                        _statusText = "Sleeping in " + _graceCountdown + "s";
                        _statusTone = "rose";
                        if (!fromKernelEvent) _graceCountdown--;
                        SyncCountdownTimer();
                        return;
                    }

                    _graceCountdown = -1;
                    ExitBatteryDim("AutoSleep");
                    AppLogger.Log("Monitor", string.Format("Entering {0} (Unplugged, Battery={1}%).", PowerEngine.IsModernStandby() ? "Modern Standby (S0)" : "Sleep (S3)", pct), _config.EnableLogging);
                    _keepAwakeActive = false;
                    bool isModern = PowerEngine.TriggerSleep(_msgForm.Handle, pct, true);
                    if (isModern)
                    {
                        _inModernStandbySleep = true;
                        _sleepStartInputTick = PowerEngine.GetLastInputTick();
                        _cooldownUntil = DateTime.Now.AddSeconds(Math.Max(15, _config.PostWakeCooldownSeconds));
                        SyncCountdownTimer();
                    }
                    else OnSystemResumed("S3Resume");
                }
                else
                {
                    _graceCountdown = -1;
                    _statusText = _batteryDimActive
                        ? ("Dimmed · Sleep <= " + _config.BatteryThresholdPercent + "%")
                        : (shouldKeep
                            ? ("Awake · Sleep <= " + _config.BatteryThresholdPercent + "%")
                            : ("Sleep <= " + _config.BatteryThresholdPercent + "%"));
                    _statusTone = "amber";
                    SyncCountdownTimer();
                }
            }
        }

        // ==================== LOCAL LOOPBACK HTTP API ====================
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

                string token = req.Headers["X-PG-Token"];
                if (token != _apiToken)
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

                if (path == "/api/state" && req.HttpMethod == "GET")
                {
                    DaemonStateDto dto = BuildStateSnapshot();
                    WriteJson(res, 200, JsonHelper.Serialize(dto));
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
                        lock (_stateLock)
                        {
                            if (incoming.AutoSleepEnabled != _config.AutoSleepEnabled)
                            {
                                _graceCountdown = -1;
                                _snoozeUntil = DateTime.MinValue;
                            }
                            _config = incoming;
                            _config.Save();
                        }
                        EvaluatePowerState(false);
                        SyncCountdownTimer();
                        WriteJson(res, 200, JsonHelper.Serialize(new SimpleResp { ok = true, message = "Saved" }));
                    }
                    else WriteJson(res, 400, JsonHelper.Serialize(new SimpleResp { ok = false, message = "Invalid config" }));
                }
                else if (path == "/api/power-mode" && req.HttpMethod == "POST")
                {
                    PowerModeReq pm = JsonHelper.Deserialize<PowerModeReq>(body);
                    bool ok = pm != null && PowerEngine.SetWindowsPowerMode(pm.mode);
                    InvalidateCaches(true, false);
                    AppLogger.Log("Power", "Windows Power Mode -> " + (pm != null ? pm.mode.ToString() : "?"), _config.EnableLogging);
                    WriteJson(res, 200, JsonHelper.Serialize(new SimpleResp { ok = ok, message = ok ? "Power mode updated" : "Failed" }));
                }
                else if (path == "/api/win-power" && req.HttpMethod == "POST")
                {
                    WinPowerReq wp = JsonHelper.Deserialize<WinPowerReq>(body);
                    bool ok = wp != null && PowerEngine.SetPowerValue(wp.sub, wp.setting, wp.isAc, wp.value);
                    InvalidateCaches(true, false);
                    if (wp != null) AppLogger.Log("Windows", string.Format("{0}.{1} ({2}) -> {3}", wp.sub, wp.setting, wp.isAc ? "AC" : "DC", wp.value), _config.EnableLogging);
                    WriteJson(res, 200, JsonHelper.Serialize(new SimpleResp { ok = ok, message = ok ? "Updated" : "Failed" }));
                }
                else if (path == "/api/hibernate-dc" && req.HttpMethod == "POST")
                {
                    MinutesReq mr = JsonHelper.Deserialize<MinutesReq>(body);
                    bool ok = mr != null && PowerEngine.SetBatteryHibernateMinutes(mr.minutes);
                    InvalidateCaches(true, false);
                    AppLogger.Log("Windows", "Battery Hibernate -> " + (mr != null && mr.minutes == 0 ? "Never" : (mr != null ? mr.minutes + "m" : "?")), _config.EnableLogging);
                    WriteJson(res, 200, JsonHelper.Serialize(new SimpleResp { ok = ok, message = ok ? "Updated" : "Failed" }));
                }
                else if (path == "/api/unattended-ac" && req.HttpMethod == "POST")
                {
                    SecondsReq sr = JsonHelper.Deserialize<SecondsReq>(body);
                    bool ok = sr != null && PowerEngine.SetAcUnattendedSleepSeconds(sr.seconds);
                    InvalidateCaches(true, false);
                    AppLogger.Log("Windows", "AC Unattended Sleep -> " + (sr != null ? sr.seconds + "s" : "?"), _config.EnableLogging);
                    WriteJson(res, 200, JsonHelper.Serialize(new SimpleResp { ok = ok, message = ok ? "Updated" : "Failed" }));
                }
                else if (path == "/api/wake-password" && req.HttpMethod == "POST")
                {
                    BoolReq br = JsonHelper.Deserialize<BoolReq>(body);
                    string err = null;
                    bool ok = br != null && PowerEngine.SetRequirePasswordOnWake(br.value, out err);
                    InvalidateCaches(true, false);
                    bool actual = PowerEngine.GetRequirePasswordOnWake();
                    if (ok) AppLogger.Log("Windows", "Require password on wakeup -> " + (actual ? "YES" : "NO"), _config.EnableLogging);
                    WriteJson(res, 200, JsonHelper.Serialize(new SimpleResp { ok = ok, actual = actual, message = ok ? ("Wake lock: " + (actual ? "ON" : "OFF")) : (err ?? "Cancelled") }));
                }
                else if (path == "/api/task" && req.HttpMethod == "POST")
                {
                    TaskReq tr = JsonHelper.Deserialize<TaskReq>(body);
                    bool ok = false;
                    if (tr != null && tr.name == "wake")
                    {
                        ok = PowerEngine.SetWakeOnACTask(tr.enabled, _daemonExePath);
                        lock (_stateLock) { _config.AutoWakeEnabled = tr.enabled; _config.Save(); }
                    }
                    else if (tr != null && tr.name == "startup")
                    {
                        ok = PowerEngine.SetStartupTask(tr.enabled, _daemonExePath);
                    }
                    InvalidateCaches(false, true);
                    AppLogger.Log("Config", string.Format("Task '{0}' -> {1} (ok={2})", tr != null ? tr.name : "?", tr != null && tr.enabled, ok), _config.EnableLogging);
                    WriteJson(res, 200, JsonHelper.Serialize(new SimpleResp { ok = ok, message = ok ? "Updated" : "Task update failed" }));
                }
                else if (path == "/api/action" && req.HttpMethod == "POST")
                {
                    ActionReq ar = JsonHelper.Deserialize<ActionReq>(body);
                    SimpleResp sr = HandleAction(ar);
                    WriteJson(res, 200, JsonHelper.Serialize(sr));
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

            if (a == "sleep")
            {
                BatteryTelemetry s = PowerEngine.GetBatteryTelemetry(_config.BatteryThresholdPercent);
                AppLogger.Log("Power", "Manual Modern Standby triggered from UI.", _config.EnableLogging);
                ExitBatteryDim("ManualSleep");
                _keepAwakeActive = false;
                _inModernStandbySleep = false;
                PowerEngine.TriggerSleep(_msgForm.Handle, s.Percent, false);
                SyncCountdownTimer();
                return new SimpleResp { ok = true, message = "Entering Modern Standby" };
            }
            if (a == "test-sleep")
            {
                if (_testSleepCountdown > 0) { _testSleepCountdown = -1; SyncCountdownTimer(); return new SimpleResp { ok = true, message = "Test cancelled" }; }
                _testSleepCountdown = 3;
                SyncCountdownTimer();
                return new SimpleResp { ok = true, message = "Sleeping in 3s..." };
            }
            if (a == "cancel-sleep")
            {
                _graceCountdown = -1;
                _testSleepCountdown = -1;
                _cooldownUntil = DateTime.Now.AddSeconds(Math.Max(30, _config.PostWakeCooldownSeconds));
                AppLogger.Log("Monitor", "Sleep cancelled by user.", _config.EnableLogging);
                EvaluatePowerState(false);
                SyncCountdownTimer();
                return new SimpleResp { ok = true, message = "Sleep cancelled" };
            }
            if (a == "lock") { PowerEngine.LockWorkStation(); return new SimpleResp { ok = true, message = "Locked" }; }
            if (a == "screen-off") { PowerEngine.TurnScreenOff(_msgForm.Handle); return new SimpleResp { ok = true, message = "Display off" }; }
            if (a == "snooze") { SetSnooze(ar.minutes); return new SimpleResp { ok = true, message = ar.minutes > 0 ? ("Snoozed " + ar.minutes + "m") : "Snooze cleared" }; }
            if (a == "optimize-all")
            {
                bool ok = PowerEngine.OptimizeAllForWakeOnAC(_daemonExePath);
                InvalidateCaches(true, true);
                AppLogger.Log("Health", "OptimizeAll executed (ok=" + ok + ").", _config.EnableLogging);
                return new SimpleResp { ok = ok, message = ok ? "All settings optimized" : "Partial optimization" };
            }
            if (a == "test-hook")
            {
                string cmd;
                lock (_stateLock) { cmd = _config.PostWakeCommand; }
                if (string.IsNullOrWhiteSpace(cmd)) return new SimpleResp { ok = false, message = "No command configured" };
                try
                {
                    Process.Start(new ProcessStartInfo { FileName = "cmd.exe", Arguments = "/c " + cmd, UseShellExecute = false, CreateNoWindow = true });
                    AppLogger.Log("Config", "Tested PostWakeCommand: " + cmd, _config.EnableLogging);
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
            BatteryTelemetry tel = PowerEngine.GetBatteryTelemetry(_config.BatteryThresholdPercent);
            DateTime now = DateTime.Now;

            if ((now - _lastHwRefresh).TotalSeconds >= 15)
            {
                BatteryHardwareInfo hw = PowerEngine.GetBatteryHardwareInfo();
                if (hw.Available) _hwInfo = hw;
                _lastHwRefresh = now;
            }
            if ((now - _lastWinSettingsRefresh).TotalSeconds >= 4 || _cachedWinSettings == null)
            {
                _cachedWinSettings = PowerEngine.GetAllWindowsPowerSettings();
                _lastWinSettingsRefresh = now;
            }
            if ((now - _lastTaskRefresh).TotalSeconds >= 30)
            {
                _cachedWakeTaskEnabled = PowerEngine.IsScheduledTaskEnabled(PowerEngine.WakeTaskName);
                _cachedStartupTaskEnabled = PowerEngine.IsScheduledTaskEnabled(PowerEngine.MonitorTaskName);
                _lastTaskRefresh = now;
            }

            lock (_stateLock)
            {
                if (tel.HasBattery && ((now - _lastHistorySample).TotalSeconds >= 15 || _batteryHistory.Count == 0))
                {
                    _lastHistorySample = now;
                    _batteryHistory.Add(tel.ExactPercent);
                    while (_batteryHistory.Count > 60) _batteryHistory.RemoveAt(0);
                }

                SystemHealthReport health = new SystemHealthReport
                {
                    IsModernStandby = PowerEngine.IsModernStandby(),
                    WakeTaskEnabled = _cachedWakeTaskEnabled,
                    StartupTaskEnabled = _cachedStartupTaskEnabled,
                    BatteryHibernateMinutes = _cachedWinSettings.HibernateTimeoutDcMin,
                    AcUnattendedSleepSeconds = _cachedWinSettings.AcUnattendedSleepSec,
                    RequirePasswordOnWake = _cachedWinSettings.RequirePasswordOnWake
                };

                return new DaemonStateDto
                {
                    telemetry = tel,
                    hardware = _hwInfo,
                    config = _config,
                    windowsSettings = _cachedWinSettings,
                    health = health,
                    statusText = _statusText,
                    statusTone = _statusTone,
                    activePowerRequestMode = PowerEngine.ActivePowerRequestMode,
                    graceCountdown = _graceCountdown,
                    testSleepCountdown = _testSleepCountdown,
                    snoozeRemainingMin = (now < _snoozeUntil) ? Math.Max(1, (int)Math.Ceiling((_snoozeUntil - now).TotalMinutes)) : 0,
                    cooldownRemainingSec = (now < _cooldownUntil) ? Math.Max(0, (int)Math.Ceiling((_cooldownUntil - now).TotalSeconds)) : 0,
                    lidOpen = _lidOpen,
                    energySaverOn = _energySaverOn,
                    daemonRamMb = Math.Round(Process.GetCurrentProcess().WorkingSet64 / (1024.0 * 1024.0), 1),
                    batteryHistory = new List<double>(_batteryHistory),
                    sessions = SleepSessionStore.Load().Sessions
                };
            }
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
            ExitBatteryDim("DaemonShutdown");
            if (_powerReg != null) { _powerReg.Dispose(); _powerReg = null; }
            PowerEngine.DisposePowerRequest();
            if (_trayIcon != null) { _trayIcon.Visible = false; _trayIcon.Dispose(); _trayIcon = null; }
            if (_msgForm != null) { _msgForm.Dispose(); _msgForm = null; }
            AppLogger.Log("Daemon", "PowerGuard Daemon stopped.", _config.EnableLogging);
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
