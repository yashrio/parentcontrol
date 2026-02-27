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

echo Stopping service...
sc stop "SysMonitorPct" >nul 2>&1

:: Wait for service to stop
timeout /t 3 /nobreak >nul

echo Removing service...
sc delete "SysMonitorPct"

if %errorlevel% neq 0 (
    echo Failed to remove service
    pause
    exit /b 1
)

echo.
echo ====================================
echo   Service uninstalled successfully
echo ====================================
echo.
pause
