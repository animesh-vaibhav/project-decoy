@echo off
setlocal
set "SCRIPT_DIR=%~dp0"
for %%I in ("%SCRIPT_DIR%..") do set "PROJECT_ROOT=%%~fI"

cd /d "%PROJECT_ROOT%"
echo Running Project Decoy V5.0 Test Suite from "%PROJECT_ROOT%"...
pytest tests/ -v %*
endlocal
