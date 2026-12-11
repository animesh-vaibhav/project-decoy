# Launch & Maintenance Scripts (`scripts/`)

All scripts resolve paths relative to the repository root (`%~dp0..`) so they run identically regardless of your terminal's working directory:

| Script | Purpose | Usage |
| :--- | :--- | :--- |
| `run_backend.bat` | Launch the 20 Hz Python backend (`pinn` default or `fossen`) | `scripts\run_backend.bat` or `scripts\run_backend.bat fossen` |
| `run_backend.ps1` | PowerShell backend launcher | `.\scripts\run_backend.ps1 -Controller pinn` |
| `run_tests.bat` | Run the complete `pytest` verification suite (`82` tests) | `scripts\run_tests.bat` |
| `run_validation.bat` | Regenerate Fossen & PINN ONNX validation metrics and plots | `scripts\run_validation.bat` |
| `unity_live_verify/V42LiveVerify.cs` | Live Unity Play Mode scene/biome/telemetry verifier | Invoked via `unity command script run` |

For Explorer double-click convenience directly inside `backend/`, use [`backend/run_backend.bat`](../backend/run_backend.bat) and [`backend/run_tests_and_plots.bat`](../backend/run_tests_and_plots.bat).
