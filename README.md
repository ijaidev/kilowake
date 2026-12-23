# PowerGuard

A lightweight, native Windows WPF desktop app (~78 KB single executable, zero external dependencies) that automatically puts your laptop to **Sleep** when unplugged at low battery, wakes it automatically when **AC power returns**, and keeps your running programs active while plugged in.

## Features
- **Live Battery Dashboard** — Real-time battery percentage, charging state, color-coded progress bar with live sleep-threshold marker, and a cancelable grace countdown before sleep.
- **Auto-Sleep on Low Battery** — Toggle ON/OFF, drag the **Battery Sleep Threshold** slider (`5%`–`95%`, default `30%`), and pick a **Flicker Grace Delay** (`5s | 10s | 15s | 30s`) to ignore brief power flickers.
- **Auto-Wake When Charger Reconnects** — Manages a Windows Scheduled Task (`BatteryAutoSleep_WakeOnAC`) triggered by `Microsoft-Windows-Kernel-Power` Event ID `105` (`AcOnline = true`) with `WakeToRun` enabled to exit Modern Standby (`S0 Low Power Idle`) and wake the display. Includes an optional **Only Wake After Auto-Sleep** toggle.
- **Keep Awake While Plugged In** — Holds `ES_SYSTEM_REQUIRED | ES_DISPLAY_REQUIRED` while AC power is connected so Modern Standby won't re-pause your running apps after waking; releases immediately on battery.
- **Require Password on Wakeup (UAC)** — Reads Windows' `CONSOLELOCK` setting natively via `powrprof.dll` and lets you toggle it ON/OFF directly from the app.
- **Battery Hibernate Timeout** — One-click segmented control (`Never | 15m | 30m | 1h | 2h`) for `hibernate-timeout-dc`. Setting `Never` keeps the laptop in Modern Standby so AC can wake it after long outages, while Windows' built-in Critical Battery Hibernate stays active as a safety net.
- **System Tray & Auto-Start** — Runs quietly in the system tray (`PowerGuard.exe --tray`) with a dynamic status icon and instant reopen.

## Build & Install (Windows)
No SDKs required — uses Windows' built-in .NET Framework 4.x C# compiler (`csc.exe`):

```powershell
# 1. Compile PowerGuard.exe
powershell -ExecutionPolicy Bypass -File .\build.ps1

# 2. Register Scheduled Tasks (auto-start at login + wake on AC) & apply optimal timings
powershell -ExecutionPolicy Bypass -File .\install-tasks.ps1

# 3. Launch PowerGuard
.\PowerGuard.exe
```

## Uninstall
```powershell
powershell -ExecutionPolicy Bypass -File .\uninstall-tasks.ps1
```
