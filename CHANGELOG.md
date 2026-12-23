# Changelog

All notable changes to **PowerGuard** are documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

<!--
Add upcoming changes here under Added / Changed / Fixed / Removed.
To ship a new release, move items from [Unreleased] into a new top heading:

  ## [X.Y.Z] - YYYY-MM-DD

Pushing that commit to `main` automatically validates SemVer & tag uniqueness,
creates tag `vX.Y.Z`, builds `PowerGuard-Setup-vX.Y.Z.exe` + portable ZIP,
and publishes the GitHub Release.
-->

## [4.2.0] - 2026-12-23

### Added
- **Modern Windows Installer (`PowerGuard-Setup.exe`) & Native Uninstaller (`Uninstall.exe`):**
  - Single-file dark Windows 11 setup wizard installing cleanly to `%LocalAppData%\Programs\PowerGuard` (no administrator rights required).
  - Start Menu & Desktop shortcuts with multi-resolution custom PowerGuard shield icon.
  - Full integration with **Windows Settings → Apps → Installed apps** (version metadata, icon, silent & interactive uninstall).
  - Upgrade-safe user data in `%LocalAppData%\PowerGuard` (`config.json`, `sessions.json`, `powerguard.log`, WebView2 cache) with automatic one-time migration from portable installs and `portable.flag` support.
- **Liquid Glass Tooltip System:** Portal-rendered frosted glass hover tooltips (`Tooltip` & `InfoTip`) with edge-aware auto-flipping and spring motion across Overview, Automation, Power Controls, Battery & Health, and History.
- **Automated Changelog-Driven Release Pipeline:** `CHANGELOG.md` parser with strict SemVer & tag-uniqueness checks, local `scripts/release.ps1` helper (`-PromoteVersion`, `-DryRun`), and GitHub Actions CI workflow (`.github/workflows/release.yml`) that automatically tags, builds the Windows installer, and publishes GitHub Releases.

### Fixed
- **Windows 11 Power Mode selector:** Switched from `PowerGetEffectiveOverlayScheme` to `PowerGetActualOverlayScheme` so choosing Efficiency, Balanced, or Performance persists cleanly on Windows 11 24H2 and ASUS laptops instead of jumping back to Efficiency.
- **History card overflow & horizontal scroll jumps:** Constrained the History activity timeline inside its rounded glass card with vertical-only scrolling (`overflow-x-hidden`, `overscroll-x-none`, `touch-pan-y`) and fixed the Motion `layoutId` active tab pill jumping outside the filter bar on tab switches.

## [4.1.0] - 2026-12-23

### Added
- Complete UI craft overhaul: spacious minimalist layout, squishy spring toggle switches, macOS Control Center-style liquid glass drag slider, cursor-following specular spotlight cards, and interactive hoverable battery trend sparkline.
- Two-process split architecture: ultra-lightweight headless Win32 daemon (`PowerGuard.Daemon.exe`, ~5 MB idle RAM, 0% idle CPU, 8 ms cached loopback API) + native WebView2 Liquid Glass host (`PowerGuard.exe`, exits cleanly to 0 MB UI RAM on close).
- Full Windows Power Controls panel (Lid Close, Power Button, Display Off, Idle Sleep, Battery Hibernate, AC Unattended Sleep, Critical Battery Safety, Wakeup Lock via `CONSOLELOCK` + `DelayLockInterval`, Startup Task) and Battery & Health diagnostics via native `IOCTL_BATTERY_QUERY_INFORMATION`.
- True Modern Standby (S0) sleep & non-coalescing `SendInput` wake-on-AC via Windows Kernel-Power Event 105.
