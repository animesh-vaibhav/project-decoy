# Marine Digital Twin V3.4 (6-DOF AUV DO-MPC + NDO + UKF + ONNX PINN)

Real-time cyber-physical marine engineering digital twin combining an authoritative 6-DOF Fossen/PINN Python simulation backend with a multi-part CAD-grade URP Unity 3D vehicle visualization, GPU Gerstner ocean shader, shallow coastal bay environment, and `1280×720` tabbed UI Toolkit engineering dashboard.

## Directory Layout

- **Python Backend & ML Root**: `.` (`C:\Users\KIIT\Desktop\ML JUPYTER\project decoy`)
  - [sota_auv_generator.py](sota_auv_generator.py) — Unified 6-DOF Fossen physics (`M`, `C`, `D`, `g`), CTD ocean column (UNESCO density, Medwin sound speed, dynamic viscosity), Airy surface wave forces, 5-propulsor allocation (`1` rear + `4` individual side ducted fans) + X-stern fins, DRFM decoy math, and RK4 integration.
  - [sota_interactive_backend.py](sota_interactive_backend.py) — Authoritative 20 Hz (`dt = 0.05 s`) simulation server (`AUVSimulationBackend`), vectorized 25-sigma-point midpoint UKF, Nonlinear Disturbance Observer (NDO), position-hold & velocity-tracking DO-MPC, and bidirectional UDP (`5005` Rx JSON / `5006` Tx `42f` `168`-byte telemetry).
  - [train_conditioned_pinn.py](train_conditioned_pinn.py) & [models/](models/) — Conditioned Fossen PINN trainer, preserved baseline ONNX checkpoint (`models/baseline/sota_pinn_nndo.onnx`), and candidate (`sota_pinn_nndo_v2.onnx`).
  - [tests/test_backend.py](tests/test_backend.py) — Automated `pytest` verification suite (`17` unit + UDP tests).
  - [docs/](docs/) — Engineering documentation (`01_`–`27_`), including [docs/26_ORIGINAL_VEHICLE_RECONSTRUCTION.md](docs/26_ORIGINAL_VEHICLE_RECONSTRUCTION.md) and [docs/27_CONTROL_AUDIT_TABLE.md](docs/27_CONTROL_AUDIT_TABLE.md).
- **Unity Project Root**: `animesh vaibhav/decoy` (`Unity 6000.6.3f1`, URP `17.6.0`, New Input System `1.20.0`)
  - `Assets/Scripts/AUVMasterworkMeshes.cs` & `Assets/Scripts/AUVVisualRig.cs` — Multi-part 6-zone CAD-grade AUV (`2.5 m × 0.63 m` beam) with procedural `512×512` normal-mapped composite PBR shell, cutaway/closed cover toggle, clear `Rho-C` dome + 9 cupped acoustic horns, pill-tank VBS bladder + CNC IMU + gimbaled 4-beam DVL, 4 LiPo cells + Sony PCM-D50 PCB + SubConn connectors, 4 flush side ducted fans, copper motor, NACA X-stern fins, Kort shroud + 6-blade skewed bronze propeller, buoyant dual-layer wake bubbles, and `LOD1` distance hull.
  - `Assets/Prefabs/Original/AUV_Original.prefab` — Preserved original Tripo reference prefab (selectable live via `HULL: TRIPO REF` or compared in `Assets/Scenes/VisualLab/VehicleComparison.unity`).
  - `Assets/Shaders/LightweightOcean.shader` & `Assets/Scripts/OceanWaveSurface.cs` — GPU 4-wave Gerstner displacement, Snell's-window underwater optics, caustics, crest/shoreline foam, and `LOW / MED / HIGH` quality tiers.
  - `Assets/AUV_Telemetry_Client.cs` — Thread-safe `42f` UDP client, smooth visual interpolation, configurable pooled 3D breadcrumb trajectory dots (`Engineering / Cinematic / Hidden`), and predicted Bezier target arc.
  - `Assets/CameraOrbit.cs` — Smooth-damped `Orbit`, `Follow`, `Side`, `Top`, `Rear`, `Underwater`, `Cutaway`, and `Bow` camera modes with RMB orbit, MMB/Shift+RMB pan, scroll zoom, Focus, and Reset.
  - `Assets/UI/` — `1280×720` tabbed UI Toolkit dashboard (`GUIDANCE | OCEAN | SONAR | VIEW/RIG`), `Pause/Resume`, environmental presets, Requested vs. Actual readouts, and `3` live `Painter2D` sparklines.
  - `Assets/Scenes/` — Open-ocean `SampleScene.unity`, sunlit shallow bay `CoastalShowcase.unity`, `VisualLab/VehicleComparison.unity`, and `VisualLab/BubbleWakeLab.unity`.

## Quick Start & Reproducible Startup Procedure

1. **Install Python Dependencies** (`numpy`, `onnxruntime`, `filterpy`, `pytest`):
   ```powershell
   pip install numpy onnxruntime filterpy pytest
   ```
2. **Verify Backend Tests**:
   ```powershell
   pytest tests/test_backend.py -v
   ```
3. **Start the Authoritative Python Backend**:
   ```powershell
   python sota_interactive_backend.py --controller fossen
   ```
   *(Pass `--controller pinn` to boot in ONNX PINN mode, or toggle live between `FOSSEN` and `PINN ONNX` in Unity.)*
4. **Launch Unity Simulation**:
   - Open `animesh vaibhav/decoy` in Unity `6000.6.3f1`, open `Assets/Scenes/SampleScene.unity`, and press **Play**.
   - Confirm the top status pill turns green (`UDP 5005/5006 LOCKED`) and displays `~20 Hz | ~3.6–4.0 ms`.
   - Use **VIEW/RIG → QUAL: LOW / MED / HIGH** to match target laptop headroom (tested at `1280×720` on HP EliteBook 6 G1a, `32 GB` RAM, integrated AMD Radeon graphics).
