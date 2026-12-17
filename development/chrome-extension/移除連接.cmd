@echo off
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0connection\register.ps1" -Uninstall
if errorlevel 1 (echo Floatube setup failed. & pause & exit /b 1)
pause
