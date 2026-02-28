@echo off
setlocal

:: Check admin rights
net session >nul 2>&1
if %errorlevel% neq 0 (
    echo ERROR: Administrator privileges required
    echo Please right-click and select "Run as administrator"
    pause
    exit /b 1
)

echo Removing from startup registry...
reg delete "HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Run" /v "SysMonitorPct" /f >nul 2>&1

echo Stopping running instance...
taskkill /f /im "SysMonitorPct.exe" >nul 2>&1

echo.
echo ====================================
echo   Uninstallation completed!
echo.
echo   SysMonitorPct has been removed
echo   from Windows startup.
echo ====================================
echo.
pause
