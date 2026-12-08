# Roll back to the task-only architecture (v0.3.0): delete the FanControlEngine service,
# recreate the ONLOGON + ONSTART tasks and the desktop shortcut pointing at the requested version.
# Must run elevated.
# Usage: .\build\rollback.ps1 [-Version 0.3.0]
param(
    [string]$Version = '0.3.0',
    [string]$InstallRoot = (Join-Path $env:ProgramFiles 'FanControl')
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot

$isAdmin = ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole(
    [Security.Principal.WindowsBuiltInRole]::Administrator)
if (-not $isAdmin) {
    throw 'Run this script from an elevated PowerShell (Administrator).'
}

$target = Join-Path $InstallRoot $Version
$exe = Join-Path $target 'FanControl.exe'
if (-not (Test-Path $exe)) {
    throw "Installed build not found: $exe"
}

$serviceName = 'FanControlEngine'
$service = Get-Service -Name $serviceName -ErrorAction SilentlyContinue
if ($service) {
    Write-Host "Stopping service $serviceName ..."
    & sc.exe stop $serviceName | Out-Null
    Start-Sleep -Seconds 2
    Write-Host "Deleting service $serviceName ..."
    & sc.exe delete $serviceName | Out-Null
    Start-Sleep -Seconds 2
}

$dataDir = Join-Path $env:ProgramData 'FanControl'
New-Item -ItemType Directory -Path $dataDir -Force | Out-Null
$userConfig = Join-Path $env:APPDATA 'FanControl\config.json'
$sid = [Security.Principal.WindowsIdentity]::GetCurrent().User.Value

Write-Host "Recreating logon task -> $exe"
$logonXml = @"
<?xml version="1.0" encoding="UTF-16"?>
<Task version="1.2" xmlns="http://schemas.microsoft.com/windows/2004/02/mit/task">
  <Triggers><LogonTrigger><Enabled>true</Enabled><UserId>$sid</UserId></LogonTrigger></Triggers>
  <Principals><Principal id="Author"><UserId>$sid</UserId><LogonType>InteractiveToken</LogonType><RunLevel>HighestAvailable</RunLevel></Principal></Principals>
  <Settings>
    <MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy>
    <DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>
    <StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>
    <StartWhenAvailable>true</StartWhenAvailable>
    <Enabled>true</Enabled>
    <ExecutionTimeLimit>PT0S</ExecutionTimeLimit>
    <Priority>0</Priority>
  </Settings>
  <Actions Context="Author"><Exec><Command>$exe</Command><Arguments>--tray</Arguments></Exec></Actions>
</Task>
"@
$logonPath = Join-Path $env:TEMP 'FanControl-logon.xml'
[IO.File]::WriteAllText($logonPath, $logonXml, [Text.Encoding]::Unicode)
& schtasks /Create /F /TN FanControl /XML $logonPath | Out-Null
if ($LASTEXITCODE -ne 0) { throw "logon task failed: $LASTEXITCODE" }
Remove-Item $logonPath -Force

Write-Host "Recreating boot task -> $exe"
$bootArgs = '--boot-engine --config "' + $userConfig + '" --log-dir "' + (Join-Path $dataDir 'logs') + '" --engine-lock "' + (Join-Path $dataDir 'engine.lock') + '" --engine-stop "' + (Join-Path $dataDir 'engine.stop') + '"'
$bootXml = @"
<?xml version="1.0" encoding="UTF-16"?>
<Task version="1.2" xmlns="http://schemas.microsoft.com/windows/2004/02/mit/task">
  <Triggers><BootTrigger><Enabled>true</Enabled><Delay>PT0S</Delay></BootTrigger></Triggers>
  <Principals><Principal id="Author"><UserId>S-1-5-18</UserId><RunLevel>HighestAvailable</RunLevel></Principal></Principals>
  <Settings>
    <MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy>
    <DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>
    <StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>
    <StartWhenAvailable>true</StartWhenAvailable>
    <Enabled>true</Enabled>
    <ExecutionTimeLimit>PT0S</ExecutionTimeLimit>
    <Priority>0</Priority>
  </Settings>
  <Actions Context="Author"><Exec><Command>$exe</Command><Arguments>$bootArgs</Arguments></Exec></Actions>
</Task>
"@
$bootPath = Join-Path $env:TEMP 'FanControl-boot.xml'
[IO.File]::WriteAllText($bootPath, $bootXml, [Text.Encoding]::Unicode)
& schtasks /Create /F /TN FanControlBoot /XML $bootPath | Out-Null
if ($LASTEXITCODE -ne 0) { throw "boot task failed: $LASTEXITCODE" }
Remove-Item $bootPath -Force

Write-Host 'Recreating desktop shortcut ...'
$linkPath = Join-Path ([Environment]::GetFolderPath('DesktopDirectory')) 'FanControl.lnk'
$shell = New-Object -ComObject WScript.Shell
$shortcut = $shell.CreateShortcut($linkPath)
$shortcut.TargetPath = $exe
$shortcut.WorkingDirectory = $target
$shortcut.IconLocation = "$exe,0"
$shortcut.Description = 'FanControl fan and power limit control'
$shortcut.Save()

Write-Host ''
Write-Host "Rolled back to $Version (task-only, no service)."
Write-Host "Logon task : $exe --tray"
Write-Host "Boot task  : $exe --boot-engine"
