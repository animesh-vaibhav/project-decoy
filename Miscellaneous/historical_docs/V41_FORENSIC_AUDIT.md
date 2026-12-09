# V4.1 Complete Forensic Baseline Audit (Stages 0–1)

**Branch**: `v4.1-architecture-navigation-visual-upgrade` (forked from V4.0 commit `f4756b5`)  
**Hardware Baseline**: HP EliteBook 6 G1a (`AMD Ryzen AI 7 350`, `AMD Radeon 860M`, `32 GB RAM`)  
**Unity / Python Environment**: `Unity 6000.6.3f1`, `URP 17.6.0`, Python `20 Hz` (`dt = 0.05 s`), `sota_pinn_nndo_v2.onnx`

---

## Quantified Failure Reproduction (`scratch/reproduce_v41_baseline.py`)

| Case | Scenario | Measured Baseline Output | Confirmed Root Cause |
| :--- | :--- | :--- | :--- |
| **1_SHALLOW_UI_PATROL_CLAMP_10.8M** | `seabed=11m, patrol, target_z=10.8m` | **`hits = 149` seabed contacts**, `clr = 0.17 m`, `end_err = 13.42 m` | `_generate_path_waypoints` blindly copied `target_state[2]`; `AUVDashboardController` presets clamped deep Z values (`42m`, `12m`) directly onto `10.8 m` just `0.2 m` above `11 m` seabed, scraping the seafloor/DVL & reef rocks. |
| **2_VERY_SHALLOW_5M_SURVEY** | `seabed=5m, survey, target_z=4.6m` | `z_max = 4.61 m` (`clr = 0.39 m`), `end_err = 3.36 m` | Zero bathymetry/terrain clearance floor or surface ceiling checks during path generation or waypoint validation. |
| **3_SHALLOW_STORM_WAYPOINT_FOSSEN** | `seabed=11m`, `(18,-10,4.5)`, `curr=1.43 m/s`, `H=3.0m` | **`end_err = 7.38 m` after `25 s`**, stuck in `PATH_FOLLOWING`, `max|rpy|=[21.1, 17.0, 51.6]°` | Underpowered lateral thrusters (`35 N/fan`) + shallow storm current/wave drag overload slow `heading_cos^2` speed scaling while `tau_d_hat` switches heading target repeatedly. |
| **4_SHALLOW_STORM_WAYPOINT_PINN** | Same shallow storm with `PINN ONNX` | **`end_err = 6.62 m` after `25 s`**, `max|rpy|=[26.8, 17.8, 48.4]°` | Same storm authority & course-switching bottleneck. |
| **5_ATTITUDE_PITCH_90_ATTEMPT** | Attitude command `target_pitch_deg = 90°` | Clamped to `45°` (`max=52.6°`) | Euler `J(eta)` `tan(theta)` singularity + `[-45°, 45°]` UI/backend clamp blocks genuine vertical (`+90°` sonar-up) orientation. |
| **Thruster Symmetry** | `VERT_FAN_POSITIONS` vs `SIDE_FAN_POSITIONS` | Vertical pods staggered diagonally (`Fwd-Top`, `Aft-Bot`) | Asymmetric placement does not form `4 circumferential sections × 90° × 2 fans` cylindrical symmetry when pitched vertical. |
| **DVL Hull Switching Bug** | Switch `HULL: ORIG REF` (`AUVVisualRig.cs`) | `dvlPodOrigin` disabled / detached | `DVL_4Beam_Emitter` was parented inside `enhancedOverlayRoot`, which `ApplyVariantState` hides (`SetActive(false)`) for `OriginalCutaway`. |
| **Original vs Ghost Swap** | `VisualVariant.GhostComparison` (`AUVVisualRig.cs`) | Original Tripo became Ghost; Enhanced stayed Solid | Inverted behavior: operational working UAV must be the semi-transparent live ghost while original reference (`AUV_Original`) renders solid. |
| **Searchlight Dark Surface** | `Dorsal_Searchlight` (`AUVVisualRig.cs` + shaders) | Surface & seabed dark under spotlight | (1) `Dorsal_Searchlight` rotated `11°` forward instead of downward; (2) `LightweightOcean.shader` & `SandySeabedCaustics.shader` omitted URP `GetAdditionalLight` evaluation! |
| **XYZ Vector & Pose Jitter** | `AUV_Telemetry_Client.cs` & `SimulationSessionManager.cs` | Discrete `20 Hz` stepping / 1-frame vector lag | Raw `20 Hz` snaps update once every ~3 render frames (`60 Hz`), while `UpdateEngineeringOverlays()` ran in `Update()` instead of `LateUpdate()`. |
| **Inspection Mode Sky & Lighting** | `EngineeringInspection` & `AUVVisualRig.cs` | Flat dark clear-color box, dark interior ribs | No daytime above-water coastal horizon layer (isolated from underwater camera) and insufficient diffused interior channel illumination. |
