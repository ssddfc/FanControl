# Create a desktop shortcut for FanControl.
# Usage: .\tools\create-shortcut.ps1 [-Target <exe path>]
param(
    [string]$Target = ''
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot

if (-not $Target) {
    $Target = Join-Path $root 'artifacts\publish\0.1.0\FanControl\FanControl.exe'
}

if (-not (Test-Path $Target)) {
    throw "Target not found: $Target (run build\publish.ps1 first)"
}

$Target = (Resolve-Path $Target).Path
$desktop = [Environment]::GetFolderPath('DesktopDirectory')
$linkPath = Join-Path $desktop 'FanControl.lnk'

$shell = New-Object -ComObject WScript.Shell
$shortcut = $shell.CreateShortcut($linkPath)
$shortcut.TargetPath = $Target
$shortcut.WorkingDirectory = Split-Path $Target
$shortcut.IconLocation = "$Target,0"
$shortcut.Description = 'FanControl fan and power limit control'
$shortcut.Save()

Write-Host "Shortcut created: $linkPath"
Write-Host "Target: $Target"
