<#
.SYNOPSIS
    Compiles PowerGuard.exe v3.0 (Liquid Glass Command Center) with PerMonitorV2 DPI manifest.
#>

[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'

$RootDir  = Split-Path -Parent $MyInvocation.MyCommand.Path
$SrcDir   = Join-Path $RootDir 'src'
$OutExe   = Join-Path $RootDir 'PowerGuard.exe'
$Manifest = Join-Path $SrcDir 'app.manifest'
$FwDir    = Join-Path $env:SystemRoot 'Microsoft.NET\Framework64\v4.0.30319'
$CscExe   = Join-Path $FwDir 'csc.exe'

if (-not (Test-Path -LiteralPath $CscExe)) {
    throw "C# compiler not found at $CscExe"
}

Get-Process -Name 'PowerGuard' -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
Start-Sleep -Milliseconds 400

$refs = @(
    (Join-Path $FwDir 'Microsoft.CSharp.dll'),
    (Join-Path $FwDir 'WPF\PresentationFramework.dll'),
    (Join-Path $FwDir 'WPF\PresentationCore.dll'),
    (Join-Path $FwDir 'WPF\WindowsBase.dll'),
    (Join-Path $FwDir 'System.Xaml.dll'),
    (Join-Path $FwDir 'System.Windows.Forms.dll'),
    (Join-Path $FwDir 'System.Drawing.dll'),
    (Join-Path $FwDir 'System.Runtime.Serialization.dll'),
    (Join-Path $FwDir 'System.Xml.dll')
)

$sources = @(
    (Join-Path $SrcDir 'AppConfig.cs'),
    (Join-Path $SrcDir 'PowerEngine.cs'),
    (Join-Path $SrcDir 'ThemeAndIcons.cs'),
    (Join-Path $SrcDir 'MainWindow.cs'),
    (Join-Path $SrcDir 'Program.cs')
)

$argsList = @(
    '/nologo',
    '/target:winexe',
    '/optimize+',
    "/win32manifest:$Manifest",
    "/out:$OutExe"
)
foreach ($r in $refs) { $argsList += "/reference:$r" }
foreach ($s in $sources) { $argsList += $s }

Write-Host 'Compiling PowerGuard.exe v3.0 (Liquid Glass)...' -ForegroundColor Cyan
& $CscExe @argsList
if ($LASTEXITCODE -ne 0) {
    throw "Compilation failed with exit code $LASTEXITCODE"
}

$fi = Get-Item -LiteralPath $OutExe
Write-Host ("Build succeeded: {0} ({1:N1} KB)" -f $fi.FullName, ($fi.Length / 1KB)) -ForegroundColor Green
