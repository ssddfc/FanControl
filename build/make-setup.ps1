# Build FanControl-Setup-<version>.exe: embed the published payload, compile the Setup WinForms app.
# Usage: .\build\make-setup.ps1 [-Version <version>]   (version defaults to the latest publish)
param(
    [string]$Version = ''
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot

$dotnet = $null
foreach ($candidate in @($env:DOTNET_EXE, "$env:LOCALAPPDATA\Microsoft\dotnet\dotnet.exe", 'C:\Program Files\dotnet\dotnet.exe')) {
    if ($candidate -and (Test-Path $candidate) -and (Test-Path (Join-Path (Split-Path $candidate) 'sdk'))) {
        $dotnet = $candidate
        break
    }
}
if (-not $dotnet) { throw 'No dotnet SDK found.' }

if (-not $Version) {
    $latest = Get-ChildItem (Join-Path $root 'artifacts\publish') -Directory -ErrorAction SilentlyContinue |
        Sort-Object LastWriteTime -Descending | Select-Object -First 1
    if (-not $latest) { throw 'No published build. Run .\build\publish.ps1 first.' }
    $Version = $latest.Name
}

$publish = Join-Path $root "artifacts\publish\$Version"
if (-not (Test-Path (Join-Path $publish 'FanControl\FanControl.exe'))) {
    throw "Missing publish output: $publish. Run .\build\publish.ps1 -Version $Version first."
}

$setupDir = Join-Path $root 'src\FanControl.Setup'
$payload = Join-Path $setupDir 'payload.zip'
if (Test-Path $payload) { Remove-Item $payload -Force }

Write-Host 'Packaging payload ...'
Compress-Archive -Path (Join-Path $publish 'FanControl'), (Join-Path $publish 'fanctl') -DestinationPath $payload -CompressionLevel Optimal
Write-Host ("Payload: {0:N0} bytes" -f (Get-Item $payload).Length)

$out = Join-Path $root ("artifacts\setup\build-" + $Version + "-" + (Get-Date -Format 'HHmmss'))
New-Item -ItemType Directory -Path $out -Force | Out-Null

Write-Host 'Building Setup.exe ...'
& $dotnet publish (Join-Path $setupDir 'FanControl.Setup.csproj') `
    -c Release -r win-x64 --self-contained false `
    -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true `
    -p:Version=$Version -o $out --nologo -v q
if ($LASTEXITCODE -ne 0) { throw 'Setup build failed.' }

$produced = Join-Path $out 'FanControl-Setup.exe'
if (-not (Test-Path $produced)) { throw "Setup exe not found: $produced" }
$final = Join-Path $root "artifacts\setup\FanControl-Setup-$Version.exe"
Copy-Item $produced $final -Force
Remove-Item $payload -Force

Write-Host ''
Write-Host "Setup: $final"
Get-Item $final | ForEach-Object { '{0:N0} bytes' -f $_.Length }
