@echo off
setlocal
set "SCRIPT_DIR=%~dp0"
for %%I in ("%SCRIPT_DIR%..") do set "PROJECT_ROOT=%%~fI"

set "CONTROLLER=%~1"
if "%CONTROLLER%"=="" set "CONTROLLER=pinn"

set "PYTHONPATH=%PROJECT_ROOT%\backend;%PYTHONPATH%"
cd /d "%PROJECT_ROOT%"
echo Starting Project Decoy V5.0 Backend (controller=%CONTROLLER%) from "%PROJECT_ROOT%"...
python -u -m decoy_backend.main --controller %CONTROLLER%
endlocal
