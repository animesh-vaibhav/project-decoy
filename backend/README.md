# Project Decoy Python Backend (`backend/`)

The Python backend is the authoritative `20 Hz` (`dt = 0.05 s`) physics, state estimation, guidance, control, and PINN ONNX inference engine for Project Decoy.

## Package Layout (`backend/decoy_backend/`)
| Module | Responsibility |
| :--- | :--- |
| `main.py` | CLI entry point (`--controller fossen|pinn`) and `20 Hz` real-time UDP loop |
| `configuration/parameters.py` | Vehicle inertia, hydrodynamics, propulsion limits, CTD defaults, UDP ports, obstacle coordinates |
| `communication/udp_bridge.py` | Bidirectional UDP (`5005` JSON RX, `5006` 42-float TX, `5007` 14-float TX) |
| `physics/math_utils.py` | Quaternions, `SO(3)` error map, angle wrapping, CTD density/viscosity/Medwin sound speed |
| `physics/fossen_dynamics.py` | Fossen 6-DOF `M(rho)`, `C(nu)`, `D(nu)`, `g(eta)`, Airy waves, `rk4_step` |
| `physics/propulsion.py` | 9-unit propulsion (`B_EIGHT_THRUSTERS`), aft prop, tunnel thruster, X-stern fins, allocator |
| `control/do_mpc_controller.py` | Position (ILOS/Capture/Hold), Velocity, `SO(3)` Attitude, and 6-axis Manual fly-by-wire modes |
| `navigation/guidance_planner.py` | Terrain bathymetry (`flat`/`sloping`/`uneven`), safe depth bounds, obstacle detours, Patrol/Survey paths |
| `estimation/ukf_observer.py` | Vectorized 25-sigma-point 12-DOF UKF + high-pitch `SO(3)` observer handoff |
| `estimation/disturbance_observer.py` | Calibrated anti-windup NDO (`tau_d_hat = z + L * M * nu`) |
| `sensors/acoustic_drfm.py` | DRFM acoustic decoy spoofing (`delta_tau`, `delta_f`) and 12-DOF sensor noise |
| `ml_inference/pinn_onnx_runtime.py` | ONNX Runtime CPU inference, SPD validation, `tau_diag_ref` residual isolation, `±35°` OOD gate |
| `simulation/backend.py` | `AUVSimulationBackend` orchestrator wiring all subsystems |
| `simulation/dataset_generator.py` | Offline 250k-row × 56-column HDF5/CSV dataset synthesis |

## Models (`backend/models/`)
- [fossen/](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/backend/models/fossen/ABOUT.md) — Fossen 6-DOF documentation, parameters, and validation suite.
- [pinn_onnx/](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/backend/models/pinn_onnx/ABOUT.md) — Conditioned PINN v2 (`sota_pinn_nndo_v2.onnx`), v1 baseline, training scripts, manifest, and validation suite.

## Running (Click-to-Run & CLI)
Double-click directly inside `backend/` or run from any terminal:
- [`backend/run_backend.bat`](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/backend/run_backend.bat) — Start the `20 Hz` Python simulation backend (`pinn` default, or `run_backend.bat fossen`)
- [`backend/run_tests_and_plots.bat`](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/backend/run_tests_and_plots.bat) — Run the full `pytest` suite and regenerate all Fossen & PINN ONNX validation plots and tables

```powershell
pip install -r backend/requirements.txt
backend\run_backend.bat pinn
backend\run_tests_and_plots.bat
```
