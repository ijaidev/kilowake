<#
.SYNOPSIS
    Builds PowerGuard:
      1) Auto-fetches Microsoft.Web.WebView2 DLLs if missing (CI-friendly)
      2) Generates multi-resolution brand icon (assets\PowerGuard.ico)
      3) Builds React 19 + Tailwind CSS v4 + Motion UI -> web/
      4) Compiles version-stamped PowerGuard.Daemon.exe, PowerGuard.exe, and Uninstall.exe
      5) Packages single-file installer (dist\PowerGuard-Setup-v<ver>.exe), portable ZIP, and SHA256SUMS.txt
#>

[CmdletBinding()]
param(
    [string]$Version,
    [switch]$SkipUiBuild,
    [switch]$SkipInstaller
)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.IO.Compression.FileSystem

$RootDir      = Split-Path -Parent $MyInvocation.MyCommand.Path
$UiDir        = Join-Path $RootDir 'ui'
$LibDir       = Join-Path $RootDir 'lib\webview2'
$DistDir      = Join-Path $RootDir 'dist'
$IconPath     = Join-Path $RootDir 'assets\PowerGuard.ico'
$Manifest     = Join-Path $RootDir 'daemon\app.manifest'
$DaemonExe    = Join-Path $RootDir 'PowerGuard.Daemon.exe'
$HostExe      = Join-Path $RootDir 'PowerGuard.exe'
$UninstallExe = Join-Path $RootDir 'Uninstall.exe'
$FwDir        = Join-Path $env:SystemRoot 'Microsoft.NET\Framework64\v4.0.30319'
$CscExe       = Join-Path $FwDir 'csc.exe'
$WebView2Ver  = '1.0.4402.50'

if (-not (Test-Path -LiteralPath $CscExe)) { throw "C# compiler not found at $CscExe" }

# Resolve version from parameter or latest released heading in CHANGELOG.md
if (-not $Version) {
    $changelogPath = Join-Path $RootDir 'CHANGELOG.md'
    if (Test-Path -LiteralPath $changelogPath) {
        $m = [regex]::Match((Get-Content -LiteralPath $changelogPath -Raw), '(?m)^## \[(\d+\.\d+\.\d+)\]')
        if ($m.Success) { $Version = $m.Groups[1].Value }
    }
    if (-not $Version) { $Version = '0.1.0' }
}
$Version = $Version.Trim().TrimStart('v')
if ($Version -notmatch '^\d+\.\d+\.\d+$') {
    throw "Invalid SemVer version '$Version'. Expected MAJOR.MINOR.PATCH (e.g. 4.2.0)."
}

Write-Host "Building PowerGuard v$Version..." -ForegroundColor White

# 0a. Auto-fetch WebView2 assemblies from NuGet when absent (e.g. clean clone / GitHub Actions)
$coreDll = Join-Path $LibDir 'Microsoft.Web.WebView2.Core.dll'
$wfDll   = Join-Path $LibDir 'Microsoft.Web.WebView2.WinForms.dll'
$ldrDll  = Join-Path $LibDir 'WebView2Loader.dll'
if (-not ((Test-Path -LiteralPath $coreDll) -and (Test-Path -LiteralPath $wfDll) -and (Test-Path -LiteralPath $ldrDll))) {
    Write-Host "0/5 Fetching Microsoft.Web.WebView2 $WebView2Ver from NuGet..." -ForegroundColor Cyan
    New-Item -ItemType Directory -Path $LibDir -Force | Out-Null
    $nupkgPath = Join-Path $env:TEMP "webview2-$WebView2Ver.nupkg"
    $extractDir = Join-Path $env:TEMP "webview2-$WebView2Ver-extract"
    try {
        [Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
        $url = "https://api.nuget.org/v3-flatcontainer/microsoft.web.webview2/$WebView2Ver/microsoft.web.webview2.$WebView2Ver.nupkg"
        Invoke-WebRequest -Uri $url -OutFile $nupkgPath -UseBasicParsing
        if (Test-Path -LiteralPath $extractDir) { Remove-Item -LiteralPath $extractDir -Recurse -Force }
        [System.IO.Compression.ZipFile]::ExtractToDirectory($nupkgPath, $extractDir)
        Copy-Item (Join-Path $extractDir 'lib\net462\Microsoft.Web.WebView2.Core.dll') $coreDll -Force
        Copy-Item (Join-Path $extractDir 'lib\net462\Microsoft.Web.WebView2.WinForms.dll') $wfDll -Force
        Copy-Item (Join-Path $extractDir 'runtimes\win-x64\native\WebView2Loader.dll') $ldrDll -Force
    } finally {
        if (Test-Path -LiteralPath $nupkgPath) { Remove-Item -LiteralPath $nupkgPath -Force -ErrorAction SilentlyContinue }
        if (Test-Path -LiteralPath $extractDir) { Remove-Item -LiteralPath $extractDir -Recurse -Force -ErrorAction SilentlyContinue }
    }
}

# 0b. Always regenerate crisp multi-resolution brand icon to stay in sync with BrandLogo.tsx
& (Join-Path $RootDir 'scripts\generate-icon.ps1') -OutputPath $IconPath

# Stop running processes before replacing binaries in the local working folder
Get-Process -Name 'PowerGuard','PowerGuard.Daemon' -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
Start-Sleep -Milliseconds 350

# Temporary AssemblyInfo generator for clean Windows file properties + version metadata
function New-AssemblyInfoCs([string]$Title, [string]$Description) {
    $path = Join-Path $env:TEMP ("pg_asm_" + [Guid]::NewGuid().ToString('N') + '.cs')
    $code = @"
using System.Reflection;
[assembly: AssemblyTitle("$Title")]
[assembly: AssemblyDescription("$Description")]
[assembly: AssemblyCompany("ijaidev")]
[assembly: AssemblyProduct("PowerGuard")]
[assembly: AssemblyVersion("$Version.0")]
[assembly: AssemblyFileVersion("$Version.0")]
[assembly: AssemblyInformationalVersion("$Version")]
"@
    [System.IO.File]::WriteAllText($path, $code, [System.Text.UTF8Encoding]::new($false))
    return $path
}

$tempFiles = @()
try {
    # 1. Build React + Vite + Tailwind v4 + Motion UI
    if (-not $SkipUiBuild) {
        Write-Host '1/5 Building React 19 + Tailwind CSS v4 + Motion UI...' -ForegroundColor Cyan
        Push-Location $UiDir
        try {
            if (-not (Test-Path 'node_modules')) {
                if (Test-Path 'package-lock.json') { npm ci --no-audit --no-fund }
                else { npm install --no-audit --no-fund }
                if ($LASTEXITCODE -ne 0) { throw "npm install failed" }
            }
            npx tsc --noEmit
            if ($LASTEXITCODE -ne 0) { throw "TypeScript check failed" }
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

    # 2. Compile headless PowerGuard.Daemon.exe
    Write-Host '2/5 Compiling headless PowerGuard.Daemon.exe...' -ForegroundColor Cyan
    $asmDaemon = New-AssemblyInfoCs 'PowerGuard Daemon' 'Headless Windows Modern Standby & Battery Automation Daemon'
    $tempFiles += $asmDaemon
    $daemonRefs = @(
        (Join-Path $FwDir 'Microsoft.CSharp.dll'),
        (Join-Path $FwDir 'System.Management.dll'),
        (Join-Path $FwDir 'System.Windows.Forms.dll'),
        (Join-Path $FwDir 'System.Drawing.dll'),
        (Join-Path $FwDir 'System.Runtime.Serialization.dll'),
        (Join-Path $FwDir 'System.Xml.dll')
    )
    $daemonSrc = @(
        $asmDaemon,
        (Join-Path $RootDir 'daemon\src\AppConfig.cs'),
        (Join-Path $RootDir 'daemon\src\KeyboardBacklight.cs'),
        (Join-Path $RootDir 'daemon\src\HardwareControl.cs'),
        (Join-Path $RootDir 'daemon\src\PowerEngine.cs'),
        (Join-Path $RootDir 'daemon\src\PowerArbitrator.cs'),
        (Join-Path $RootDir 'daemon\src\TrayMenu.cs'),
        (Join-Path $RootDir 'daemon\src\DaemonCore.cs'),
        (Join-Path $RootDir 'daemon\src\DaemonProgram.cs')
    )
    $dArgs = @('/nologo', '/target:winexe', '/optimize+', "/win32manifest:$Manifest", "/win32icon:$IconPath", "/out:$DaemonExe")
    foreach ($r in $daemonRefs) { $dArgs += "/reference:$r" }
    foreach ($s in $daemonSrc) { $dArgs += $s }
    & $CscExe @dArgs
    if ($LASTEXITCODE -ne 0) { throw "Daemon compilation failed ($LASTEXITCODE)" }

    # 3. Compile native WebView2 UI host PowerGuard.exe
    Write-Host '3/5 Compiling WebView2 Liquid Glass host PowerGuard.exe...' -ForegroundColor Cyan
    $asmHost = New-AssemblyInfoCs 'PowerGuard' 'Intelligent Windows Power & Battery Automation'
    $tempFiles += $asmHost
    $hostRefs = @(
        (Join-Path $FwDir 'System.Windows.Forms.dll'),
        (Join-Path $FwDir 'System.Drawing.dll'),
        $coreDll,
        $wfDll
    )
    $hostSrc = @(
        $asmHost,
        (Join-Path $RootDir 'host\src\WebViewHostForm.cs'),
        (Join-Path $RootDir 'host\src\HostProgram.cs')
    )
    $hArgs = @('/nologo', '/target:winexe', '/optimize+', "/win32manifest:$Manifest", "/win32icon:$IconPath", "/out:$HostExe")
    foreach ($r in $hostRefs) { $hArgs += "/reference:$r" }
    foreach ($s in $hostSrc) { $hArgs += $s }
    & $CscExe @hArgs
    if ($LASTEXITCODE -ne 0) { throw "Host compilation failed ($LASTEXITCODE)" }

    if (-not $SkipInstaller) {
        # 4. Compile standalone Uninstall.exe
        Write-Host '4/5 Compiling native Uninstall.exe...' -ForegroundColor Cyan
        $asmUninst = New-AssemblyInfoCs 'PowerGuard Uninstaller' 'PowerGuard Windows Uninstaller'
        $tempFiles += $asmUninst
        $setupRefs = @(
            (Join-Path $FwDir 'Microsoft.CSharp.dll'),
            (Join-Path $FwDir 'System.Windows.Forms.dll'),
            (Join-Path $FwDir 'System.Drawing.dll'),
            (Join-Path $FwDir 'System.IO.Compression.dll'),
            (Join-Path $FwDir 'System.IO.Compression.FileSystem.dll')
        )
        $setupSrc = Join-Path $RootDir 'installer\src\SetupProgram.cs'
        $uArgs = @('/nologo', '/target:winexe', '/optimize+', "/win32manifest:$Manifest", "/win32icon:$IconPath", "/out:$UninstallExe")
        foreach ($r in $setupRefs) { $uArgs += "/reference:$r" }
        $uArgs += @($asmUninst, $setupSrc)
        & $CscExe @uArgs
        if ($LASTEXITCODE -ne 0) { throw "Uninstaller compilation failed ($LASTEXITCODE)" }

        # 5. Stage payload & compile single-file PowerGuard-Setup-v<ver>.exe + portable ZIP
        Write-Host "5/5 Packaging PowerGuard-Setup-v$Version.exe & portable bundle..." -ForegroundColor Cyan
        New-Item -ItemType Directory -Path $DistDir -Force | Out-Null

        $stageDir   = Join-Path $env:TEMP ("pg_stage_" + [Guid]::NewGuid().ToString('N'))
        $payloadZip = Join-Path $env:TEMP ("pg_payload_" + [Guid]::NewGuid().ToString('N') + '.zip')
        $tempFiles += $payloadZip
        try {
            New-Item -ItemType Directory -Path $stageDir -Force | Out-Null
            foreach ($f in @('PowerGuard.exe', 'PowerGuard.Daemon.exe', 'Uninstall.exe', 'Microsoft.Web.WebView2.Core.dll', 'Microsoft.Web.WebView2.WinForms.dll', 'WebView2Loader.dll')) {
                Copy-Item (Join-Path $RootDir $f) (Join-Path $stageDir $f) -Force
            }
            Copy-Item (Join-Path $RootDir 'web') (Join-Path $stageDir 'web') -Recurse -Force

            [System.IO.Compression.ZipFile]::CreateFromDirectory($stageDir, $payloadZip, [System.IO.Compression.CompressionLevel]::Optimal, $false)

            # Compile single-file self-extracting installer with embedded payload
            $asmSetup = New-AssemblyInfoCs "PowerGuard v$Version Setup" 'PowerGuard Windows Installer'
            $tempFiles += $asmSetup
            $setupOut = Join-Path $DistDir "PowerGuard-Setup-v$Version.exe"
            $sArgs = @(
                '/nologo', '/target:winexe', '/optimize+',
                "/win32manifest:$Manifest",
                "/win32icon:$IconPath",
                "/resource:$payloadZip,PowerGuard.Payload.zip",
                "/out:$setupOut"
            )
            foreach ($r in $setupRefs) { $sArgs += "/reference:$r" }
            $sArgs += @($asmSetup, $setupSrc)
            & $CscExe @sArgs
            if ($LASTEXITCODE -ne 0) { throw "Installer compilation failed ($LASTEXITCODE)" }

            # Create portable ZIP (with portable.flag so config/logs stay alongside the EXE)
            $portableDir = Join-Path $env:TEMP ("pg_portable_" + [Guid]::NewGuid().ToString('N'))
            $portableZip = Join-Path $DistDir "PowerGuard-Portable-v$Version.zip"
            if (Test-Path -LiteralPath $portableZip) { Remove-Item -LiteralPath $portableZip -Force }
            try {
                Copy-Item $stageDir $portableDir -Recurse -Force
                Remove-Item (Join-Path $portableDir 'Uninstall.exe') -Force -ErrorAction SilentlyContinue
                [System.IO.File]::WriteAllText((Join-Path $portableDir 'portable.flag'), "Portable mode enabled`r`n")
                Copy-Item (Join-Path $RootDir 'install-tasks.ps1') (Join-Path $portableDir 'install-tasks.ps1') -Force
                Copy-Item (Join-Path $RootDir 'uninstall-tasks.ps1') (Join-Path $portableDir 'uninstall-tasks.ps1') -Force
                [System.IO.Compression.ZipFile]::CreateFromDirectory($portableDir, $portableZip, [System.IO.Compression.CompressionLevel]::Optimal, $false)
            } finally {
                if (Test-Path -LiteralPath $portableDir) { Remove-Item -LiteralPath $portableDir -Recurse -Force -ErrorAction SilentlyContinue }
            }

            # Generate SHA256SUMS.txt
            $sumLines = @()
            foreach ($artifact in @($setupOut, $portableZip)) {
                $hash = (Get-FileHash -LiteralPath $artifact -Algorithm SHA256).Hash.ToLowerInvariant()
                $sumLines += "$hash  $(Split-Path -Leaf $artifact)"
            }
            $sumPath = Join-Path $DistDir 'SHA256SUMS.txt'
            [System.IO.File]::WriteAllText($sumPath, ($sumLines -join "`n") + "`n", [System.Text.UTF8Encoding]::new($false))

            $setupKb = [math]::Round((Get-Item -LiteralPath $setupOut).Length / 1KB, 1)
            $portKb  = [math]::Round((Get-Item -LiteralPath $portableZip).Length / 1KB, 1)
            Write-Host ("Packaged dist/: Setup={0:N1} KB | Portable={1:N1} KB" -f $setupKb, $portKb) -ForegroundColor Green
        } finally {
            if (Test-Path -LiteralPath $stageDir) { Remove-Item -LiteralPath $stageDir -Recurse -Force -ErrorAction SilentlyContinue }
        }
    }
} finally {
    foreach ($tf in $tempFiles) {
        if ($tf -and (Test-Path -LiteralPath $tf)) { Remove-Item -LiteralPath $tf -Force -ErrorAction SilentlyContinue }
    }
}

$dInfo = Get-Item -LiteralPath $DaemonExe
$hInfo = Get-Item -LiteralPath $HostExe
$webKb = [math]::Round(((Get-ChildItem (Join-Path $RootDir 'web') -Recurse -File | Measure-Object -Property Length -Sum).Sum / 1KB), 1)
Write-Host ("Build complete (v$Version)! Daemon: {0:N1} KB | WebView2 Host: {1:N1} KB | Web UI bundle: {2:N1} KB" -f ($dInfo.Length/1KB), ($hInfo.Length/1KB), $webKb) -ForegroundColor Green
