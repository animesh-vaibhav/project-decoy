# Marine Digital Twin (6-DOF AUV DO-MPC + NDO + UKF + PINN)

Real-time cyber-physical marine digital twin combining a 6-DOF Fossen hydrodynamic Python backend with a URP Unity 3D underwater simulation and UI Toolkit dashboard.

## Directory Layout

- **Python Backend & ML Root**: `C:\Users\KIIT\Desktop\ML JUPYTER\project decoy`
  - `sota_auv_generator.py` — Unified 6-DOF Fossen physics, CTD ocean column (density, Medwin sound speed, dynamic viscosity), X-stern actuation, DRFM, RK4, and dataset synthesis.
  - `sota_interactive_backend.py` — Authoritative 20 Hz (`dt = 0.05 s`) simulation server (`AUVSimulationBackend`), dynamic UKF, NDO, DO-MPC, and UDP telemetry (`5005` Rx / `5006` Tx).
  - `train_pinn_nndo.py` — Original baseline PINN trainer.
  - `train_conditioned_pinn.py` — Physics-structured, OOD-conditioned `ConditionedFossenPINN` trainer & baseline comparator.
  - `train_pinn_kaggle.ipynb` — Kaggle GPU training notebook for full 250k-sample + augmented retraining.
  - `models/baseline/` — Immutable copy of original `sota_pinn_nndo.onnx`, `.onnx.data`, and `pinn_scalers.pt`.
  - `models/candidate/` — Backup copy of `sota_pinn_nndo_v2.onnx`.
  - `tests/test_backend.py` — Automated pytest suite (12 tests).
  - `docs/` — Permanent engineering documentation (`01_PROJECT_OVERVIEW.md` – `20_NEXT_STEPS.md`).
- **Unity Project Root**: `C:\Users\KIIT\Desktop\ML JUPYTER\project decoy\animesh vaibhav\decoy`
  - `Assets/AUV_Telemetry_Client.cs` — Thread-safe UDP client, exact NED-to-Unity transform, trajectory trail & propeller driver.
  - `Assets/Scripts/AUVVisualRig.cs` — Procedural 1:1 scale (`2.5 m x 0.32 m`) AUV hull, X-stern fins, shrouded propeller, dorsal strobe, spotlight, wake particles, waypoint & UKF markers.
  - `Assets/CameraOrbit.cs` — New Input System orbit/zoom + `Chase`, `PortSide`, `TopDown`, `FreeOrbit` presets.
  - `Assets/UI/` — UI Toolkit `AUVDashboard.uxml`, `AUVDashboard.uss`, `AUVTheme.tss`, `PanelSettings.asset`, `AUVDashboardController.cs`.
  - `Assets/Scenes/SampleScene.unity` — Underwater scene with sculpted bathymetric grid seabed, basalt formations, acoustic transponders, ocean surface, and URP post-processing.

## Running the Digital Twin

1. **Start Python Backend** (from `project decoy/`):
   ```powershell
   python sota_interactive_backend.py --controller fossen
   ```
   (Or pass `--controller pinn` to start in ONNX PINN mode; you can also switch live between `FOSSEN` and `PINN ONNX` from the Unity HUD.)

2. **Start Unity Simulation**:
   Open `animesh vaibhav\decoy` in Unity (`6000.6.3f1`), open `Assets/Scenes/SampleScene.unity`, and press **Play**.
   Verify the top status badge turns green: `BACKEND: CONNECTED (UDP 5005/5006)`.

3. **Run Tests**:
   ```powershell
   pytest -v
   ```
