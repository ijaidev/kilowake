# PowerGuard v4.0 — Native WebView2 Liquid Glass Power Command Center

A clean **2-process Windows 11 Power Command Center**:
1. **`PowerGuard.Daemon.exe`** *(~75 KB binary, ~10 MB background RAM, **0% idle CPU**)* — Headless native Win32/C# daemon that stays in the system tray 24/7, driven by kernel `WM_POWERBROADCAST` events, `PowerCreateRequest`, `IOCTL_BATTERY_QUERY_INFORMATION`, `CallNtPowerInformation`, and Task Scheduler COM.
2. **`PowerGuard.exe`** *(Native WebView2 Liquid Glass host + React 19 + TypeScript + Tailwind CSS v4 + Motion 15 + Lucide)* — Reuses Windows 11's built-in Edge WebView2 (~2–3 MB total footprint instead of Electron's ~200 MB) and **exits completely when closed (0 MB UI RAM in background)**.

## Tech Stack (Latest)
- **Frontend (`ui/`):** React 19, TypeScript, Vite 8, Tailwind CSS v4 (`@tailwindcss/vite`, CSS-first `@theme`), Motion (`motion/react` v15), Lucide React.
- **Native UI Host (`host/`):** Frameless Windows 11 DWM Acrylic/Mica host (`DWMWA_SYSTEMBACKDROP_TYPE`, `DWMWA_WINDOW_CORNER_PREFERENCE`) + transparent `Microsoft.Web.WebView2` (`SetVirtualHostNameToFolderMapping`).
- **Headless Daemon (`daemon/`):** Pure Win32/C# zero-polling power engine + authenticated loopback HTTP JSON API (`127.0.0.1` + per-session token).

## Build & Install (Windows 11)
```powershell
# 1. Build React UI + PowerGuard.Daemon.exe + PowerGuard.exe
powershell -ExecutionPolicy Bypass -File .\build.ps1

# 2. Register Scheduled Tasks (headless daemon at login + Event 105 Wake-on-AC)
powershell -ExecutionPolicy Bypass -File .\install-tasks.ps1

# 3. Launch PowerGuard
.\PowerGuard.exe
```

## Uninstall
```powershell
powershell -ExecutionPolicy Bypass -File .\uninstall-tasks.ps1
```
