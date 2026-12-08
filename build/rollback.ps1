# Roll back the boot engine service to the ONSTART-task-only setup (v0.3.0 behaviour).
# Must run elevated. Keeps the installed files and the FanControlBoot task intact.
# Usage: .\build\rollback.ps1
$ErrorActionPreference = 'Stop'

$isAdmin = ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole(
    [Security.Principal.WindowsBuiltInRole]::Administrator)
if (-not $isAdmin) {
    throw 'Run this script from an elevated PowerShell (Administrator).'
}

$serviceName = 'FanControlEngine'
$service = Get-Service -Name $serviceName -ErrorAction SilentlyContinue
if ($service) {
    Write-Host "Stopping service $serviceName ..."
    & sc.exe stop $serviceName | Out-Null
    Start-Sleep -Seconds 2
    Write-Host "Deleting service $serviceName ..."
    & sc.exe delete $serviceName | Out-Null
}

# Make sure the fallback ONSTART task still exists.
$task = schtasks /Query /TN FanControlBoot 2>&1
if ($LASTEXITCODE -ne 0) {
    Write-Warning 'FanControlBoot task missing; reinstall v0.3.0 with build\install.ps1 -Version 0.3.0'
}
else {
    Write-Host 'Fallback task FanControlBoot is present.'
}

Write-Host ''
Write-Host 'Rollback done: boot takeover now depends on FanControlBoot (Task Scheduler, ~14 s delay).'
Write-Host 'To return to a fully clean state, point the shortcut/task back with:'
Write-Host '  .\build\install.ps1 -Version 0.3.0'
