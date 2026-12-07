$ErrorActionPreference = 'Stop'
$dll = Join-Path $PSScriptRoot '..\src\FanControl.Cli\bin\Debug\net10.0-windows\fanctl.dll'
if (-not (Test-Path $dll)) {
    throw "Build first: .\build\verify.ps1"
}

$dotnet = $null
foreach ($candidate in @($env:DOTNET_EXE, "$env:LOCALAPPDATA\Microsoft\dotnet\dotnet.exe", 'C:\Program Files\dotnet\dotnet.exe')) {
    if ($candidate -and (Test-Path $candidate)) { $dotnet = $candidate; break }
}

Write-Host 'Requesting administrator rights (PawnIO requires elevation)...'
$process = Start-Process -FilePath $dotnet -ArgumentList @($dll, 'doctor') -Verb RunAs -Wait -PassThru
Write-Host "fanctl doctor exit code: $($process.ExitCode)"
