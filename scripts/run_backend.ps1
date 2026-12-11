param(
    [ValidateSet("fossen", "pinn")]
    [string]$Controller = "pinn"
)

$ScriptDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$ProjectRoot = Split-Path -Parent $ScriptDir
$env:PYTHONPATH = Join-Path $ProjectRoot "backend"

Push-Location $ProjectRoot
try {
    Write-Host "Starting Project Decoy V5.0 Backend (controller=$Controller) from $ProjectRoot..."
    python -u -m decoy_backend.main --controller $Controller
}
finally {
    Pop-Location
}
