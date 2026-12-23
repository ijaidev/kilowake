# PowerGuard v3.0 — Windows 11 Liquid Glass Power Command Center

A lightweight, native, event-driven Windows 11 WPF desktop app (~140 KB single executable, zero external dependencies, **0% idle CPU in tray**) that unifies automatic low-battery **Modern Standby Sleep**, automatic **Wake-on-AC**, **Windows Power Policies** (lid, power button, display/sleep/hibernate timeouts, power modes, wakeup lock), **kernel battery IOCTL diagnostics**, and **power outage history** in a sleek **Liquid Glass (Acrylic / Mica)** interface.

## Highlights
- **Liquid Glass Windows 11 UI** — Native DWM Acrylic Blur (`DWMWA_SYSTEMBACKDROP_TYPE`), live theme switcher (`Acrylic | Mica | Solid`), specular frosted glass cards, geometric hex-shield crest logo, animated circular battery ring gauge, smooth page-transition motion, and embedded `PerMonitorV2` DPI manifest.
- **Zero-Polling Event Engine** — Kernel `WM_POWERBROADCAST` push notifications (`RegisterPowerSettingNotification` + `RegisterSuspendResumeNotification`), named `PowerCreateRequest` / `PowerSetRequest` keep-awake engine, native `Schedule.Service` COM Task Scheduler management, and `EmptyWorkingSet` RAM trimming when minimized to tray.
- **Complete Windows Power Control Hub** — 5 minimalist sidebar sections (`Overview`, `Automation`, `Power Controls`, `Battery & Health`, `History`):
  - **Overview** — Animated circular battery gauge, real-time Wh / Voltage / Watts / Health / ETA-to-sleep, 1-click Windows 11 Power Mode (`Efficiency | Balanced | Performance`), 2×2 quick toggles, and quick power actions (`Sleep Now`, `Snooze`, `Lock PC`, `Screen Off`, `Battery Report`).
  - **Automation** — Auto-Sleep threshold (`5%–95%`), flicker grace delay, post-wake cooldown, pre-sleep warning alerts, Auto-Wake on AC (`Kernel-Power` Event 105), Keep-Awake mode (`Screen + CPU` vs `Background`), and optional Post-Wake Command Hook.
  - **Power Controls** — Separate **On Battery (DC)** & **Plugged In (AC)** controls for Lid Close Action, Power Button Action, Display Timeout, Idle Sleep Timeout, Battery Hibernate Timeout, AC Unattended Sleep Timeout, Critical Battery Safety Level, Wakeup Password Lock (`CONSOLELOCK` + Modern Standby `DelayLockInterval`), and Login Startup.
  - **Battery & Health** — Direct kernel `IOCTL_BATTERY_QUERY_INFORMATION` probe (Design vs. Full Charge Capacity, Battery Health %, Wear %, Chemistry, Live Voltage, Cycle Count), 6-point Wake-on-AC readiness checks, 1-click **Optimize All**, safe **Test Sleep (3s)**, and Windows HTML Battery Report generator.
  - **History** — Persisted Outage & Backup KPIs, live vector Battery Trend Sparkline with threshold line, and filterable event log (`All | Outages | Power | Config`).

## Build & Install (Windows)
No external SDKs required — compiles with Windows' built-in .NET Framework 4.x C# compiler:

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
