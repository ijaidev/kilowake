<#
.SYNOPSIS
    Stops PowerGuard UI & Daemon and removes its Windows Scheduled Tasks.
#>

[CmdletBinding()]
param()

$ErrorActionPreference = 'Continue'

Get-Process -Name 'PowerGuard','PowerGuard.Daemon' -ErrorAction SilentlyContinue | ForEach-Object {
    Write-Host ("Stopping {0} (PID={1})..." -f $_.ProcessName, $_.Id) -ForegroundColor Yellow
    Stop-Process -Id $_.Id -Force -ErrorAction SilentlyContinue
}

foreach ($name in @('BatteryAutoSleep_Monitor', 'BatteryAutoSleep_WakeOnAC')) {
    $task = Get-ScheduledTask -TaskName $name -ErrorAction SilentlyContinue
    if ($task) {
        if ($task.State -eq 'Running') { Stop-ScheduledTask -TaskName $name -ErrorAction SilentlyContinue }
        Write-Host ("Removing Scheduled Task '{0}'..." -f $name) -ForegroundColor Yellow
        Unregister-ScheduledTask -TaskName $name -Confirm:$false
    }
}

Write-Host 'Uninstall complete.' -ForegroundColor Green
