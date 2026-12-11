@echo off
setlocal
set "SCRIPT_DIR=%~dp0"
for %%I in ("%SCRIPT_DIR%..") do set "PROJECT_ROOT=%%~fI"

cd /d "%PROJECT_ROOT%"
echo Reproducing Fossen 6-DOF validation figures and tables...
python backend\models\fossen\validation\generate_plots.py
if errorlevel 1 exit /b 1

echo Reproducing PINN ONNX validation figures and tables...
python backend\models\pinn_onnx\validation\generate_plots.py
if errorlevel 1 exit /b 1

echo All model validation artifacts regenerated successfully.
endlocal
