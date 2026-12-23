# PowerGuard v2.0

A lightweight, native, event-driven Windows 11 WPF desktop app (~95 KB single executable, zero external dependencies) that puts your laptop into **true Modern Standby (`S0 Low Power Idle`)** when unplugged at low battery, automatically wakes it when **AC power returns**, and keeps your running apps active while plugged in.

## Modern Windows 11 APIs Used
- **Zero-Polling Event Engine** — Subscribes to kernel `WM_POWERBROADCAST` push notifications via `RegisterPowerSettingNotification` (`GUID_ACDC_POWER_SOURCE`, `GUID_BATTERY_PERCENTAGE_REMAINING`, `GUID_CONSOLE_DISPLAY_STATE`, `GUID_LIDSWITCH_STATE_CHANGE`, `GUID_POWER_SAVING_STATUS`) and `RegisterSuspendResumeNotification`. **0% idle CPU & zero background timers when in tray.**
- **Kernel Power Requests** — Uses `PowerCreateRequest` / `PowerSetRequest` (`PowerRequestDisplayRequired` or `PowerRequestExecutionRequired`) with named reasons visible in `powercfg /requests`.
- **Kernel Battery Telemetry** — Reads real-time milliwatt-hours (`Wh`), charge/discharge **Watts**, and ETA to sleep threshold in `< 0.1 ms` via `CallNtPowerInformation(SystemBatteryState)`.
- **True Modern Standby Sleep** — Auto-detects `AoAc && !SystemS3` via `GetPwrCapabilities` and enters S0 Modern Standby via `WM_SYSCOMMAND / SC_MONITORPOWER` instead of falling back to un-wakeable S4 Hibernate.
- **Native Task Scheduler COM API** — Manages Scheduled Tasks (`Schedule.Service`) in `< 5 ms` without spawning `schtasks.exe`.
- **Windows 11 DWM & PerMonitorV2 DPI** — Seamless dark titlebar (`DWMWA_CAPTION_COLOR`), rounded corners (`DWMWA_WINDOW_CORNER_PREFERENCE`), subtle border (`DWMWA_BORDER_COLOR`), embedded `PerMonitorV2` manifest, and working-set memory trimming (`EmptyWorkingSet`) when minimized to tray.

## Key Features
- **Controls Tab** — Auto-Sleep toggle & threshold slider (`5%`–`95%`), flicker grace delay (`5s–30s`), Auto-Wake on AC, Keep-Awake Mode (`Screen + CPU` vs `Background`), Require Password on Wakeup (`CONSOLELOCK` + Modern Standby `DelayLockInterval`), Battery Hibernate Timeout, and Login Startup.
- **Health Tab** — Live 6-point Wake-on-AC readiness diagnostics, live hardware telemetry (`Wh`, `Watts`, `Lid`, `Energy Saver`, `RAM`), 1-click **Optimize All**, and a safe **Test Sleep (3s)** trigger.
- **Activity Tab** — Persisted **Outage & Sleep Session Tracker** (count, last outage duration, battery drain), real-time **Battery Trend Sparkline**, and activity log viewer.
- **Smart Snooze & Tray Badge** — Live battery `%` rendered right inside the system tray icon, quick Snooze (`30m / 1h / 2h`), pre-sleep tray warning with click-to-cancel, and optional `PostWakeCommand` hook in `config.json`.

## Build & Install (Windows)
No SDKs required — uses Windows' built-in .NET Framework 4.x C# compiler:

```powershell
# 1. Compile PowerGuard.exe (with embedded PerMonitorV2 manifest)
powershell -ExecutionPolicy Bypass -File .\build.ps1

# 2. Register Scheduled Tasks (auto-start in tray + wake on AC) & apply optimal timings
powershell -ExecutionPolicy Bypass -File .\install-tasks.ps1

# 3. Launch PowerGuard
.\PowerGuard.exe
```

## Uninstall
```powershell
powershell -ExecutionPolicy Bypass -File .\uninstall-tasks.ps1
```
