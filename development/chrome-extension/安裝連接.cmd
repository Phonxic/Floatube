@echo off
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0connection\register.ps1"
if errorlevel 1 (echo Floatube setup failed. & pause & exit /b 1)
pause
