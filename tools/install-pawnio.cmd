@echo off
setlocal
set SETUP=%~dp0pawnio\PawnIO_setup.exe
if not exist "%SETUP%" (
  echo [ERROR] PawnIO installer not found: %SETUP%
  echo Download from https://github.com/namazso/PawnIO.Setup/releases
  pause
  exit /b 1
)
echo Requesting administrator rights... approve the UAC prompt, then click Install.
powershell -NoProfile -ExecutionPolicy Bypass -Command "Start-Process -FilePath '%SETUP%' -Verb RunAs"
echo.
echo After the installer finishes, run tools\run-probe.cmd
pause
