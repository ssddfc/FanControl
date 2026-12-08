# Uninstall FanControl: restore firmware auto, stop processes, remove service/tasks,
# shortcut and the installed files. Keeps user data by default.
# Must run elevated (unless -DryRun).
# Usage: .\build\uninstall.ps1 [-RemoveUserData] [-DryRun]
param(
    [string]$InstallRoot = (Join-Path $env:ProgramFiles 'FanControl'),
    [switch]$RemoveUserData,
    [switch]$DryRun
)

$ErrorActionPreference = 'Stop'

if (-not $DryRun) {
    $isAdmin = ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole(
        [Security.Principal.WindowsBuiltInRole]::Administrator)
    if (-not $isAdmin) {
        throw 'Run this script from an elevated PowerShell (Administrator), or use -DryRun.'
    }
}

# Refuse to delete anything that is not the expected Program Files\FanControl tree.
$expected = [IO.Path]::GetFullPath((Join-Path $env:ProgramFiles 'FanControl'))
$actual = [IO.Path]::GetFullPath($InstallRoot)
if (-not $actual.StartsWith($expected, [StringComparison]::OrdinalIgnoreCase)) {
    throw "Refusing to remove unexpected path: $actual"
}

function Step([string]$message) {
    if ($DryRun) { Write-Host " - [dry-run] $message" } else { Write-Host " - $message" }
}

$fanctl = Get-ChildItem $InstallRoot -Recurse -Filter 'fanctl.exe' -ErrorAction SilentlyContinue |
    Sort-Object LastWriteTime -Descending | Select-Object -First 1
if ($fanctl) {
    Step "Restore firmware auto (about 30 s) via $($fanctl.FullName)"
    if (-not $DryRun) {
        & $fanctl.FullName auto | Out-Null
    }
}

Step 'Stop FanControl processes'
if (-not $DryRun) {
    Get-Process -Name FanControl -ErrorAction SilentlyContinue | Stop-Process -Force
    Start-Sleep -Seconds 1
}

if (Get-Service -Name FanControlEngine -ErrorAction SilentlyContinue) {
    Step 'Remove FanControlEngine service'
    if (-not $DryRun) {
        & sc.exe stop FanControlEngine | Out-Null
        Start-Sleep -Seconds 2
        & sc.exe delete FanControlEngine | Out-Null
    }
}

foreach ($task in @('FanControl', 'FanControlBoot')) {
    $exists = $true
    if (-not $DryRun) {
        $previous = $ErrorActionPreference
        $ErrorActionPreference = 'SilentlyContinue'
        & schtasks /Query /TN $task *> $null
        $exists = ($LASTEXITCODE -eq 0)
        $ErrorActionPreference = $previous
    }

    if ($exists) {
        Step "Delete scheduled task $task"
        if (-not $DryRun) {
            & schtasks /Delete /F /TN $task | Out-Null
        }
    }
}

$shortcut = Join-Path ([Environment]::GetFolderPath('DesktopDirectory')) 'FanControl.lnk'
if (Test-Path $shortcut) {
    Step "Delete shortcut $shortcut"
    if (-not $DryRun) {
        Remove-Item $shortcut -Force
    }
}

Step "Remove installed files $InstallRoot"
if (-not $DryRun -and (Test-Path $InstallRoot)) {
    Remove-Item $InstallRoot -Recurse -Force
}

$dataDir = Join-Path $env:ProgramData 'FanControl'
if (Test-Path $dataDir) {
    Step "Remove runtime data $dataDir"
    if (-not $DryRun) {
        Remove-Item $dataDir -Recurse -Force
    }
}

if ($RemoveUserData) {
    foreach ($dir in @(
        (Join-Path $env:APPDATA 'FanControl'),
        (Join-Path $env:LOCALAPPDATA 'FanControl')
    )) {
        if (Test-Path $dir) {
            Step "Remove user data $dir"
            if (-not $DryRun) {
                Remove-Item $dir -Recurse -Force
            }
        }
    }
}

Write-Host ''
if ($DryRun) {
    Write-Host 'Dry run finished; nothing was changed.'
}
else {
    Write-Host 'FanControl uninstalled. User data kept unless -RemoveUserData was passed.'
}
