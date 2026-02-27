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

:: Get current directory
set "CURRENT_DIR=%~dp0"
set "EXE_PATH=%CURRENT_DIR%SysMonitorPct.exe"

:: Check if exe exists
if not exist "%EXE_PATH%" (
    echo ERROR: SysMonitorPct.exe not found
    echo Please build the project first: dotnet build
    pause
    exit /b 1
)

:: Install service
echo Installing SysMonitorPct service...
sc create "SysMonitorPct" binPath= "%EXE_PATH%" start= auto DisplayName= "SysMonitorPct"

if %errorlevel% neq 0 (
    echo Failed to install service
    pause
    exit /b 1
)

echo.
echo Setting service description...
sc description "SysMonitorPct" "Monitors ParentControl application. Automatically restores files and restarts process if deleted or terminated."

echo.
echo Starting service...
sc start "SysMonitorPct"

if %errorlevel% neq 0 (
    echo Failed to start service. Check event log for details.
    pause
    exit /b 1
)

echo.
echo ====================================
echo   Service installed successfully!
echo   Service Name: SysMonitorPct
echo   Start Type: Automatic
echo ====================================
echo.
pause
