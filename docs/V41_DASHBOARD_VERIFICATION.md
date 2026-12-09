# V4.1 Dashboard Control Verification Matrix

**Files**: [AUVDashboard.uxml](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/animesh%20vaibhav/decoy/Assets/UI/AUVDashboard.uxml), [AUVDashboardController.cs](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/animesh%20vaibhav/decoy/Assets/UI/AUVDashboardController.cs), [AUV_Telemetry_Client.cs](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/animesh%20vaibhav/decoy/Assets/AUV_Telemetry_Client.cs)

---

## Verified Control Surface
| Control Group | Control / Widget | Backend Field / Visual Target | Verification |
| :--- | :--- | :--- | :--- |
| **Title & Status** | `MARINE DIGITAL TWIN V4.1`, `lblEnvelope` | `UDP 5005/5006 LOCKED`, `HOLD / APPROACH / VERT SONAR / SAFE CLR / INSPECT LAB` | Verified live across all 4 scenes |
| **Guidance Modes** | `POS`, `VEL`, `ORIENT`, `MANUAL 6DOF` + Dual Joysticks | `guidance_mode` in JSON + `ManualInputController` | Tested via UDP & unit tests (`test_attitude_and_manual_six_axis_modes`, `test_velocity_guidance_mode`) |
| **Path & Vertical** | `WAYPOINT`, `PATROL LOOP`, `SURVEY GRID`, `CFG: 8-FAN/4-FAN`, **`SONAR-UP VERT`** | `path_mode`, `actuator_config`, **`vertical_sonar_mode`** | `v41_vertical_sonar_up.png` + `test_v41_vertical_sonar_up_maneuver_and_translation` |
| **Shallow Presets** | `ORIGIN`, `PATROL`, `SURVEY` + `CoastalShowcase` slider max `9.75 m` | Clamped away from `11 m` seabed floor (`4.2–5.2 m`) | Verified zero seabed strikes |
| **Model & Sensor** | `HULL: CUTAWAY / ORIG REF / CLOSED / ORIG+GHOST / SIDE x2`, `DVL: ON/OFF` | `AUVVisualRig.SetVariant` with root-attached `DVL_4Beam_Emitter` | `v41_coastal_ghost_dvl_searchlight.png` (`OrigSolid=True, WorkGhostActive=True, DvlAttached=True`) |
| **Lighting Suite** | `BOW SPOT`, `INTERIOR`, `UNDERSIDE`, `SEARCH`, `STEALTH/EXPLORE/INSPECT`, Intensity slider | `SetLightingToggles` + shader `GetAdditionalLight` | Verified seabed searchlight cone in `v41_coastal_searchlight_clean.png` |
| **Pose Sync & Mode** | `POSE: INTERP / RAW 20Hz`, `FOSSEN` / `PINN ONNX`, `PAUSE`, `RESET`, Scene Switchers | `useRawPose` interval lerp, `controller_mode`, `SimulationSessionManager` | Confirmed live switching `SampleScene -> CoastalShowcase -> DeepUnderwater -> EngineeringInspection` |
