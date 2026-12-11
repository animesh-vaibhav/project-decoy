@echo off
setlocal
set "BACKEND_DIR=%~dp0"
for %%I in ("%BACKEND_DIR%..") do set "PROJECT_ROOT=%%~fI"

set "NO_PAUSE=0"
if /I "%~1"=="--no-pause" set "NO_PAUSE=1"

set "PYTHONPATH=%PROJECT_ROOT%\backend;%PYTHONPATH%"
cd /d "%PROJECT_ROOT%"

echo ============================================================================
echo  Project Decoy V5.0 - Full Automated Tests + Model Validation Plots
echo  Root: "%PROJECT_ROOT%"
echo ============================================================================
echo.

echo [1/3] Running full pytest suite (tests/)...
pytest tests/ -v
if errorlevel 1 (
    echo.
    echo [FAILED] Pytest suite failed!
    if "%NO_PAUSE%"=="0" pause
    exit /b 1
)

echo.
echo [2/3] Generating Fossen 6-DOF validation metrics, tables, and plots...
python backend\models\fossen\validation\generate_plots.py
if errorlevel 1 (
    echo.
    echo [FAILED] Fossen validation plot generation failed!
    if "%NO_PAUSE%"=="0" pause
    exit /b 1
)

echo.
echo [3/3] Generating PINN ONNX validation metrics, tables, and plots...
python backend\models\pinn_onnx\validation\generate_plots.py
if errorlevel 1 (
    echo.
    echo [FAILED] PINN ONNX validation plot generation failed!
    if "%NO_PAUSE%"=="0" pause
    exit /b 1
)

echo.
echo ============================================================================
echo  SUCCESS: All tests passed and all Fossen/PINN figures + tables updated!
echo  Fossen plots : backend\models\fossen\validation\figures\
echo  PINN plots   : backend\models\pinn_onnx\validation\figures\
echo ============================================================================
if "%NO_PAUSE%"=="0" pause
endlocal
