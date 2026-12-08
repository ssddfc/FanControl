@echo off
rem Elevate and uninstall FanControl (keeps user data; pass -RemoveUserData in PowerShell for full removal).
powershell -NoProfile -ExecutionPolicy Bypass -Command "Start-Process powershell -Verb RunAs -ArgumentList '-NoProfile','-ExecutionPolicy','Bypass','-File','%~dp0uninstall.ps1'"
