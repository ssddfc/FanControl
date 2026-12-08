# Publish single-file framework-dependent builds for App and CLI.
# Usage: .\build\publish.ps1 [-Version 0.4.1] [-Configuration Release]
param(
    [string]$Version = '0.3.1',
    [string]$Configuration = 'Release'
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

if (-not $dotnet) {
    throw 'No dotnet SDK found. Install .NET 10 SDK or set DOTNET_EXE.'
}

$outputRoot = Join-Path $root "artifacts\publish\$Version"
if (Test-Path $outputRoot) {
    Remove-Item $outputRoot -Recurse -Force
}

New-Item -ItemType Directory -Path $outputRoot -Force | Out-Null

$projects = @(
    @{ Path = 'src\FanControl.App\FanControl.App.csproj'; Name = 'FanControl' },
    @{ Path = 'src\FanControl.Cli\FanControl.Cli.csproj'; Name = 'fanctl' }
)

foreach ($project in $projects) {
    $target = Join-Path $outputRoot $project.Name
    Write-Host "publish $($project.Name) ..."

    & $dotnet publish (Join-Path $root $project.Path) `
        -c $Configuration `
        -r win-x64 `
        --self-contained false `
        -p:PublishSingleFile=true `
        -p:IncludeNativeLibrariesForSelfExtract=true `
        -p:PublishReadyToRun=true `
        -p:Version=$Version `
        -o $target `
        --nologo -v q

    if ($LASTEXITCODE -ne 0) {
        throw "publish failed: $($project.Name)"
    }
}

Write-Host ''
Write-Host "Output: $outputRoot"
Get-ChildItem $outputRoot -Recurse -Filter *.exe |
    ForEach-Object { '{0,-46} {1,10:N0} bytes' -f $_.FullName.Substring($outputRoot.Length + 1), $_.Length }
