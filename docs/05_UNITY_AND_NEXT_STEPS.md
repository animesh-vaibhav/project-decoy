# 05 — Unity Scene, Rig, HUD & Decisions Log

## Unity Upgrades (`animesh vaibhav/decoy`)
- Removed dangling `[MISSING SCRIPT]` (`AUV_Mesh_Builder`) from `AUV_Digital_Twin`.
- Added `Assets/Scripts/AUVVisualRig.cs`: exact `2.5 m x 0.32 m` streamlined AUV aligned to `+Z` bow, `+X` starboard, `+Y` up; flush hull rings, 4x X-stern fins, shrouded 5-blade `Main_Propeller`, bow LED spotlight, pulsing dorsal strobe, wake particles, waypoint plumb line, and `UKF_Estimate_Marker`. Original Tripo mesh retained horizontally and toggleable via `HULL: AUV / CUTAWAY`.
- Added `Ocean_Environment` in `Assets/Scenes/SampleScene.unity`: sculpted `240 m x 240 m` bathymetric grid seabed (`y = -75 m`), 16 basalt formations, 3 acoustic transponders, `Ocean_Surface` (`y = 0 m`), soft `Marine_Snow`, and ACES/Bloom/ColorAdjustments URP `SampleSceneProfile.asset`.
- Replaced clipped IMGUI `OnGUI()` with UI Toolkit (`Assets/UI/AUVDashboard.uxml`, `.uss`, `AUVTheme.tss`, `PanelSettings.asset`, `AUVDashboardController.cs`) featuring live `FOSSEN`/`PINN ONNX` switching, `RESET`, guidance/current/CTD/DRFM sliders, camera presets (`CHASE`, `PORT`, `TOP`, `ORBIT`), and `RAW POSE` / `UKF` / `CUTAWAY` toggles.

## Key Engineering Decisions & Next Steps
- **Unity Project Location**: Retained `animesh vaibhav/decoy` as the single Unity root because Unity Editor (`PID 7440`) holds active locks during live sessions; move `animesh vaibhav/decoy` -> `unity/` only when Unity Editor is closed.
- **Legacy Datasets**: Preserved `sota_auv_dataset.h5`, `sota_auv_dataset.csv`, and `animesh vaibhav/sota_auv_dataset.csv` untouched.
- **Recommended Next Steps**:
  1. Run `train_pinn_kaggle.ipynb` on Kaggle GPU (`60` epochs, `250k` rows) for maximum PINN precision.
  2. Add full X-stern fin deflection & tunnel-thruster constrained allocation mode inside `sota_interactive_backend.py` alongside generalized wrench DO-MPC.
  3. Extend `tests/` with asynchronous sensor-rate drop/latency tests (DVL 5 Hz / USBL 1 Hz / IMU 20 Hz).
