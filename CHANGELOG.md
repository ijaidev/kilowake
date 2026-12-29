# Changelog

All notable changes to **KiloWake** are documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

## [0.2.4] - 2026-12-29

### Fixed
- **Prevented 5-Minute DC Cutoff After AC→DC Idle-Window Race:** Fixed an edge case where unplugging AC while idle between Windows' DC Display Off (`3m`) and AC Display Off (`5m`) let Windows drop the display off milliseconds after switching to battery — triggering Windows' 5-minute DC Modern Standby cutoff and dropping Wi-Fi. KiloWake now resets Windows' DC idle timer immediately on AC→DC transitions (`SignalUserPresent`) and automatically rescues the display back into `0%` dim if Windows turns the panel off within the 5-second transition window (while still respecting manual Display Off).
- **Auto-Resume AC Keep Awake After Lid-Closed Battery Outage:** Fixed an issue where a laptop running with the lid closed on AC (`Lid Close = Do Nothing`) that was forced into DC Modern Standby by a power outage stayed asleep even *after* AC returned because KiloWake misclassified the forced DC suspend as a manual sleep. KiloWake now tracks lid-closed DC-forced suspends separately and automatically re-engages `Keep Awake on AC` the moment power returns.

## [0.2.3] - 2026-12-29

### Fixed
- **Prevented Accidental Sleep on AC Power Loss While Display Is Off:** Fixed a race where losing AC power while already in AC Background mode (display off) allowed Windows' immediate `PBT_APMSUSPEND` to arrive either ahead of `GUID_ACDC_POWER_SOURCE` or mid-WMI brightness dimming and release `Keep Awake on Battery`. KiloWake now arms a 5-second AC→DC takeover guard, preempts reflexive DC suspend directly in `OnSuspendBroadcast()` when battery is above threshold, fires `WakeDisplayOnly()` before WMI brightness dimming, and then seamlessly enters `0%` battery dim.
- **Preserved Auto-Sleep Marker Across 1-Second AC Power Flickers:** Fixed an edge case where a brief 1-second AC flicker while asleep (`AC/DC Display Burst Suppressed`) cleared `_inAutoModernStandby` and allowed the subsequent `PBT_APMSUSPEND` to delete `last-auto-sleep.txt`, preventing automatic wake when real AC power returned minutes later. KiloWake now stays in Auto-Sleep if AC drops before display wake completes and refuses to delete the sleep marker on dark standby suspends with zero user input.
- **Strict Threshold Floor for Keep Awake on Battery:** Prevented `Keep Awake on Battery` from engaging while battery is at or below your Auto-Sleep threshold during post-wake cooldown (unless Auto-Sleep is snoozed or paused).

## [0.2.2] - 2026-12-25

### Fixed
- **Preserved Auto-Sleep Marker Across Dark Modern Standby Maintenance Wakes:** Fixed a bug where silent Windows Modern Standby maintenance wakes on battery (such as `Austerity Battery Drain Budget Exceeded`, NIC compliance, or background timer wakes while the display stays OFF with zero user input) triggered `PBT_APMRESUMEAUTOMATIC` and caused KiloWake to prematurely record a false manual resume and delete `last-auto-sleep.txt` — preventing automatic wake when AC power later returned.
- **AC/DC Display Burst Survival & Dual-Redundant Auto-Wake:** Added kernel `SetThreadExecutionState(ES_DISPLAY_REQUIRED | ES_SYSTEM_REQUIRED)` user-present signaling, extended `WakeOnAC` display hold past Windows' 5-second `AC/DC Display Burst` window (`6.5s` minimum with mid-burst re-pulse), added a `10s` AC wake-stabilization hold in `PowerArbitrator` plus a `4s` built-in daemon fallback wake (backed by cross-process mutex-protected `TryConsumeSleepMarker`) so AC recovery succeeds even if the Windows Task Scheduler trigger is delayed or disabled.
- **Cleaner Resume & Suspend Diagnostics:** Deduplicated paired `PBT_APMRESUMEAUTOMATIC` / `PBT_APMRESUMESUSPEND` broadcasts in `kilowake.log` and added explicit logging when `PBT_APMSUSPEND` releases a held Keep Awake request.

## [0.2.1] - 2026-12-24

### Fixed
- **DC-Dimmed → AC Handoff Accidental Sleep on Modern Standby:** Fixed a bug where restoring AC power while dimmed in Battery Background mode sent `SC_MONITORPOWER` (`MONITOR_OFF`), which Windows 11 Modern Standby interprets as `SleepButton` and follows with `PBT_APMSUSPEND` — putting the laptop into full sleep and causing `Only Wake After Auto-Sleep` to skip future AC wakeups. KiloWake now switches cleanly to AC `ExecutionRequired` while holding `0%` brightness until Windows' own natural AC Display Off idle timeout powers off the panel (with instant `250 ms` restore on user input or display wake).
- **AC Screen-Off → Battery Takeover Brightness Preservation:** Prevented `GUID_CONSOLE_DISPLAY_STATE` from prematurely un-dimming the panel during KiloWake's own AC screen-off → DC `0%`-dim takeover, and moved `WakeDisplayOnly()` outside the state lock.
- **Auto-Sleep Marker Race Hardening:** Armed Modern Standby auto-sleep state before invoking `TriggerSleep` so synchronous `WM_POWERBROADCAST` events can never prematurely clear `last-auto-sleep.txt`.

## [0.2.0] - 2026-12-24

### Added
- **Keep Awake on Battery with Minimum-Power Auto-Dim & Zero-Flash AC↔DC Handoff:** Added **Also Keep Awake on Battery** under **Automation → Wake & Continuity → Keep Awake on AC**. In **Screen + CPU** mode it keeps the screen awake normally; in **Background** mode on battery it prevents Modern Standby sleep by keeping the display active and dimming brightness to `0%` after Windows' **On Battery → Display Off** timeout, seamlessly handing off between DC `0%`-dim and AC true hardware screen-off as power switches — while always giving top priority to low-battery Auto-Sleep (`≤ 30%`) and the hardware critical-battery floor.
- **Auto-Off Keyboard Backlight (Windows HID LampArray + Pluggable OEM Fallback):** Uses standard Windows 11 HID Lighting & Illumination (`LampArray`, Usage Page `0x59`) first, with cleanly isolated pluggable OEM ACPI fallback (`IKeyboardBacklightProvider`), automatically turning off keyboard backlight on display-off or battery dim and restoring your exact previous level on wake/input (gracefully hidden on unsupported devices).
- **Loading States for Slow Actions:** Added spinning `Opening...` / `Optimizing...` loading states and instant toast feedback on the **Report / HTML Report** and **Optimize All** buttons while Windows generates the battery report.

### Changed
- **Modular Daemon Architecture & Strict Priority Engine:** Extracted `HardwareControl.cs` (brightness, keyboard backlight delegation, display power, wrap-safe idle timing), `KeyboardBacklight.cs` (HID LampArray + pluggable OEM providers), and `PowerArbitrator.cs` (explicit `P0–P6` priority ladder & AC↔DC transition engine), slimmed `DaemonCore.cs` into a thin coordinator, and centralized shared UI tooltip copy in `ui/src/constants.ts`.
- **Manual Sleep Stays Asleep on AC (Default ON):** Made `Only Wake After Auto-Sleep` enabled by default under **Automation → Wake & Continuity** and fixed manual sleep paths (`Sleep Now`, UI `Sleep`, Start Menu / Lid / Power button via `PBT_APMSUSPEND`) plus `KeepAwakeOnAC` so plugging in AC power while manually asleep never wakes the display unless you explicitly turn that toggle off.
- **Unified Brand Icon Everywhere:** Windows system tray (`NotifyIcon`), taskbar, Start Menu, Desktop shortcut, installer, and app UI now all share the exact same curved KiloWake shield + lightning icon (including native 20×20 / 24×24 DPI sizes for crisp tray rendering).
- **Dark Liquid Glass System Tray Menu:** Replaced the default WinForms context menu with a custom Windows 11 DWM rounded dark glass menu (opened on both single left-click and right-click) featuring a seamless full-bleed live battery/status header, monochrome vector icons, symmetrical hover pills, quick Sleep & Display Off actions, and themed submenus.

## [0.1.0] - 2026-12-23

### Added
- **2-Process Lightweight Windows Power Architecture:**
  - **Headless Native Daemon (`KiloWake.Daemon.exe`):** Pure Win32/C# tray background service (~5 MB idle RAM, 0% idle CPU) driven by kernel `WM_POWERBROADCAST` events, `CallNtPowerInformation`, `IOCTL_BATTERY_QUERY_INFORMATION`, and `PowerCreateRequest` with an authenticated local loopback JSON API.
  - **Native WebView2 Liquid Glass Host (`KiloWake.exe`):** Frameless Windows 11 DWM Acrylic/Mica/Solid window running a React 19 + Tailwind CSS v4 + Motion UI that exits completely on close (0 MB UI RAM in background).
- **Low-Battery Auto-Sleep & Seamless AC Auto-Wake:**
  - Automatically enters true Modern Standby (S0) when unplugged at or below your configurable battery threshold, with flicker grace delay, post-wake cooldown, snooze, and pre-sleep tray alert.
  - Automatically wakes on AC power reconnect via Windows Kernel-Power Event 105 (`WakeToRun`) with non-coalescing `SendInput` wake, optional network-ready post-wake command hook, and optional hands-free auto-unlock (`CONSOLELOCK` + Modern Standby `DelayLockInterval`).
- **Complete Windows Power Controls & Battery Health Diagnostics:**
  - Windows 11 Power Mode selector (`PowerGetActualOverlayScheme` / `PowerSetActiveOverlayScheme` supporting Efficiency, Balanced, and Performance cleanly per power source).
  - Full Windows policy controls (Lid Close, Power Button, Display Off, Idle Sleep, Battery Hibernate, AC Unattended Sleep, Critical Battery Safety, Wakeup Lock, Login Startup) plus live battery hardware wear/capacity/voltage diagnostics and outage history timeline with interactive battery sparkline.
  - Portal-rendered Liquid Glass hover tooltips (`Tooltip` & `InfoTip`) explaining every control without cluttering the minimal UI.
- **Modern Windows Installer & Automated Release Pipeline:**
  - Single-file dark Windows 11 setup wizard (`KiloWake-Setup-v0.1.0.exe`), native uninstaller (`Uninstall.exe`), Start Menu & Desktop shortcuts, Windows Installed Apps registration, and upgrade-safe user data in `%LocalAppData%\KiloWake` (with `portable.flag` support).
  - Automated changelog-driven GitHub tagging, Windows installer builds, and GitHub Releases via `.github/workflows/release.yml` and `scripts/release.ps1`.
