<#
.SYNOPSIS
    Registers Scheduled Tasks for headless PowerGuard.Daemon.exe (tray at login + wake on AC) and applies optimal power timings.
#>

[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'

$ScriptDir   = Split-Path -Parent $MyInvocation.MyCommand.Path
$DaemonExe   = Join-Path $ScriptDir 'PowerGuard.Daemon.exe'
$CurrentUser = "$env:USERDOMAIN\$env:USERNAME"

if (-not (Test-Path -LiteralPath $DaemonExe)) {
    throw "PowerGuard.Daemon.exe not found at $DaemonExe. Run build.ps1 first."
}

function Escape-Xml { param([string]$Value) return [System.Security.SecurityElement]::Escape($Value) }
$exeEsc  = Escape-Xml $DaemonExe
$userEsc = Escape-Xml $CurrentUser

$monitorTaskXml = @"
<?xml version="1.0" encoding="UTF-16"?>
<Task version="1.2" xmlns="http://schemas.microsoft.com/windows/2004/02/mit/task">
  <RegistrationInfo>
    <Author>$userEsc</Author>
    <Description>Starts headless PowerGuard Daemon in the system tray at Windows logon.</Description>
  </RegistrationInfo>
  <Triggers>
    <LogonTrigger><Enabled>true</Enabled><UserId>$userEsc</UserId></LogonTrigger>
  </Triggers>
  <Principals>
    <Principal id="Author"><UserId>$userEsc</UserId><LogonType>InteractiveToken</LogonType><RunLevel>LeastPrivilege</RunLevel></Principal>
  </Principals>
  <Settings>
    <MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy>
    <DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>
    <StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>
    <AllowHardTerminate>true</AllowHardTerminate>
    <StartWhenAvailable>true</StartWhenAvailable>
    <AllowStartOnDemand>true</AllowStartOnDemand>
    <Enabled>true</Enabled>
    <ExecutionTimeLimit>PT0S</ExecutionTimeLimit>
    <Priority>7</Priority>
    <RestartOnFailure><Interval>PT1M</Interval><Count>3</Count></RestartOnFailure>
  </Settings>
  <Actions Context="Author">
    <Exec><Command>$exeEsc</Command><Arguments>--tray</Arguments></Exec>
  </Actions>
</Task>
"@

$eventQuery = "<QueryList><Query Id=`"0`" Path=`"System`"><Select Path=`"System`">*[System[Provider[@Name='Microsoft-Windows-Kernel-Power'] and EventID=105] and EventData[Data[@Name='AcOnline']='true']]</Select></Query></QueryList>"
$eventQueryEsc = Escape-Xml $eventQuery

$wakeTaskXml = @"
<?xml version="1.0" encoding="UTF-16"?>
<Task version="1.2" xmlns="http://schemas.microsoft.com/windows/2004/02/mit/task">
  <RegistrationInfo>
    <Author>$userEsc</Author>
    <Description>Wakes laptop out of Modern Standby when AC power reconnects.</Description>
  </RegistrationInfo>
  <Triggers>
    <EventTrigger><Enabled>true</Enabled><Subscription>$eventQueryEsc</Subscription></EventTrigger>
  </Triggers>
  <Principals>
    <Principal id="Author"><UserId>$userEsc</UserId><LogonType>InteractiveToken</LogonType><RunLevel>LeastPrivilege</RunLevel></Principal>
  </Principals>
  <Settings>
    <MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy>
    <DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>
    <StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>
    <AllowHardTerminate>true</AllowHardTerminate>
    <StartWhenAvailable>false</StartWhenAvailable>
    <AllowStartOnDemand>true</AllowStartOnDemand>
    <Enabled>true</Enabled>
    <WakeToRun>true</WakeToRun>
    <ExecutionTimeLimit>PT2M</ExecutionTimeLimit>
    <Priority>5</Priority>
  </Settings>
  <Actions Context="Author">
    <Exec><Command>$exeEsc</Command><Arguments>--wake</Arguments></Exec>
  </Actions>
</Task>
"@

Write-Host 'Registering BatteryAutoSleep_Monitor (PowerGuard.Daemon.exe --tray)...' -ForegroundColor Cyan
Register-ScheduledTask -TaskName 'BatteryAutoSleep_Monitor' -Xml $monitorTaskXml -Force | Out-Null

Write-Host 'Registering BatteryAutoSleep_WakeOnAC (PowerGuard.Daemon.exe --wake)...' -ForegroundColor Cyan
Register-ScheduledTask -TaskName 'BatteryAutoSleep_WakeOnAC' -Xml $wakeTaskXml -Force | Out-Null

Write-Host 'Applying optimal Modern Standby wake timings...' -ForegroundColor Cyan
powercfg /change hibernate-timeout-dc 0 | Out-Null
powercfg /setacvalueindex SCHEME_CURRENT SUB_SLEEP 7bc4a2f9-d8fc-4469-b07b-33eb785aaca0 0 | Out-Null
powercfg /setactive SCHEME_CURRENT | Out-Null

Get-ScheduledTask -TaskName 'BatteryAutoSleep_*' | Select-Object TaskName, State | Format-Table -AutoSize
