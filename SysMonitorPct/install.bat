@echo off
setlocal EnableExtensions

net session >nul 2>&1
if errorlevel 1 (
    echo ERROR: Administrator privileges are required.
    pause
    exit /b 1
)

set "SERVICE_NAME=SysMonitorPct"
set "CURRENT_DIR=%~dp0"
set "EXE_PATH=%CURRENT_DIR%SysMonitorPct.exe"
set "TARGET_EXE=%CURRENT_DIR%parentcontrol\parentcontrol.exe"

if not exist "%EXE_PATH%" (
    echo ERROR: SysMonitorPct.exe not found: %EXE_PATH%
    pause
    exit /b 1
)

if not exist "%TARGET_EXE%" (
    echo ERROR: parentcontrol.exe not found: %TARGET_EXE%
    pause
    exit /b 1
)

echo Removing legacy HKLM Run startup entry...
reg delete "HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Run" /v "%SERVICE_NAME%" /f >nul 2>&1

sc.exe query "%SERVICE_NAME%" >nul 2>&1
if not errorlevel 1 (
    echo Removing existing SysMonitorPct service...
    sc.exe stop "%SERVICE_NAME%" >nul 2>&1
    ping -n 3 127.0.0.1 >nul
    taskkill /f /im "SysMonitorPct.exe" >nul 2>&1
    taskkill /f /im "parentcontrol.exe" >nul 2>&1
    ping -n 3 127.0.0.1 >nul
    sc.exe delete "%SERVICE_NAME%" >nul 2>&1
    ping -n 3 127.0.0.1 >nul
)

echo Creating Windows Service...
sc.exe create "%SERVICE_NAME%" ^
    binPath= "\"%EXE_PATH%\" --service" ^
    start= auto ^
    obj= LocalSystem ^
    DisplayName= "ParentControl Guard Service"
if errorlevel 1 (
    echo ERROR: Failed to create the service.
    pause
    exit /b 1
)

sc.exe description "%SERVICE_NAME%" "Monitors ParentControl and restores the interactive-session agent and client."
sc.exe failure "%SERVICE_NAME%" reset= 86400 actions= restart/5000/restart/5000/restart/30000
sc.exe failureflag "%SERVICE_NAME%" 1

echo Starting service...
sc.exe start "%SERVICE_NAME%"
if errorlevel 1 (
    echo ERROR: Failed to start the service.
    pause
    exit /b 1
)

echo.
echo ====================================
echo   Installation completed.
echo.
echo   Service: %SERVICE_NAME%
echo   Binary:  %EXE_PATH%
echo   Mode:    --service
echo ====================================
echo.
pause
