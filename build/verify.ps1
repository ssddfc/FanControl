# Build + test. Usage: .\build\verify.ps1 [--hardware]
# Kept ASCII-only: Windows PowerShell 5.1 misreads UTF-8 without BOM.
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

$sln = Get-ChildItem -Path $root -Filter 'FanControl.sln*' | Select-Object -First 1
if (-not $sln) {
    throw 'Solution file FanControl.sln/.slnx not found.'
}

Push-Location $root
try {
    & $dotnet build $sln.FullName -v m --nologo
    if ($LASTEXITCODE -ne 0) { throw 'Build failed.' }

    $tests = Join-Path $root 'tests\FanControl.Tests\bin\Debug\net10.0-windows\fancontrol-tests.dll'
    & $dotnet $tests @args
    exit $LASTEXITCODE
}
finally {
    Pop-Location
}
