@echo off
setlocal EnableExtensions

net session >nul 2>&1
if errorlevel 1 (
    echo ERROR: Administrator privileges are required.
    pause
    exit /b 1
)

set "SERVICE_NAME=SysMonitorPct"

echo Removing legacy HKLM Run startup entry...
reg delete "HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Run" /v "%SERVICE_NAME%" /f >nul 2>&1

echo Stopping service...
sc.exe stop "%SERVICE_NAME%" >nul 2>&1
ping -n 3 127.0.0.1 >nul

echo Stopping remaining session agents...
taskkill /f /im "SysMonitorPct.exe" >nul 2>&1

echo Deleting service...
sc.exe delete "%SERVICE_NAME%" >nul 2>&1

echo.
echo ====================================
echo   Uninstallation completed.
echo ====================================
echo.
pause
