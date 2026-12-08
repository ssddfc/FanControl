# Install a published FanControl build into Program Files, harden its ACL,
# and point the logon task + desktop shortcut at the installed copy.
# Must run elevated.
# Usage: .\build\install.ps1 [-Version 0.2.1]
param(
    [string]$Version = '',
    [string]$InstallRoot = (Join-Path $env:ProgramFiles 'FanControl'),
    [switch]$WithService
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot

if (-not $Version) {
    $latest = Get-ChildItem (Join-Path $root 'artifacts\publish') -Directory -ErrorAction SilentlyContinue |
        Sort-Object LastWriteTime -Descending | Select-Object -First 1
    if (-not $latest) {
        throw 'No published build found under artifacts\publish. Run build\publish.ps1 first.'
    }
    $Version = $latest.Name
}

$isAdmin = ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole(
    [Security.Principal.WindowsBuiltInRole]::Administrator)
if (-not $isAdmin) {
    throw 'Run this script from an elevated PowerShell (Administrator).'
}

$source = Join-Path $root "artifacts\publish\$Version"
$exe = Join-Path $source 'FanControl\FanControl.exe'
$cli = Join-Path $source 'fanctl\fanctl.exe'
if (-not (Test-Path $exe) -or -not (Test-Path $cli)) {
    throw "Published build not found under $source. Run build\publish.ps1 -Version $Version first."
}

$target = Join-Path $InstallRoot $Version
if (Test-Path $InstallRoot) {
    # Repair any broken DACLs left by earlier installs before copying over files.
    & icacls $InstallRoot /reset /T /C | Out-Null
}

Write-Host "Installing $Version -> $target"
New-Item -ItemType Directory -Path $target -Force | Out-Null
Copy-Item (Join-Path $source 'FanControl\*') $target -Recurse -Force
$cliTarget = Join-Path $target 'fanctl'
New-Item -ItemType Directory -Path $cliTarget -Force | Out-Null
Copy-Item (Join-Path $source 'fanctl\*') $cliTarget -Recurse -Force

# Users get read+execute only; replacing the exe requires an administrator.
Write-Host 'Hardening ACL ...'
& icacls $InstallRoot /inheritance:r `
    /grant:r '*S-1-5-32-544:(OI)(CI)F' `
    /grant:r '*S-1-5-18:(OI)(CI)F' `
    /grant:r '*S-1-5-32-545:(OI)(CI)RX' | Out-Null
if ($LASTEXITCODE -ne 0) {
    throw 'icacls failed.'
}

$installedExe = Join-Path $target 'FanControl.exe'

Write-Host 'Recreating logon task ...'
$sid = [Security.Principal.WindowsIdentity]::GetCurrent().User.Value
$xmlPath = Join-Path $env:TEMP 'FanControl-task.xml'
$taskXml = @"
<?xml version="1.0" encoding="UTF-16"?>
<Task version="1.2" xmlns="http://schemas.microsoft.com/windows/2004/02/mit/task">
  <RegistrationInfo><Description>FanControl logon takeover</Description></RegistrationInfo>
  <Triggers><LogonTrigger><Enabled>true</Enabled><UserId>$sid</UserId></LogonTrigger></Triggers>
  <Principals><Principal id="Author"><UserId>$sid</UserId><LogonType>InteractiveToken</LogonType><RunLevel>HighestAvailable</RunLevel></Principal></Principals>
  <Settings>
    <MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy>
    <DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>
    <StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>
    <AllowHardTerminate>true</AllowHardTerminate>
    <StartWhenAvailable>true</StartWhenAvailable>
    <RunOnlyIfNetworkAvailable>false</RunOnlyIfNetworkAvailable>
    <IdleSettings><StopOnIdleEnd>false</StopOnIdleEnd><RestartOnIdle>false</RestartOnIdle></IdleSettings>
    <AllowStartOnDemand>true</AllowStartOnDemand>
    <Enabled>true</Enabled>
    <Hidden>false</Hidden>
    <RunOnlyIfIdle>false</RunOnlyIfIdle>
    <WakeToRun>false</WakeToRun>
    <ExecutionTimeLimit>PT0S</ExecutionTimeLimit>
    <Priority>0</Priority>
  </Settings>
  <Actions Context="Author"><Exec><Command>$installedExe</Command><Arguments>--tray</Arguments></Exec></Actions>
</Task>
"@
[IO.File]::WriteAllText($xmlPath, $taskXml, [Text.Encoding]::Unicode)
& schtasks /Create /F /TN FanControl /XML $xmlPath | Out-Null
if ($LASTEXITCODE -ne 0) {
    throw "schtasks failed with exit code $LASTEXITCODE"
}
Remove-Item $xmlPath -Force

Write-Host 'Recreating desktop shortcut ...'
$desktop = [Environment]::GetFolderPath('DesktopDirectory')
$linkPath = Join-Path $desktop 'FanControl.lnk'
$shell = New-Object -ComObject WScript.Shell
$shortcut = $shell.CreateShortcut($linkPath)
$shortcut.TargetPath = $installedExe
$shortcut.WorkingDirectory = $target
$shortcut.IconLocation = "$installedExe,0"
$shortcut.Description = 'FanControl fan and power limit control'
$shortcut.Save()

Write-Host 'Preparing boot engine handoff directory ...'
$dataDir = Join-Path $env:ProgramData 'FanControl'
New-Item -ItemType Directory -Path $dataDir -Force | Out-Null
New-Item -ItemType Directory -Path (Join-Path $dataDir 'logs') -Force | Out-Null
& icacls $dataDir /grant:r '*S-1-5-32-545:(OI)(CI)M' `
    /grant:r '*S-1-5-32-544:(OI)(CI)F' `
    /grant:r '*S-1-5-18:(OI)(CI)F' | Out-Null
if ($LASTEXITCODE -ne 0) {
    throw 'icacls failed for ProgramData\FanControl.'
}

Write-Host 'Creating boot engine task ...'
$userConfig = Join-Path $env:APPDATA 'FanControl\config.json'
$bootArguments = '--boot-engine --config "' + $userConfig + '" --log-dir "' + (Join-Path $dataDir 'logs') + '" --engine-lock "' + (Join-Path $dataDir 'engine.lock') + '" --engine-stop "' + (Join-Path $dataDir 'engine.stop') + '"'
$bootXmlPath = Join-Path $env:TEMP 'FanControl-boot-task.xml'
$bootXml = @"
<?xml version="1.0" encoding="UTF-16"?>
<Task version="1.2" xmlns="http://schemas.microsoft.com/windows/2004/02/mit/task">
  <RegistrationInfo><Description>FanControl boot-time headless engine</Description></RegistrationInfo>
  <Triggers><BootTrigger><Enabled>true</Enabled><Delay>PT0S</Delay></BootTrigger></Triggers>
  <Principals><Principal id="Author"><UserId>S-1-5-18</UserId><RunLevel>HighestAvailable</RunLevel></Principal></Principals>
  <Settings>
    <MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy>
    <DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>
    <StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>
    <AllowHardTerminate>true</AllowHardTerminate>
    <StartWhenAvailable>true</StartWhenAvailable>
    <RunOnlyIfNetworkAvailable>false</RunOnlyIfNetworkAvailable>
    <AllowStartOnDemand>true</AllowStartOnDemand>
    <Enabled>true</Enabled>
    <Hidden>false</Hidden>
    <RunOnlyIfIdle>false</RunOnlyIfIdle>
    <WakeToRun>false</WakeToRun>
    <ExecutionTimeLimit>PT0S</ExecutionTimeLimit>
    <Priority>0</Priority>
  </Settings>
  <Actions Context="Author"><Exec><Command>$installedExe</Command><Arguments>$bootArguments</Arguments></Exec></Actions>
</Task>
"@
[IO.File]::WriteAllText($bootXmlPath, $bootXml, [Text.Encoding]::Unicode)
& schtasks /Create /F /TN FanControlBoot /XML $bootXmlPath | Out-Null
if ($LASTEXITCODE -ne 0) {
    throw "schtasks (boot engine) failed with exit code $LASTEXITCODE"
}
Remove-Item $bootXmlPath -Force

if ($WithService) {
    Write-Host 'Configuring boot engine service ...'
    $serviceName = 'FanControlEngine'
    $serviceBinPath = '"' + $installedExe + '" --service --config "' + $userConfig + '" --log-dir "' + (Join-Path $dataDir 'logs') + '" --engine-lock "' + (Join-Path $dataDir 'engine.lock') + '" --engine-stop "' + (Join-Path $dataDir 'engine.stop') + '"'
    $existingService = Get-Service -Name $serviceName -ErrorAction SilentlyContinue
    if ($existingService) {
        & sc.exe stop $serviceName | Out-Null
        Start-Sleep -Seconds 2
        & sc.exe delete $serviceName | Out-Null
        Start-Sleep -Seconds 1
    }
    New-Service -Name $serviceName -BinaryPathName $serviceBinPath -StartupType Automatic -DisplayName 'FanControl Engine' | Out-Null
    if ($LASTEXITCODE -ne 0) {
        throw "New-Service failed with exit code $LASTEXITCODE"
    }
    & sc.exe description $serviceName 'FanControl boot-time headless engine (session 0)' | Out-Null
}
else {
    Write-Host 'Task-only mode: boot engine runs via FanControlBoot task (no service).'
}

Write-Host ''
Write-Host "Installed : $installedExe"
Write-Host "Task      : schtasks /Query /TN FanControl"
Write-Host "Shortcut  : $linkPath"
