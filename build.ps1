<#
.SYNOPSIS
    Builds PowerGuard v4.0:
      1) React 19 + Tailwind CSS v4 + Motion UI -> web/
      2) Headless native PowerGuard.Daemon.exe (~8-12 MB tray RAM, 0% idle CPU)
      3) Native WebView2 Liquid Glass host PowerGuard.exe (exits cleanly on close -> 0 MB UI RAM)
#>

[CmdletBinding()]
param(
    [switch]$SkipUiBuild
)

$ErrorActionPreference = 'Stop'

$RootDir   = Split-Path -Parent $MyInvocation.MyCommand.Path
$UiDir     = Join-Path $RootDir 'ui'
$LibDir    = Join-Path $RootDir 'lib\webview2'
$Manifest  = Join-Path $RootDir 'daemon\app.manifest'
$DaemonExe = Join-Path $RootDir 'PowerGuard.Daemon.exe'
$HostExe   = Join-Path $RootDir 'PowerGuard.exe'
$FwDir     = Join-Path $env:SystemRoot 'Microsoft.NET\Framework64\v4.0.30319'
$CscExe    = Join-Path $FwDir 'csc.exe'

if (-not (Test-Path -LiteralPath $CscExe)) { throw "C# compiler not found at $CscExe" }
if (-not (Test-Path -LiteralPath (Join-Path $LibDir 'Microsoft.Web.WebView2.Core.dll'))) {
    throw "WebView2 DLLs missing in $LibDir"
}

# Stop running processes before replacing binaries
Get-Process -Name 'PowerGuard','PowerGuard.Daemon' -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
Start-Sleep -Milliseconds 400

# 1. Build React + Vite + Tailwind v4 + Motion UI
if (-not $SkipUiBuild) {
    Write-Host '1/3 Building React 19 + Tailwind CSS v4 + Motion UI...' -ForegroundColor Cyan
    Push-Location $UiDir
    try {
        if (-not (Test-Path 'node_modules')) {
            npm install --no-audit --no-fund
            if ($LASTEXITCODE -ne 0) { throw "npm install failed" }
        }
        npm run build
        if ($LASTEXITCODE -ne 0) { throw "Vite UI build failed" }
    } finally {
        Pop-Location
    }
}

# Copy WebView2 assemblies alongside PowerGuard.exe
foreach ($dll in @('Microsoft.Web.WebView2.Core.dll','Microsoft.Web.WebView2.WinForms.dll','WebView2Loader.dll')) {
    Copy-Item (Join-Path $LibDir $dll) (Join-Path $RootDir $dll) -Force
}

# 2. Compile headless PowerGuard.Daemon.exe (NO WPF, NO WebView2!)
Write-Host '2/3 Compiling headless PowerGuard.Daemon.exe...' -ForegroundColor Cyan
$daemonRefs = @(
    (Join-Path $FwDir 'Microsoft.CSharp.dll'),
    (Join-Path $FwDir 'System.Windows.Forms.dll'),
    (Join-Path $FwDir 'System.Drawing.dll'),
    (Join-Path $FwDir 'System.Runtime.Serialization.dll'),
    (Join-Path $FwDir 'System.Xml.dll')
)
$daemonSrc = @(
    (Join-Path $RootDir 'daemon\src\AppConfig.cs'),
    (Join-Path $RootDir 'daemon\src\PowerEngine.cs'),
    (Join-Path $RootDir 'daemon\src\DaemonCore.cs'),
    (Join-Path $RootDir 'daemon\src\DaemonProgram.cs')
)
$dArgs = @('/nologo', '/target:winexe', '/optimize+', "/win32manifest:$Manifest", "/out:$DaemonExe")
foreach ($r in $daemonRefs) { $dArgs += "/reference:$r" }
foreach ($s in $daemonSrc) { $dArgs += $s }
& $CscExe @dArgs
if ($LASTEXITCODE -ne 0) { throw "Daemon compilation failed ($LASTEXITCODE)" }

# 3. Compile native WebView2 UI host PowerGuard.exe
Write-Host '3/3 Compiling WebView2 Liquid Glass host PowerGuard.exe...' -ForegroundColor Cyan
$hostRefs = @(
    (Join-Path $FwDir 'System.Windows.Forms.dll'),
    (Join-Path $FwDir 'System.Drawing.dll'),
    (Join-Path $LibDir 'Microsoft.Web.WebView2.Core.dll'),
    (Join-Path $LibDir 'Microsoft.Web.WebView2.WinForms.dll')
)
$hostSrc = @(
    (Join-Path $RootDir 'host\src\WebViewHostForm.cs'),
    (Join-Path $RootDir 'host\src\HostProgram.cs')
)
$hArgs = @('/nologo', '/target:winexe', '/optimize+', "/win32manifest:$Manifest", "/out:$HostExe")
foreach ($r in $hostRefs) { $hArgs += "/reference:$r" }
foreach ($s in $hostSrc) { $hArgs += $s }
& $CscExe @hArgs
if ($LASTEXITCODE -ne 0) { throw "Host compilation failed ($LASTEXITCODE)" }

$dInfo = Get-Item -LiteralPath $DaemonExe
$hInfo = Get-Item -LiteralPath $HostExe
$webKb = [math]::Round(((Get-ChildItem (Join-Path $RootDir 'web') -Recurse -File | Measure-Object -Property Length -Sum).Sum / 1KB), 1)
Write-Host ("Build complete! Daemon: {0:N1} KB | WebView2 Host: {1:N1} KB | Web UI bundle: {2:N1} KB" -f ($dInfo.Length/1KB), ($hInfo.Length/1KB), $webKb) -ForegroundColor Green
