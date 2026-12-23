<#
.SYNOPSIS
    Registers Scheduled Tasks for PowerGuard.exe (auto-start in tray + wake on AC) and applies optimal power timings.
#>

[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'

$ScriptDir   = Split-Path -Parent $MyInvocation.MyCommand.Path
$ExePath     = Join-Path $ScriptDir 'PowerGuard.exe'
$CurrentUser = "$env:USERDOMAIN\$env:USERNAME"

if (-not (Test-Path -LiteralPath $ExePath)) {
    throw "PowerGuard.exe not found at $ExePath. Run build.ps1 first."
}

# Stop any legacy PowerShell battery-monitor.ps1 processes
Get-CimInstance Win32_Process -Filter "Name = 'powershell.exe' OR Name = 'wscript.exe'" | Where-Object {
    ($_.ProcessId -ne $PID) -and ($_.CommandLine -like '*battery-monitor.ps1*')
} | ForEach-Object {
    Stop-Process -Id $_.ProcessId -Force -ErrorAction SilentlyContinue
}

function Escape-Xml {
    param([string]$Value)
    return [System.Security.SecurityElement]::Escape($Value)
}

$exeEsc  = Escape-Xml $ExePath
$userEsc = Escape-Xml $CurrentUser

# 1. PowerGuard Monitor Task (runs silently in system tray at logon)
$monitorTaskXml = @"
<?xml version="1.0" encoding="UTF-16"?>
<Task version="1.2" xmlns="http://schemas.microsoft.com/windows/2004/02/mit/task">
  <RegistrationInfo>
    <Author>$userEsc</Author>
    <Description>Starts PowerGuard in the system tray at Windows logon.</Description>
  </RegistrationInfo>
  <Triggers>
    <LogonTrigger>
      <Enabled>true</Enabled>
      <UserId>$userEsc</UserId>
    </LogonTrigger>
  </Triggers>
  <Principals>
    <Principal id="Author">
      <UserId>$userEsc</UserId>
      <LogonType>InteractiveToken</LogonType>
      <RunLevel>LeastPrivilege</RunLevel>
    </Principal>
  </Principals>
  <Settings>
    <MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy>
    <DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>
    <StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>
    <AllowHardTerminate>true</AllowHardTerminate>
    <StartWhenAvailable>true</StartWhenAvailable>
    <RunOnlyIfNetworkAvailable>false</RunOnlyIfNetworkAvailable>
    <IdleSettings>
      <StopOnIdleEnd>false</StopOnIdleEnd>
      <RestartOnIdle>false</RestartOnIdle>
    </IdleSettings>
    <AllowStartOnDemand>true</AllowStartOnDemand>
    <Enabled>true</Enabled>
    <Hidden>false</Hidden>
    <RunOnlyIfIdle>false</RunOnlyIfIdle>
    <WakeToRun>false</WakeToRun>
    <ExecutionTimeLimit>PT0S</ExecutionTimeLimit>
    <Priority>7</Priority>
    <RestartOnFailure>
      <Interval>PT1M</Interval>
      <Count>3</Count>
    </RestartOnFailure>
  </Settings>
  <Actions Context="Author">
    <Exec>
      <Command>$exeEsc</Command>
      <Arguments>--tray</Arguments>
    </Exec>
  </Actions>
</Task>
"@

# 2. Wake-on-AC Task (triggers PowerGuard.exe --wake on Kernel-Power Event 105 AcOnline=true)
$eventQuery = "<QueryList><Query Id=`"0`" Path=`"System`"><Select Path=`"System`">*[System[Provider[@Name='Microsoft-Windows-Kernel-Power'] and EventID=105] and EventData[Data[@Name='AcOnline']='true']]</Select></Query></QueryList>"
$eventQueryEsc = Escape-Xml $eventQuery

$wakeTaskXml = @"
<?xml version="1.0" encoding="UTF-16"?>
<Task version="1.2" xmlns="http://schemas.microsoft.com/windows/2004/02/mit/task">
  <RegistrationInfo>
    <Author>$userEsc</Author>
    <Description>Wakes the laptop out of Modern Standby when AC power is reconnected.</Description>
  </RegistrationInfo>
  <Triggers>
    <EventTrigger>
      <Enabled>true</Enabled>
      <Subscription>$eventQueryEsc</Subscription>
    </EventTrigger>
  </Triggers>
  <Principals>
    <Principal id="Author">
      <UserId>$userEsc</UserId>
      <LogonType>InteractiveToken</LogonType>
      <RunLevel>LeastPrivilege</RunLevel>
    </Principal>
  </Principals>
  <Settings>
    <MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy>
    <DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>
    <StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>
    <AllowHardTerminate>true</AllowHardTerminate>
    <StartWhenAvailable>false</StartWhenAvailable>
    <RunOnlyIfNetworkAvailable>false</RunOnlyIfNetworkAvailable>
    <IdleSettings>
      <StopOnIdleEnd>false</StopOnIdleEnd>
      <RestartOnIdle>false</RestartOnIdle>
    </IdleSettings>
    <AllowStartOnDemand>true</AllowStartOnDemand>
    <Enabled>true</Enabled>
    <Hidden>false</Hidden>
    <RunOnlyIfIdle>false</RunOnlyIfIdle>
    <WakeToRun>true</WakeToRun>
    <ExecutionTimeLimit>PT2M</ExecutionTimeLimit>
    <Priority>5</Priority>
  </Settings>
  <Actions Context="Author">
    <Exec>
      <Command>$exeEsc</Command>
      <Arguments>--wake</Arguments>
    </Exec>
  </Actions>
</Task>
"@

Write-Host 'Registering BatteryAutoSleep_Monitor (PowerGuard.exe --tray)...' -ForegroundColor Cyan
Register-ScheduledTask -TaskName 'BatteryAutoSleep_Monitor' -Xml $monitorTaskXml -Force | Out-Null

Write-Host 'Registering BatteryAutoSleep_WakeOnAC (PowerGuard.exe --wake)...' -ForegroundColor Cyan
Register-ScheduledTask -TaskName 'BatteryAutoSleep_WakeOnAC' -Xml $wakeTaskXml -Force | Out-Null

# Apply optimal Windows timings for Modern Standby Wake-on-AC
Write-Host 'Applying optimal Windows timings (DC Hibernate-After = Never, AC Unattended Sleep = Never)...' -ForegroundColor Cyan
powercfg /change hibernate-timeout-dc 0 | Out-Null
powercfg /setacvalueindex SCHEME_CURRENT SUB_SLEEP 7bc4a2f9-d8fc-4469-b07b-33eb785aaca0 0 | Out-Null
powercfg /setactive SCHEME_CURRENT | Out-Null

Get-ScheduledTask -TaskName 'BatteryAutoSleep_*' | Select-Object TaskName, State | Format-Table -AutoSize
