using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;

namespace KiloWake.Daemon
{
    /// <summary>
    /// Single source of truth for KiloWake's priority hierarchy, AC<->DC mode transitions,
    /// low-battery Auto-Sleep, DC minimum-power screen dimming, and keyboard backlight sync.
    ///
    /// Strict Priority Order (highest -> lowest):
    ///   P0: Hardware Critical Battery Safety Floor (always yields Keep Awake & restores hardware)
    ///   P1: Manual Sleep Protection (stays asleep on AC when OnlyWakeIfSleptByScript=true)
    ///   P2: Low-Battery Auto-Sleep (ALWAYS overrides Keep Awake on Battery at <= threshold)
    ///   P3: User Pause / Snooze / Post-Wake Cooldown
    ///   P4: AC Power Rules (KeepAwakeOnAC -> Display or Execution; DC->AC handoff to hardware screen-off)
    ///   P5: DC Battery Keep-Awake (Screen+CPU or Background 0%-Dim respecting Windows DC Display Off)
    ///   P6: Default Windows Power Policy (all holds released)
    /// </summary>
    public sealed class PowerArbitrator
    {
        private readonly object _lock;
        private readonly Func<IntPtr> _getHwnd;
        private readonly Func<WindowsPowerSettings> _getWinSettings;
        private readonly Action<int, int> _notifyPreSleep;
        private readonly Action _syncTimers;

        private AppConfig _config;
        private bool _keepAwakeActive;
        private string _keepAwakeAppliedMode = string.Empty;
        private bool _lastKnownOnAc;
        private bool _hasEvaluatedOnce;

        // Display / Brightness / Keyboard Backlight state
        private int _displayState = 1; // 0=Off, 1=On, 2=Dimmed
        private bool _lidOpen = true;
        private bool _energySaverOn;
        private bool _dcDimEligible;
        private bool _dcDimActive;
        private bool _acDimHandoffActive;
        private DateTime _suppressDisplayOnRestoreUntil = DateTime.MinValue;
        private int _savedBrightness = -1;
        private int _savedKbdLevel = -1;
        private uint _dimStartInputTick;

        // Auto-sleep & timer state
        private bool _inAutoModernStandby;
        private uint _sleepStartInputTick;
        private int _graceCountdown = -1;
        private int _testSleepCountdown = -1;
        private DateTime _cooldownUntil = DateTime.MinValue;
        private DateTime _snoozeUntil = DateTime.MinValue;
        private DateTime _acWakeStabilizeUntil = DateTime.MinValue;
        private DateTime _acWakeFallbackAt = DateTime.MinValue;
        private DateTime _acToDcTakeoverUntil = DateTime.MinValue;
        private DateTime _recentAcToDcUntil = DateTime.MinValue;
        private DateTime _manualDisplayOffUntil = DateTime.MinValue;
        private DateTime _lastDcDisplayRescueAt = DateTime.MinValue;
        private bool _suspendedByDcLidClose;
        private DateTime _acLidResumeGuardUntil = DateTime.MinValue;
        private DateTime _lastKernelResumeAt = DateTime.MinValue;
        private bool _lastKernelResumeOnAc;
        private DateTime _lastDarkWakeLogAt = DateTime.MinValue;

        // Observable status & history
        private string _statusText = "Monitoring";
        private string _statusTone = "cyan";
        private int _lastBatteryPct = 100;
        private readonly List<double> _batteryHistory = new List<double>();
        private DateTime _lastHistorySample = DateTime.MinValue;

        public PowerArbitrator(
            object stateLock,
            AppConfig initialConfig,
            Func<IntPtr> getHwnd,
            Func<WindowsPowerSettings> getWinSettings,
            Action<int, int> notifyPreSleep,
            Action syncTimers)
        {
            _lock = stateLock;
            _config = initialConfig;
            _getHwnd = getHwnd;
            _getWinSettings = getWinSettings;
            _notifyPreSleep = notifyPreSleep;
            _syncTimers = syncTimers;
        }

        public AppConfig Config { get { lock (_lock) { return _config; } } }
        public string StatusText { get { lock (_lock) { return _statusText; } } }
        public string StatusTone { get { lock (_lock) { return _statusTone; } } }
        public int LastBatteryPct { get { lock (_lock) { return _lastBatteryPct; } } }
        public bool LidOpen { get { lock (_lock) { return _lidOpen; } } }
        public bool EnergySaverOn { get { lock (_lock) { return _energySaverOn; } } }
        public int GraceCountdown { get { lock (_lock) { return _graceCountdown; } } }
        public int TestSleepCountdown { get { lock (_lock) { return _testSleepCountdown; } } }
        public bool NeedsCountdownTimer
        {
            get
            {
                lock (_lock)
                {
                    return (_graceCountdown >= 0)
                        || (_testSleepCountdown > 0)
                        || (DateTime.Now < _cooldownUntil)
                        || (DateTime.Now < _snoozeUntil)
                        || (DateTime.Now < _acWakeStabilizeUntil)
                        || _inAutoModernStandby;
                }
            }
        }
        public bool NeedsDimTimer { get { lock (_lock) { return _dcDimEligible || _dcDimActive || _acDimHandoffActive; } } }
        public bool IsDimActive { get { lock (_lock) { return _dcDimActive || _acDimHandoffActive; } } }

        public int SnoozeRemainingMin
        {
            get
            {
                lock (_lock)
                {
                    return (DateTime.Now < _snoozeUntil)
                        ? Math.Max(1, (int)Math.Ceiling((_snoozeUntil - DateTime.Now).TotalMinutes))
                        : 0;
                }
            }
        }

        public int CooldownRemainingSec
        {
            get
            {
                lock (_lock)
                {
                    return (DateTime.Now < _cooldownUntil)
                        ? Math.Max(0, (int)Math.Ceiling((_cooldownUntil - DateTime.Now).TotalSeconds))
                        : 0;
                }
            }
        }

        public List<double> SnapshotBatteryHistory(BatteryTelemetry tel)
        {
            lock (_lock)
            {
                RecordHistorySampleLocked(tel);
                return new List<double>(_batteryHistory);
            }
        }

        public void UpdateConfig(AppConfig incoming)
        {
            lock (_lock)
            {
                if (incoming.AutoSleepEnabled != _config.AutoSleepEnabled)
                {
                    _graceCountdown = -1;
                    _snoozeUntil = DateTime.MinValue;
                }
                _config = incoming;
                _config.Save();
            }
            Evaluate(false);
        }

        public void ToggleAutoSleep()
        {
            lock (_lock)
            {
                _config.AutoSleepEnabled = !_config.AutoSleepEnabled;
                _graceCountdown = -1;
                _snoozeUntil = DateTime.MinValue;
                _config.Save();
            }
            Evaluate(false);
        }

        public void SetSnooze(int mins)
        {
            lock (_lock)
            {
                if (mins <= 0)
                {
                    _snoozeUntil = DateTime.MinValue;
                    AppLogger.Log("Monitor", "Snooze cleared.", _config.EnableLogging);
                }
                else
                {
                    _snoozeUntil = DateTime.Now.AddMinutes(mins);
                    _graceCountdown = -1;
                    AppLogger.Log("Monitor", "Auto-Sleep snoozed for " + mins + "m.", _config.EnableLogging);
                }
            }
            Evaluate(false);
        }

        public void CancelSleep()
        {
            lock (_lock)
            {
                _graceCountdown = -1;
                _testSleepCountdown = -1;
                _cooldownUntil = DateTime.Now.AddSeconds(Math.Max(30, _config.PostWakeCooldownSeconds));
                AppLogger.Log("Monitor", "Sleep cancelled by user.", _config.EnableLogging);
            }
            Evaluate(false);
        }

        public string ToggleTestSleep()
        {
            lock (_lock)
            {
                if (_testSleepCountdown > 0)
                {
                    _testSleepCountdown = -1;
                    _syncTimers();
                    return "Test cancelled";
                }
                _testSleepCountdown = 3;
                _syncTimers();
                return "Sleeping in 3s...";
            }
        }

        public void TriggerManualSleep(string sourceLabel)
        {
            BatteryTelemetry snap = PowerEngine.GetBatteryTelemetry(_config.BatteryThresholdPercent);
            lock (_lock)
            {
                AppLogger.Log("Power", "Manual Modern Standby triggered from " + sourceLabel + ".", _config.EnableLogging);
                RestoreHardwareLocked("ManualSleep", true);
                _keepAwakeActive = false;
                _keepAwakeAppliedMode = string.Empty;
                _inAutoModernStandby = false;
                _dcDimEligible = false;
                _acWakeStabilizeUntil = DateTime.MinValue;
                _acWakeFallbackAt = DateTime.MinValue;
                _acToDcTakeoverUntil = DateTime.MinValue;
                _recentAcToDcUntil = DateTime.MinValue;
                _suspendedByDcLidClose = false;
                _acLidResumeGuardUntil = DateTime.MinValue;
            }
            PowerEngine.TriggerSleep(_getHwnd(), snap.Percent, false);
            _syncTimers();
        }

        public void TurnDisplayOffManual()
        {
            lock (_lock)
            {
                _manualDisplayOffUntil = DateTime.Now.AddSeconds(15);
                DimKeyboardBacklightLocked("ManualDisplayOff");
            }
            HardwareControl.TurnScreenOff(_getHwnd());
        }

        // ==================== KERNEL POWER EVENTS ====================

        public void OnSuspendBroadcast()
        {
            bool preemptAcDropTakeover = false;
            lock (_lock)
            {
                DateTime now = DateTime.Now;
                bool inProtectedState = _inAutoModernStandby
                    || (now < _acWakeStabilizeUntil)
                    || (now < _acToDcTakeoverUntil)
                    || (now < _acLidResumeGuardUntil);

                // If Windows delivered PBT_APMSUSPEND *before* GUID_ACDC_POWER_SOURCE when AC cut out
                // while the screen was off in AC Background mode, preempt DC Modern Standby right here
                // so the laptop doesn't sleep on battery while well above the Auto-Sleep threshold!
                if (!inProtectedState
                    && _keepAwakeActive
                    && _keepAwakeAppliedMode == "Execution"
                    && _config.KeepAwakeOnAC
                    && _config.KeepAwakeOnBattery
                    && _lidOpen)
                {
                    BatteryTelemetry cur = PowerEngine.GetBatteryTelemetry(_config.BatteryThresholdPercent);
                    WindowsPowerSettings ws = _getWinSettings();
                    int critFloor = Math.Max(15, (ws != null ? ws.CriticalBatteryPercentDc : 15) + 3);
                    int pct = cur.HasBattery ? cur.Percent : 100;
                    bool isSnoozed = (now < _snoozeUntil);
                    bool aboveThreshold = !_config.AutoSleepEnabled || isSnoozed || (pct > _config.BatteryThresholdPercent);

                    if (cur.HasBattery && cur.IsUnplugged && pct > critFloor && aboveThreshold)
                    {
                        PowerEngine.SetKeepAwake(true, "Display (Dim)");
                        _keepAwakeAppliedMode = "Display (Dim)";
                        _dcDimEligible = true;
                        _lastKnownOnAc = false;
                        _hasEvaluatedOnce = true;
                        _acToDcTakeoverUntil = now.AddSeconds(5);
                        _suppressDisplayOnRestoreUntil = now.AddSeconds(4);
                        preemptAcDropTakeover = true;
                        inProtectedState = true;
                        AppLogger.Log("Power", string.Format("AC dropped while screen off (battery {0}%) — preempting DC suspend with Display (Dim) takeover.", pct), _config.EnableLogging);
                    }
                }

                // Never wipe an active auto-sleep marker during a dark standby suspend where display never turned on
                // and no user input occurred since Auto-Sleep began (e.g., 1s AC flicker while asleep).
                bool darkAutoSleepReturn = (_displayState == 0)
                    && (HardwareControl.GetLastInputTick() == _sleepStartInputTick)
                    && SleepSessionStore.HasSleepMarker();

                if (darkAutoSleepReturn && !inProtectedState)
                {
                    _inAutoModernStandby = true;
                    inProtectedState = true;
                    AppLogger.Log("Monitor", "System returning to Modern Standby after dark wake/flicker — preserving auto-sleep marker.", _config.EnableLogging);
                }

                if (!preemptAcDropTakeover)
                {
                    RestoreBrightnessLocked("SystemSuspend");
                }

                if (!inProtectedState)
                {
                    bool wasHeld = _keepAwakeActive;
                    bool forcedByDcLidClose = false;
                    if (wasHeld && !_lidOpen && _config.KeepAwakeOnAC)
                    {
                        BatteryTelemetry curBat = PowerEngine.GetBatteryTelemetry(_config.BatteryThresholdPercent);
                        WindowsPowerSettings wsLid = _getWinSettings();
                        if (curBat.HasBattery && curBat.IsUnplugged && (wsLid != null && wsLid.LidActionAc == 0))
                        {
                            forcedByDcLidClose = true;
                        }
                    }

                    // P1: Manual sleep clears stale auto-sleep marker and releases KeepAwake
                    SleepSessionStore.ClearSleepMarker();
                    ReleasePowerRequestLocked();
                    if (forcedByDcLidClose)
                    {
                        _suspendedByDcLidClose = true;
                        AppLogger.Log("Power", "System suspending on battery with lid closed (Modern Standby limit) — will auto-resume AC Keep Awake when power returns.", _config.EnableLogging);
                    }
                    else if (wasHeld)
                    {
                        AppLogger.Log("Power", "System suspending (PBT_APMSUSPEND) — released KeepAwake.", _config.EnableLogging);
                    }
                }
            }

            if (preemptAcDropTakeover)
            {
                CompleteAcToDcScreenOffTakeover();
            }
            _syncTimers();
        }

        public void OnDisplayStateChanged(int newState)
        {
            bool triggerResume = false;
            bool triggerEval = false;
            bool syncNeeded = false;
            bool rescueDcDim = false;
            bool rescueDcDisplayOnly = false;
            lock (_lock)
            {
                DateTime now = DateTime.Now;
                int prev = _displayState;
                _displayState = newState;

                if (newState == 0)
                {
                    // Hardware display turned OFF (Windows natural AC Idle Timeout or manual Display Off):
                    // complete any pending AC dim handoff while keeping _savedBrightness & _savedKbdLevel for wake.
                    if (_acDimHandoffActive)
                    {
                        _acDimHandoffActive = false;
                        syncNeeded = true;
                    }
                    _suppressDisplayOnRestoreUntil = DateTime.MinValue;
                    DimKeyboardBacklightLocked("DisplayOff");

                    // Rescue against Windows firing DC Idle Timeout milliseconds after AC->DC transition
                    // (when user was idle between DC Display Off and AC Display Off): leaving display OFF on DC
                    // triggers Windows' 5-minute DC Modern Standby cutoff and disconnects the laptop.
                    if (_keepAwakeActive
                        && (_keepAwakeAppliedMode == "Display (Dim)" || _keepAwakeAppliedMode == "Display")
                        && _lidOpen
                        && !_inAutoModernStandby
                        && now < _recentAcToDcUntil
                        && now >= _manualDisplayOffUntil
                        && (now - _lastDcDisplayRescueAt).TotalSeconds >= 10.0)
                    {
                        BatteryTelemetry cur = PowerEngine.GetBatteryTelemetry(_config.BatteryThresholdPercent);
                        if (cur.HasBattery && cur.IsUnplugged)
                        {
                            _lastDcDisplayRescueAt = now;
                            _acToDcTakeoverUntil = now.AddSeconds(5);
                            _suppressDisplayOnRestoreUntil = now.AddSeconds(4);
                            if (_keepAwakeAppliedMode == "Display (Dim)") rescueDcDim = true;
                            else rescueDcDisplayOnly = true;
                            AppLogger.Log("Power", "Windows turned display off right after AC->DC switch — rescuing panel to keep Modern Standby blocked.", _config.EnableLogging);
                        }
                    }
                }
                else if (prev == 0 && newState != 0)
                {
                    _suspendedByDcLidClose = false;
                    if (now < _suppressDisplayOnRestoreUntil)
                    {
                        // Display woke due to KiloWake's own AC->DC seamless 0%-dim takeover; keep 0% dim intact.
                        _suppressDisplayOnRestoreUntil = DateTime.MinValue;
                        _dimStartInputTick = HardwareControl.GetLastInputTick();
                    }
                    else
                    {
                        // Hardware display turned BACK ON -> restore any deferred screen brightness & keyboard backlight!
                        RestoreHardwareLocked("DisplayOn", false);
                        if (_inAutoModernStandby) triggerResume = true;
                        else triggerEval = true;
                    }
                }
            }

            if (rescueDcDim) CompleteAcToDcScreenOffTakeover();
            else if (rescueDcDisplayOnly) HardwareControl.WakeDisplayOnly();

            if (triggerResume) OnSystemResumed("DisplayWake");
            else if (triggerEval) Evaluate(true);
            else if (syncNeeded) _syncTimers();
        }

        public void OnLidStateChanged(bool open)
        {
            lock (_lock)
            {
                _lidOpen = open;
                if (open) _suspendedByDcLidClose = false;
            }
        }
        public void OnEnergySaverChanged(bool on) { lock (_lock) { _energySaverOn = on; } }

        public void OnSystemResumed(string source)
        {
            BatteryTelemetry after = PowerEngine.GetBatteryTelemetry(_config.BatteryThresholdPercent);
            bool signalAcWakePulse = false;
            lock (_lock)
            {
                DateTime now = DateTime.Now;
                bool isKernelSource = (source == "KernelResume");
                bool isDarkKernelWake = isKernelSource
                    && (_displayState == 0)
                    && (HardwareControl.GetLastInputTick() == _sleepStartInputTick);

                // Modern Standby routinely performs dark maintenance wakes (e.g., Austerity Battery Drain Budget,
                // Windows Update, NIC compliance) while display stays OFF with zero user input.
                // NEVER treat a dark battery wake as a user resume and NEVER delete last-auto-sleep.txt!
                if (isDarkKernelWake && !after.IsOnAC)
                {
                    if (_inAutoModernStandby && (now - _lastDarkWakeLogAt).TotalSeconds >= 2.0)
                    {
                        _lastDarkWakeLogAt = now;
                        AppLogger.Log("Monitor", string.Format("Ignored dark Modern Standby maintenance wake during Auto-Sleep (Battery={0}%, marker preserved).", after.Percent), _config.EnableLogging);
                    }
                    return;
                }

                // Deduplicate paired PBT_APMRESUMEAUTOMATIC + PBT_APMRESUMESUSPEND broadcasts
                if (isKernelSource && (now - _lastKernelResumeAt).TotalSeconds < 1.5 && after.IsOnAC == _lastKernelResumeOnAc)
                {
                    return;
                }
                if (isKernelSource)
                {
                    _lastKernelResumeAt = now;
                    _lastKernelResumeOnAc = after.IsOnAC;
                }

                bool wasAuto = _inAutoModernStandby;
                bool acReturningFromAuto = after.IsOnAC && _config.AutoWakeEnabled && (wasAuto || SleepSessionStore.HasSleepMarker());
                _inAutoModernStandby = false;
                // Only start PostWakeCooldown when the display actually woke (avoid fake cooldown on a 1s dark AC flicker)
                if (!acReturningFromAuto || _displayState != 0)
                {
                    _cooldownUntil = now.AddSeconds(Math.Max(15, _config.PostWakeCooldownSeconds));
                }

                if (_displayState != 0)
                {
                    RestoreHardwareLocked("SystemResume", false);
                }

                if (acReturningFromAuto)
                {
                    // Keep last-auto-sleep.txt intact for WakeOnAC task, stabilize past Windows' 5s AC/DC Display Burst,
                    // and arm a 4s built-in fallback in case the Task Scheduler WakeOnAC task is delayed or disabled.
                    ArmAcWakeStabilizationLocked(now);
                    signalAcWakePulse = true;
                }
                else if (wasAuto && !after.IsOnAC)
                {
                    DateTime st; int sp;
                    if (SleepSessionStore.TryConsumeSleepMarker(out st, out sp))
                    {
                        SleepSessionStore.RecordCompletedSession(st, sp >= 0 ? sp : after.Percent, now, after.Percent, false);
                    }
                }

                AppLogger.Log("Monitor", string.Format("Resumed ({0}) — IsOnAC={1}, Battery={2}%.", source, after.IsOnAC, after.Percent), _config.EnableLogging);
            }

            if (signalAcWakePulse)
            {
                HardwareControl.SignalUserPresent();
            }
            Evaluate(true);
        }

        // ==================== TIMER TICKS ====================

        public void OnCountdownTick()
        {
            bool runTestSleep = false;
            bool runAcWakeFallback = false;
            DateTime fallbackSleepTime = DateTime.Now;
            int fallbackSleepPct = -1;
            string postWakeCmd = string.Empty;
            bool logEnabled = false;

            lock (_lock)
            {
                logEnabled = _config.EnableLogging;
                if (_testSleepCountdown > 0)
                {
                    _testSleepCountdown--;
                    if (_testSleepCountdown > 0) return;
                    _testSleepCountdown = -1;
                    runTestSleep = true;
                }
                else if (_acWakeFallbackAt != DateTime.MinValue && DateTime.Now >= _acWakeFallbackAt)
                {
                    _acWakeFallbackAt = DateTime.MinValue;
                    if (_config.AutoWakeEnabled)
                    {
                        BatteryTelemetry check = PowerEngine.GetBatteryTelemetry(_config.BatteryThresholdPercent);
                        if (check.IsOnAC && SleepSessionStore.TryConsumeSleepMarker(out fallbackSleepTime, out fallbackSleepPct))
                        {
                            runAcWakeFallback = true;
                            postWakeCmd = _config.PostWakeCommand ?? string.Empty;
                        }
                    }
                }
            }

            if (runAcWakeFallback)
            {
                BatteryTelemetry snap = PowerEngine.GetBatteryTelemetry(_config.BatteryThresholdPercent);
                AppLogger.Log("WakeOnAC", string.Format("Scheduled WakeOnAC did not consume marker within 4s — executing built-in AC wake fallback (Battery={0}%).", snap.Percent), logEnabled);
                HardwareControl.WakeSystemAndDisplay();
                DateTime now = DateTime.Now;
                int recPct = (fallbackSleepPct >= 0) ? fallbackSleepPct : snap.Percent;
                SleepSessionStore.RecordCompletedSession(fallbackSleepTime, recPct, now, snap.Percent, true);
                AppLogger.Log("Outage", string.Format("Recovered from {0} outage ({1}% -> {2}%).",
                    SleepSessionStore.FormatDuration((now - fallbackSleepTime).TotalSeconds), recPct, snap.Percent), logEnabled);

                if (!string.IsNullOrWhiteSpace(postWakeCmd))
                {
                    string cmdCopy = postWakeCmd;
                    bool logCopy = logEnabled;
                    ThreadPool.QueueUserWorkItem(delegate
                    {
                        double netSecs = PowerEngine.WaitForNetworkReady(6);
                        if (netSecs >= 0) AppLogger.Log("WakeOnAC", string.Format("Network ready in {0:0.0}s.", netSecs), logCopy);
                        try
                        {
                            AppLogger.Log("WakeOnAC", "Running PostWakeCommand: " + cmdCopy, logCopy);
                            Process.Start(new ProcessStartInfo { FileName = "cmd.exe", Arguments = "/c " + cmdCopy, UseShellExecute = false, CreateNoWindow = true });
                        }
                        catch (Exception ex) { AppLogger.Log("WakeOnAC", "PostWakeCommand failed: " + ex.Message, logCopy); }
                    });
                }
            }

            if (runTestSleep)
            {
                BatteryTelemetry s = PowerEngine.GetBatteryTelemetry(_config.BatteryThresholdPercent);
                lock (_lock)
                {
                    AppLogger.Log("Health", "Running user-initiated Modern Standby test...", _config.EnableLogging);
                    RestoreHardwareLocked("TestSleep", true);
                    _keepAwakeActive = false;
                    _keepAwakeAppliedMode = string.Empty;
                    _dcDimEligible = false;
                    _inAutoModernStandby = PowerEngine.IsModernStandby();
                    _sleepStartInputTick = HardwareControl.GetLastInputTick();
                }
                bool modern = PowerEngine.TriggerSleep(_getHwnd(), s.Percent, true);
                lock (_lock)
                {
                    _inAutoModernStandby = modern;
                    _sleepStartInputTick = HardwareControl.GetLastInputTick();
                }
                _syncTimers();
                return;
            }

            Evaluate(false);
        }

        public void OnDimTimerTick()
        {
            bool syncNeeded = false;
            lock (_lock)
            {
                if (_acDimHandoffActive)
                {
                    if (HardwareControl.GetLastInputTick() != _dimStartInputTick)
                    {
                        RestoreHardwareLocked("UserInput", true);
                        _statusText = (_config.KeepAwakeMode == "Execution") ? "Background Active" : "Keeping Awake";
                        syncNeeded = true;
                    }
                }
                else if (!_dcDimEligible)
                {
                    if (_dcDimActive) RestoreHardwareLocked("DcDimNoLongerEligible", true);
                    syncNeeded = true;
                }
                else if (_dcDimActive)
                {
                    if (HardwareControl.GetLastInputTick() != _dimStartInputTick)
                    {
                        RestoreHardwareLocked("UserInput", true);
                        _statusText = "Awake · Sleep <= " + _config.BatteryThresholdPercent + "%";
                    }
                }
                else
                {
                    WindowsPowerSettings ws = _getWinSettings();
                    int timeoutSec = (ws != null) ? ws.DisplayTimeoutDcSec : 180;
                    if (timeoutSec > 0) // 0 = Windows On Battery Display Off is Never
                    {
                        uint idleMs = HardwareControl.GetIdleMilliseconds();
                        if (idleMs >= (uint)(timeoutSec * 1000))
                        {
                            EnterDcDimLocked(string.Format("Idle {0}s matching DC Display Off", timeoutSec));
                            _statusText = "Dimmed · Sleep <= " + _config.BatteryThresholdPercent + "%";
                            syncNeeded = true;
                        }
                    }
                }
            }
            if (syncNeeded) _syncTimers();
        }

        // ==================== CORE PRIORITY ARBITRATION ====================

        public void Evaluate(bool fromKernelEvent)
        {
            BatteryTelemetry snap = PowerEngine.GetBatteryTelemetry(_config.BatteryThresholdPercent);
            WindowsPowerSettings ws = _getWinSettings();

            bool notifyPreSleep = false;
            int notifyPct = 0, notifyGrace = 0;
            bool triggerAutoSleepNow = false;
            bool wakeDisplayForAcToDcTakeover = false;
            bool signalAcWakePulse = false;
            bool userWokeFromAutoStandby = false;

            lock (_lock)
            {
                RecordHistorySampleLocked(snap);

                DateTime now = DateTime.Now;
                int pct = snap.HasBattery ? snap.Percent : 100;
                _lastBatteryPct = pct;
                bool isSnoozed = (now < _snoozeUntil);
                bool inCooldown = (now < _cooldownUntil);

                bool powerSourceChanged = _hasEvaluatedOnce && (snap.IsOnAC != _lastKnownOnAc);
                bool transitionedAcToDc = powerSourceChanged && !snap.IsOnAC;
                bool transitionedDcToAc = powerSourceChanged && snap.IsOnAC;
                _lastKnownOnAc = snap.IsOnAC;
                _hasEvaluatedOnce = true;

                // Cancel AC wake stabilization if power drops back to battery
                if (!snap.IsOnAC)
                {
                    bool wasStabilizingAcWake = (now < _acWakeStabilizeUntil);
                    _acWakeStabilizeUntil = DateTime.MinValue;
                    _acWakeFallbackAt = DateTime.MinValue;
                    _acLidResumeGuardUntil = DateTime.MinValue;

                    // If AC merely flickered on/off while the display stayed OFF and WakeOnAC did not consume
                    // the auto-sleep marker, stay in Auto-Sleep so PBT_APMSUSPEND never wipes last-auto-sleep.txt!
                    if (wasStabilizingAcWake && _displayState == 0 && SleepSessionStore.HasSleepMarker())
                    {
                        _inAutoModernStandby = true;
                        _cooldownUntil = DateTime.MinValue;
                        AppLogger.Log("Monitor", "AC flickered off before Auto-Sleep wake completed — staying in Auto-Sleep (marker preserved).", _config.EnableLogging);
                    }
                }
                else
                {
                    _acToDcTakeoverUntil = DateTime.MinValue;
                    _recentAcToDcUntil = DateTime.MinValue;
                    if (_suspendedByDcLidClose && _config.KeepAwakeOnAC)
                    {
                        // Laptop was actively running with lid closed on AC (LidActionAc=Do Nothing), then an AC outage
                        // forced Windows DC Modern Standby; AC is now back -> immediately bring AC Keep Awake back online!
                        _suspendedByDcLidClose = false;
                        _acLidResumeGuardUntil = now.AddSeconds(8);
                        signalAcWakePulse = true;
                        AppLogger.Log("Power", "AC restored after lid-closed battery suspend — re-engaging AC Keep Awake automatically.", _config.EnableLogging);
                    }
                    if (_config.AutoWakeEnabled && (_inAutoModernStandby || SleepSessionStore.HasSleepMarker()))
                    {
                        // AC returned via GUID_ACDC_POWER_SOURCE before or alongside KernelResume
                        _inAutoModernStandby = false;
                        if (now >= _acWakeStabilizeUntil)
                        {
                            ArmAcWakeStabilizationLocked(now);
                            signalAcWakePulse = true;
                        }
                    }
                }

                bool inAcWakeStabilize = snap.IsOnAC && (now < _acWakeStabilizeUntil);
                bool inAcLidResumeGuard = snap.IsOnAC && (now < _acLidResumeGuardUntil);

                // ---- P0: Hardware Critical Safety Floor ----
                int critFloor = Math.Max(15, (ws != null ? ws.CriticalBatteryPercentDc : 15) + 3);
                bool belowSafetyFloor = snap.HasBattery && snap.IsUnplugged && (pct <= critFloor);

                // ---- P2: Low-Battery Auto-Sleep Check (TOP AUTOMATION PRIORITY!) ----
                bool autoSleepWantsToAct = snap.HasBattery
                    && snap.IsUnplugged
                    && _config.AutoSleepEnabled
                    && !isSnoozed
                    && !inCooldown
                    && !_inAutoModernStandby
                    && (pct <= _config.BatteryThresholdPercent);

                // ---- P1: Manual Sleep Detection ----
                bool sleepingManually = (_displayState == 0) && !_inAutoModernStandby && !_keepAwakeActive && !inAcWakeStabilize && !inAcLidResumeGuard;
                bool suppressAcForManualSleep = snap.IsOnAC && sleepingManually && _config.OnlyWakeIfSleptByScript;
                bool suppressDcForManualSleep = snap.IsUnplugged && sleepingManually;

                // ---- P4 & P5: AC vs DC Keep-Awake Arbitration ----
                bool aboveAutoSleepFloor = !_config.AutoSleepEnabled || isSnoozed || (pct > _config.BatteryThresholdPercent);
                bool keepOnAc = inAcWakeStabilize || (snap.IsOnAC && _config.KeepAwakeOnAC && !suppressAcForManualSleep);
                bool keepOnDc = snap.IsUnplugged
                    && _config.KeepAwakeOnAC
                    && _config.KeepAwakeOnBattery
                    && !belowSafetyFloor
                    && !autoSleepWantsToAct
                    && aboveAutoSleepFloor
                    && _graceCountdown < 0
                    && !_inAutoModernStandby
                    && !suppressDcForManualSleep;

                if (transitionedAcToDc && keepOnDc && _lidOpen)
                {
                    // Immediately reset Windows' DC display idle timer so if user was idle between DC Display Off
                    // and AC Display Off, Windows doesn't drop the display off 200ms after AC unplugs.
                    _recentAcToDcUntil = now.AddSeconds(5);
                    signalAcWakePulse = true;
                }

                bool shouldKeep = keepOnAc || keepOnDc;
                bool wantDcDim = keepOnDc && (_config.KeepAwakeMode == "Execution");
                bool wasDcDimmed = _dcDimActive;
                bool wasScreenOffAcBg = (_displayState == 0) && _keepAwakeActive && (_keepAwakeAppliedMode == "Execution");

                _dcDimEligible = wantDcDim;
                string effectiveReqMode = inAcWakeStabilize ? "Display" : (wantDcDim ? "Display (Dim)" : _config.KeepAwakeMode);
                int acDisplayOffSec = (ws != null) ? ws.DisplayTimeoutAcSec : 0;
                bool acWantsScreenOffBg = keepOnAc && (_config.KeepAwakeMode == "Execution") && (acDisplayOffSec > 0);

                // ---- Handle DC <-> AC Dim State Handoff Seamlessly ----
                if (transitionedDcToAc && wasDcDimmed)
                {
                    if (acWantsScreenOffBg)
                    {
                        // Zero-flash, Modern Standby-safe handoff:
                        // Switch from DC 0%-dim to AC Execution WITHOUT calling SC_MONITORPOWER (which Windows
                        // Modern Standby treats as SleepButton and forces PBT_APMSUSPEND sleep).
                        // Keep brightness at 0% until Windows' natural AC Display Off idle timeout powers
                        // off the panel (Event 506: Idle Timeout) or the user touches mouse/keyboard.
                        _dcDimActive = false;
                        _acDimHandoffActive = true;
                        _dimStartInputTick = HardwareControl.GetLastInputTick();
                        AppLogger.Log("Power", "AC restored while DC-dimmed — switching to AC Execution (0% dim until Windows AC Display Off).", _config.EnableLogging);
                    }
                    else
                    {
                        // AC Screen+CPU or AC Display Off=Never or KeepAwake=Off -> immediately restore full brightness & backlight
                        RestoreHardwareLocked("ACRestored", true);
                    }
                }
                else if (transitionedAcToDc && _acDimHandoffActive)
                {
                    if (wantDcDim)
                    {
                        // AC dropped again before Windows AC Display Off fired -> seamlessly resume Battery 0%-dim
                        _acDimHandoffActive = false;
                        _dcDimActive = true;
                        AppLogger.Log("Power", "AC dropped during AC dim handoff — seamlessly resuming Battery 0%-dim.", _config.EnableLogging);
                    }
                    else
                    {
                        RestoreHardwareLocked(belowSafetyFloor ? "SafetyFloor" : (autoSleepWantsToAct ? "AutoSleepPriority" : "ModeChanged"), true);
                    }
                }
                else if (_acDimHandoffActive && !acWantsScreenOffBg)
                {
                    RestoreHardwareLocked("ModeChanged", true);
                }
                else if (!wantDcDim && _dcDimActive)
                {
                    RestoreHardwareLocked(belowSafetyFloor ? "SafetyFloor" : (autoSleepWantsToAct ? "AutoSleepPriority" : "ModeChanged"), true);
                }

                // ---- Apply Kernel PowerRequest ----
                if (shouldKeep != _keepAwakeActive || (shouldKeep && _keepAwakeAppliedMode != effectiveReqMode))
                {
                    PowerEngine.SetKeepAwake(shouldKeep, effectiveReqMode);
                    _keepAwakeActive = shouldKeep;
                    _keepAwakeAppliedMode = shouldKeep ? effectiveReqMode : string.Empty;

                    string logMsg = !shouldKeep
                        ? "Kernel PowerRequest released."
                        : (snap.IsOnAC
                            ? ("AC connected — holding kernel PowerRequest (" + effectiveReqMode + ").")
                            : string.Format("On battery ({0}%) — holding kernel PowerRequest ({1}) until <= {2}%.", pct, effectiveReqMode, _config.BatteryThresholdPercent));
                    AppLogger.Log("Power", logMsg, _config.EnableLogging);

                    // ---- Handle AC -> DC Transition while AC Screen was OFF in Background Mode ----
                    if (transitionedAcToDc && wantDcDim && wasScreenOffAcBg && _lidOpen)
                    {
                        // Guard against Windows' reflexive DC PBT_APMSUSPEND BEFORE running any slow WMI brightness calls!
                        // WakeDisplayOnly() will fire first (outside _lock) to abort DC Modern Standby in <50ms,
                        // and then EnterDcDimLocked() will dim the screen to 0% + keyboard backlight off.
                        _acToDcTakeoverUntil = now.AddSeconds(5);
                        _suppressDisplayOnRestoreUntil = now.AddSeconds(4);
                        wakeDisplayForAcToDcTakeover = true;
                    }
                }

                // ---- State Machine Status & P2 Auto-Sleep Countdown ----
                if (!_config.AutoSleepEnabled)
                {
                    _graceCountdown = -1;
                    _statusText = _dcDimActive
                        ? "Dimmed · Auto-Sleep Off"
                        : (shouldKeep ? "Keeping Awake · Paused" : "Auto-Sleep Paused");
                    _statusTone = "neutral";
                }
                else if (isSnoozed)
                {
                    _graceCountdown = -1;
                    int rem = Math.Max(1, (int)Math.Ceiling((_snoozeUntil - DateTime.Now).TotalMinutes));
                    _statusText = "Snoozed (" + rem + "m)";
                    _statusTone = "cyan";
                }
                else if (snap.IsOnAC)
                {
                    _inAutoModernStandby = false;
                    if (_graceCountdown >= 0)
                    {
                        _graceCountdown = -1;
                        AppLogger.Log("Monitor", "AC reconnected during grace — sleep cancelled.", _config.EnableLogging);
                    }
                    _statusText = inAcWakeStabilize
                        ? "Waking on AC..."
                        : (shouldKeep
                            ? (_config.KeepAwakeMode == "Execution" ? "Background Active" : "Keeping Awake")
                            : "Monitoring");
                    _statusTone = shouldKeep ? "green" : "cyan";
                }
                else if (_inAutoModernStandby)
                {
                    if (HardwareControl.GetLastInputTick() != _sleepStartInputTick)
                    {
                        userWokeFromAutoStandby = true;
                    }
                    else
                    {
                        _statusText = "Modern Standby";
                        _statusTone = "cyan";
                    }
                }
                else if (inCooldown)
                {
                    int rem = (int)Math.Ceiling((_cooldownUntil - DateTime.Now).TotalSeconds);
                    _statusText = "Cooldown " + rem + "s";
                    _statusTone = "amber";
                }
                else if (autoSleepWantsToAct)
                {
                    // P2: Low-Battery Auto-Sleep has highest automation priority!
                    if (_graceCountdown < 0)
                    {
                        _graceCountdown = Math.Max(0, _config.GracePeriodSeconds);
                        AppLogger.Log("Monitor", string.Format("Unplugged at {0}% (<= {1}%). Starting {2}s grace countdown...", pct, _config.BatteryThresholdPercent, _graceCountdown), _config.EnableLogging);
                        if (_config.NotifyBeforeSleep && _graceCountdown >= 3)
                        {
                            notifyPreSleep = true;
                            notifyPct = pct;
                            notifyGrace = _graceCountdown;
                        }
                    }

                    if (_graceCountdown > 0)
                    {
                        _statusText = "Sleeping in " + _graceCountdown + "s";
                        _statusTone = "rose";
                        if (!fromKernelEvent) _graceCountdown--;
                    }
                    else
                    {
                        _graceCountdown = -1;
                        // Restore brightness & keyboard level cleanly before entering sleep
                        RestoreHardwareLocked("AutoSleep", true);
                        ReleasePowerRequestLocked();
                        // Arm auto-standby state BEFORE TriggerSleep so any synchronous WM_POWERBROADCAST never clears the marker
                        _inAutoModernStandby = PowerEngine.IsModernStandby();
                        _sleepStartInputTick = HardwareControl.GetLastInputTick();
                        triggerAutoSleepNow = true;
                        AppLogger.Log("Monitor", string.Format("Entering {0} (Unplugged, Battery={1}%).", PowerEngine.IsModernStandby() ? "Modern Standby (S0)" : "Sleep (S3)", pct), _config.EnableLogging);
                    }
                }
                else
                {
                    _graceCountdown = -1;
                    _statusText = _dcDimActive
                        ? ("Dimmed · Sleep <= " + _config.BatteryThresholdPercent + "%")
                        : (shouldKeep
                            ? ("Awake · Sleep <= " + _config.BatteryThresholdPercent + "%")
                            : ("Sleep <= " + _config.BatteryThresholdPercent + "%"));
                    _statusTone = "amber";
                }
            }

            // Execute side-effecting Win32 calls outside _lock
            if (userWokeFromAutoStandby)
            {
                OnSystemResumed("UserInput");
                return;
            }
            if (signalAcWakePulse)
            {
                HardwareControl.SignalUserPresent();
            }
            if (wakeDisplayForAcToDcTakeover)
            {
                CompleteAcToDcScreenOffTakeover();
            }
            if (notifyPreSleep && _notifyPreSleep != null)
            {
                _notifyPreSleep(notifyPct, notifyGrace);
            }
            if (triggerAutoSleepNow)
            {
                bool isModern = PowerEngine.TriggerSleep(_getHwnd(), snap.HasBattery ? snap.Percent : 0, true);
                if (isModern)
                {
                    lock (_lock)
                    {
                        _inAutoModernStandby = true;
                        _sleepStartInputTick = HardwareControl.GetLastInputTick();
                        _cooldownUntil = DateTime.Now.AddSeconds(Math.Max(15, _config.PostWakeCooldownSeconds));
                    }
                }
                else
                {
                    lock (_lock) { _inAutoModernStandby = false; }
                    OnSystemResumed("S3Resume");
                }
            }

            _syncTimers();
        }

        public void Shutdown()
        {
            lock (_lock)
            {
                RestoreHardwareLocked("DaemonShutdown", true);
                ReleasePowerRequestLocked();
            }
        }

        // ==================== INTERNAL HARDWARE HELPERS ====================

        private void EnterDcDimLocked(string reason)
        {
            if (!_dcDimActive)
            {
                if (_savedBrightness < 0)
                {
                    int cur = HardwareControl.GetScreenBrightness();
                    _savedBrightness = (cur >= 0) ? cur : 50;
                }
                if (HardwareControl.SetScreenBrightness(0))
                {
                    _dcDimActive = true;
                    _dimStartInputTick = HardwareControl.GetLastInputTick();
                    AppLogger.Log("Power", string.Format("Battery Background mode — dimmed screen to 0% ({0}, saved {1}%).", reason, _savedBrightness), _config.EnableLogging);
                }
            }
            DimKeyboardBacklightLocked(reason);
        }

        private void DimKeyboardBacklightLocked(string reason)
        {
            if (!_config.AutoDimKeyboardBacklight) return;
            if (!HardwareControl.IsKeyboardBacklightSupported()) return;

            if (_savedKbdLevel < 0)
            {
                int cur = HardwareControl.GetKeyboardBacklightLevel();
                if (cur > 0)
                {
                    _savedKbdLevel = cur;
                    if (HardwareControl.SetKeyboardBacklightLevel(0))
                    {
                        AppLogger.Log("Power", string.Format("Keyboard backlight -> Off ({0}, saved level {1}).", reason, _savedKbdLevel), _config.EnableLogging);
                    }
                }
            }
            else
            {
                // Already saved; ensure it remains off
                HardwareControl.SetKeyboardBacklightLevel(0);
            }
        }

        private void RestoreBrightnessLocked(string reason)
        {
            _dcDimActive = false;
            _acDimHandoffActive = false;
            _suppressDisplayOnRestoreUntil = DateTime.MinValue;
            if (_savedBrightness >= 0)
            {
                int target = _savedBrightness;
                HardwareControl.SetScreenBrightness(target);
                _savedBrightness = -1;
                AppLogger.Log("Power", string.Format("Restored screen brightness to {0}% ({1}).", target, reason), _config.EnableLogging);
            }
        }

        private void RestoreKeyboardBacklightLocked(string reason)
        {
            if (_savedKbdLevel > 0)
            {
                int target = _savedKbdLevel;
                _savedKbdLevel = -1;
                if (HardwareControl.SetKeyboardBacklightLevel(target))
                {
                    AppLogger.Log("Power", string.Format("Restored keyboard backlight to level {0} ({1}).", target, reason), _config.EnableLogging);
                }
            }
        }

        private void RestoreHardwareLocked(string reason, bool includeKeyboard)
        {
            RestoreBrightnessLocked(reason);
            if (includeKeyboard || _savedKbdLevel > 0)
            {
                RestoreKeyboardBacklightLocked(reason);
            }
        }

        private void CompleteAcToDcScreenOffTakeover()
        {
            // Step 1: Fire fast Win32 display/user-present wake FIRST (no slow WMI COM pumping!)
            // so Windows aborts reflexive DC Modern Standby immediately.
            HardwareControl.WakeDisplayOnly();

            // Step 2: Re-verify we are still on battery & eligible for DC 0%-dim, then dim cleanly.
            BatteryTelemetry nowSnap = PowerEngine.GetBatteryTelemetry(_config.BatteryThresholdPercent);
            lock (_lock)
            {
                if (_dcDimEligible && nowSnap.IsUnplugged && !_inAutoModernStandby)
                {
                    EnterDcDimLocked("ACDroppedWhileScreenOff");
                    _dimStartInputTick = HardwareControl.GetLastInputTick();
                    _statusText = "Dimmed · Sleep <= " + _config.BatteryThresholdPercent + "%";
                }
            }
        }

        private void ArmAcWakeStabilizationLocked(DateTime now)
        {
            _acWakeStabilizeUntil = now.AddSeconds(10);
            if (_acWakeFallbackAt == DateTime.MinValue)
            {
                _acWakeFallbackAt = now.AddSeconds(4);
            }
            AppLogger.Log("Monitor", "AC restored during Auto-Sleep — stabilizing Display wake (10s) and awaiting WakeOnAC handoff.", _config.EnableLogging);
        }

        private void ReleasePowerRequestLocked()
        {
            if (_keepAwakeActive)
            {
                PowerEngine.SetKeepAwake(false, "Display");
                _keepAwakeActive = false;
                _keepAwakeAppliedMode = string.Empty;
            }
        }

        private void RecordHistorySampleLocked(BatteryTelemetry tel)
        {
            if (tel != null && tel.HasBattery && ((DateTime.Now - _lastHistorySample).TotalSeconds >= 15 || _batteryHistory.Count == 0))
            {
                _lastHistorySample = DateTime.Now;
                _batteryHistory.Add(tel.ExactPercent);
                while (_batteryHistory.Count > 60) _batteryHistory.RemoveAt(0);
            }
        }
    }
}
