using System;
using System.Collections.Generic;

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
            }
            PowerEngine.TriggerSleep(_getHwnd(), snap.Percent, false);
            _syncTimers();
        }

        public void TurnDisplayOffManual()
        {
            lock (_lock) { DimKeyboardBacklightLocked("ManualDisplayOff"); }
            HardwareControl.TurnScreenOff(_getHwnd());
        }

        // ==================== KERNEL POWER EVENTS ====================

        public void OnSuspendBroadcast()
        {
            lock (_lock)
            {
                RestoreBrightnessLocked("SystemSuspend");
                if (!_inAutoModernStandby)
                {
                    // P1: Manual sleep clears stale auto-sleep marker and releases KeepAwake
                    SleepSessionStore.ClearSleepMarker();
                    ReleasePowerRequestLocked();
                }
            }
            _syncTimers();
        }

        public void OnDisplayStateChanged(int newState)
        {
            bool triggerResume = false;
            bool triggerEval = false;
            bool syncNeeded = false;
            lock (_lock)
            {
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
                }
                else if (prev == 0 && newState != 0)
                {
                    if (DateTime.Now < _suppressDisplayOnRestoreUntil)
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

            if (triggerResume) OnSystemResumed("DisplayWake");
            else if (triggerEval) Evaluate(true);
            else if (syncNeeded) _syncTimers();
        }

        public void OnLidStateChanged(bool open) { lock (_lock) { _lidOpen = open; } }
        public void OnEnergySaverChanged(bool on) { lock (_lock) { _energySaverOn = on; } }

        public void OnSystemResumed(string source)
        {
            BatteryTelemetry after = PowerEngine.GetBatteryTelemetry(_config.BatteryThresholdPercent);
            lock (_lock)
            {
                bool wasAuto = _inAutoModernStandby;
                _inAutoModernStandby = false;
                _cooldownUntil = DateTime.Now.AddSeconds(Math.Max(15, _config.PostWakeCooldownSeconds));

                if (_displayState != 0)
                {
                    RestoreHardwareLocked("SystemResume", false);
                }

                DateTime st; int sp;
                if (wasAuto && !after.IsOnAC && SleepSessionStore.TryReadSleepMarker(out st, out sp))
                {
                    SleepSessionStore.RecordCompletedSession(st, sp >= 0 ? sp : after.Percent, DateTime.Now, after.Percent, false);
                    SleepSessionStore.ClearSleepMarker();
                }
                AppLogger.Log("Monitor", string.Format("Resumed ({0}) — IsOnAC={1}, Battery={2}%.", source, after.IsOnAC, after.Percent), _config.EnableLogging);
            }
            Evaluate(true);
        }

        // ==================== TIMER TICKS ====================

        public void OnCountdownTick()
        {
            bool runTestSleep = false;
            lock (_lock)
            {
                if (_testSleepCountdown > 0)
                {
                    _testSleepCountdown--;
                    if (_testSleepCountdown > 0) return;
                    _testSleepCountdown = -1;
                    runTestSleep = true;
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
            bool userWokeFromAutoStandby = false;

            lock (_lock)
            {
                RecordHistorySampleLocked(snap);

                int pct = snap.HasBattery ? snap.Percent : 100;
                _lastBatteryPct = pct;
                bool isSnoozed = (DateTime.Now < _snoozeUntil);
                bool inCooldown = (DateTime.Now < _cooldownUntil);

                bool powerSourceChanged = _hasEvaluatedOnce && (snap.IsOnAC != _lastKnownOnAc);
                bool transitionedAcToDc = powerSourceChanged && !snap.IsOnAC;
                bool transitionedDcToAc = powerSourceChanged && snap.IsOnAC;
                _lastKnownOnAc = snap.IsOnAC;
                _hasEvaluatedOnce = true;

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
                bool sleepingManually = (_displayState == 0) && !_inAutoModernStandby && !_keepAwakeActive;
                bool suppressAcForManualSleep = snap.IsOnAC && sleepingManually && _config.OnlyWakeIfSleptByScript;
                bool suppressDcForManualSleep = snap.IsUnplugged && sleepingManually;

                // ---- P4 & P5: AC vs DC Keep-Awake Arbitration ----
                bool keepOnAc = snap.IsOnAC && _config.KeepAwakeOnAC && !suppressAcForManualSleep;
                bool keepOnDc = snap.IsUnplugged
                    && _config.KeepAwakeOnAC
                    && _config.KeepAwakeOnBattery
                    && !belowSafetyFloor
                    && !autoSleepWantsToAct
                    && _graceCountdown < 0
                    && !_inAutoModernStandby
                    && !suppressDcForManualSleep;

                bool shouldKeep = keepOnAc || keepOnDc;
                bool wantDcDim = keepOnDc && (_config.KeepAwakeMode == "Execution");
                bool wasDcDimmed = _dcDimActive;
                bool wasScreenOffAcBg = (_displayState == 0) && _keepAwakeActive && (_keepAwakeAppliedMode == "Execution");

                _dcDimEligible = wantDcDim;
                string effectiveReqMode = wantDcDim ? "Display (Dim)" : _config.KeepAwakeMode;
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
                    if (transitionedAcToDc && wantDcDim && wasScreenOffAcBg)
                    {
                        // Immediately transition from AC screen-off straight into DC 0%-dimmed + keyboard off
                        // BEFORE Windows can enter Disconnected Modern Standby sleep!
                        EnterDcDimLocked("ACDroppedWhileScreenOff");
                        _suppressDisplayOnRestoreUntil = DateTime.Now.AddSeconds(3);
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
                    _statusText = shouldKeep
                        ? (_config.KeepAwakeMode == "Execution" ? "Background Active" : "Keeping Awake")
                        : "Monitoring";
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
            if (wakeDisplayForAcToDcTakeover)
            {
                HardwareControl.WakeDisplayOnly();
                lock (_lock) { _dimStartInputTick = HardwareControl.GetLastInputTick(); }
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
