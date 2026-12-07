@echo off
setlocal
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0run-probe.ps1"
pause
