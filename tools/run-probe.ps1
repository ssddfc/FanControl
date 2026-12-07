$ErrorActionPreference = 'Stop'
$dll = Join-Path $PSScriptRoot 'PawnIoProbe\bin\Debug\net10.0-windows\pawnio-probe.dll'
if (-not (Test-Path $dll)) {
    throw "Build first: .\build\verify.ps1 (missing $dll)"
}

$dotnet = $null
foreach ($candidate in @($env:DOTNET_EXE, "$env:LOCALAPPDATA\Microsoft\dotnet\dotnet.exe", 'C:\Program Files\dotnet\dotnet.exe')) {
    if ($candidate -and (Test-Path $candidate)) { $dotnet = $candidate; break }
}

Write-Host 'Requesting administrator rights (PawnIO only allows elevated processes)...'
$process = Start-Process -FilePath $dotnet -ArgumentList @($dll) -Verb RunAs -Wait -PassThru
Write-Host "Probe exit code: $($process.ExitCode)"
