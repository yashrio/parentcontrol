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
set "TARGET_DIR=%CURRENT_DIR%parentcontrol"
set "TARGET_EXE=%TARGET_DIR%\parentcontrol.exe"

:: Check if SysMonitorPct.exe exists
if not exist "%EXE_PATH%" (
    echo ERROR: SysMonitorPct.exe not found
    echo Please build the project first: dotnet publish
    pause
    exit /b 1
)

:: Check if parentcontrol.exe exists
if not exist "%TARGET_EXE%" (
    echo WARNING: parentcontrol.exe not found in parentcontrol folder
    echo Please copy parentcontrol.exe to: %TARGET_DIR%
    echo.
    set /p continue="Continue installation anyway? (y/n): "
    if /i not "%continue%"=="y" exit /b 1
)

:: Add to registry startup (Local Machine - all users)
echo Adding to startup registry...
reg add "HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Run" /v "SysMonitorPct" /t REG_SZ /d "\"%EXE_PATH%\"" /f >nul

if %errorlevel% neq 0 (
    echo Failed to add registry entry
    pause
    exit /b 1
)

echo.
echo ====================================
echo   Installation completed!
echo.
echo   SysMonitorPct has been added to
echo   Windows startup for all users.
echo.
echo   Location: %CURRENT_DIR%
echo.
echo   To start now, run SysMonitorPct.exe
echo ====================================
echo.
pause
