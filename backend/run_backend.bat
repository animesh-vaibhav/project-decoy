@echo off
setlocal
set "BACKEND_DIR=%~dp0"
for %%I in ("%BACKEND_DIR%..") do set "PROJECT_ROOT=%%~fI"

set "CONTROLLER=%~1"
if "%CONTROLLER%"=="" set "CONTROLLER=pinn"

set "PYTHONPATH=%PROJECT_ROOT%\backend;%PYTHONPATH%"
cd /d "%PROJECT_ROOT%"

echo ============================================================================
echo  Project Decoy V5.0 - Real-Time 20 Hz Simulation Backend (%CONTROLLER%)
echo  UDP RX: 5005   ^|   UDP TX Primary: 5006   ^|   UDP TX Extended: 5007
echo ============================================================================
echo.
python -u -m decoy_backend.main --controller %CONTROLLER%
set "EXIT_CODE=%errorlevel%"
if not "%~2"=="--no-pause" pause
endlocal & exit /b %EXIT_CODE%
