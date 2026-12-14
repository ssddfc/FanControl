@echo off
setlocal
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0ec-battery-probe.ps1" %*
pause
