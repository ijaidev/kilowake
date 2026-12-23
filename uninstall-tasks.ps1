<#
.SYNOPSIS
    Stops PowerGuard and removes its Windows Scheduled Tasks.
#>

[CmdletBinding()]
param()

$ErrorActionPreference = 'Continue'

Get-Process -Name 'PowerGuard' -ErrorAction SilentlyContinue | ForEach-Object {
    Write-Host ("Stopping PowerGuard (PID={0})..." -f $_.Id) -ForegroundColor Yellow
    Stop-Process -Id $_.Id -Force -ErrorAction SilentlyContinue
}

foreach ($name in @('BatteryAutoSleep_Monitor', 'BatteryAutoSleep_WakeOnAC')) {
    $task = Get-ScheduledTask -TaskName $name -ErrorAction SilentlyContinue
    if ($task) {
        if ($task.State -eq 'Running') {
            Stop-ScheduledTask -TaskName $name -ErrorAction SilentlyContinue
        }
        Write-Host ("Removing Scheduled Task '{0}'..." -f $name) -ForegroundColor Yellow
        Unregister-ScheduledTask -TaskName $name -Confirm:$false
    } else {
        Write-Host ("Scheduled Task '{0}' not found." -f $name)
    }
}

# Stop any remaining legacy monitor processes
Get-CimInstance Win32_Process -Filter "Name = 'powershell.exe' OR Name = 'wscript.exe'" | Where-Object {
    ($_.ProcessId -ne $PID) -and ($_.CommandLine -like '*battery-monitor.ps1*')
} | ForEach-Object {
    Stop-Process -Id $_.ProcessId -Force -ErrorAction SilentlyContinue
}

Write-Host 'Uninstall complete.' -ForegroundColor Green
