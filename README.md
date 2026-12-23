# PowerGuard — Native WebView2 Liquid Glass Power Command Center

A lightweight **2-process Windows 11 Power & Battery Automation Suite**:
1. **`PowerGuard.Daemon.exe`** *(~104 KB binary, ~5 MB idle tray RAM, **0% idle CPU**)* — Headless native Win32/C# daemon driven by kernel `WM_POWERBROADCAST` events, `PowerCreateRequest`, `IOCTL_BATTERY_QUERY_INFORMATION`, `CallNtPowerInformation`, `PowerGetActualOverlayScheme`, and Task Scheduler COM.
2. **`PowerGuard.exe`** *(Native WebView2 Liquid Glass host + React 19 + TypeScript + Tailwind CSS v4 + Motion 15 + Lucide)* — Reuses Windows 11's built-in Edge WebView2 (**~584 KB single-file installer** instead of Electron's ~200 MB) and **exits completely when closed (0 MB UI RAM in background)**.

## Install (Recommended)
Download **`PowerGuard-Setup-vX.Y.Z.exe`** from [GitHub Releases](https://github.com/ijaidev/powerguard/releases) and run it:
- Installs per-user to `%LocalAppData%\Programs\PowerGuard` (no admin required).
- Creates Start Menu & Desktop shortcuts and registers in **Windows Settings → Apps → Installed apps** with a clean one-click uninstaller.
- Preserves settings, logs, and outage history in `%LocalAppData%\PowerGuard` across updates.
- Supports silent install/uninstall: `PowerGuard-Setup-vX.Y.Z.exe --silent` / `Uninstall.exe --silent`.

## Build from Source (Windows 11)
```powershell
# Builds UI, Daemon, WebView2 Host, Uninstall.exe, dist\PowerGuard-Setup-v<ver>.exe, and portable ZIP
powershell -ExecutionPolicy Bypass -File .\build.ps1
```

## Automated Releases (Changelog-Driven)
Releases are driven automatically by [`CHANGELOG.md`](./CHANGELOG.md):
1. Add upcoming changes under `## [Unreleased]`.
2. Move them into a new top SemVer section (`## [X.Y.Z] - YYYY-MM-DD`) — or run:
   ```powershell
   .\scripts\release.ps1 -PromoteVersion 0.2.0
   ```
3. Push to `main`. GitHub Actions (`.github/workflows/release.yml`) automatically:
   - Validates SemVer format, non-empty release notes, strict monotonicity (`new > latest tag`), and tag/release uniqueness.
   - Cleanly skips if only `[Unreleased]` changed.
   - Builds `PowerGuard-Setup-vX.Y.Z.exe`, `PowerGuard-Portable-vX.Y.Z.zip`, and `SHA256SUMS.txt` on `windows-latest`.
   - Creates annotated tag `vX.Y.Z` and publishes the GitHub Release with all assets attached.

You can also validate or run a release locally:
```powershell
.\scripts\release.ps1 -DryRun   # Validate CHANGELOG.md against GitHub tags without releasing
.\scripts\release.ps1           # Build, tag, and publish release locally via gh CLI
```
