# V3.5 CURRENT PROJECT AUDIT (`v3.4-current-presentation`)

**Audited Baseline**: Tag `v3.4-current-presentation` (`c85ba85`) on branch `v3.5-realism-interaction`  
**Workspaces**:
- Python / ML / Docs Root: `C:\Users\KIIT\Desktop\ML JUPYTER\project decoy`
- Unity Project Root: `C:\Users\KIIT\Desktop\ML JUPYTER\project decoy\animesh vaibhav\decoy` (`Unity 6000.6.3f1`, URP `17.6.0`, Pipeline `1.0.1`, New Input System `1.20.0`)

---

## 1. Existing Strengths
- **Authoritative 6-DOF Python Backend (`sota_interactive_backend.py` & `sota_auv_generator.py`)**: Clean single-source RK4 physics engine (`20 Hz`, `dt = 0.05 s`), vectorized 25-sigma-point midpoint UKF (`3.562 ms/step` Fossen, `3.958 ms/step` PINN), Nonlinear Disturbance Observer (`tau_d_hat`), UNESCO seawater density / Medwin sound speed / viscosity CTD physics, Airy wave forcing, and verified `17 / 17` pytest coverage.
- **Working ONNX PINN Models**: Validated baseline (`sota_pinn_nndo.onnx`) and conditioned (`sota_pinn_nndo_v2.onnx`, `0.665 ms/call`, residual norm `0.0443`), selectable live from Unity without restarting the backend.
- **Bespoke Multi-Part AUV Baseline (`AUVVisualRig.cs` & `AUVMasterworkMeshes.cs`)**: Already replaced Tripo's `349,646`-poly mesh as default active hull (`AUV_Original.prefab` preserved intact), reducing active scene triangles by ~44%.
- **UI Toolkit HUD Foundation**: Clean tabbed layout (`GUIDANCE | OCEAN | SONAR | VIEW/RIG`) at `1280×720` with live `Painter2D` sparkline charts.

---

## 2. Visual Weaknesses
1. **Interior Cutaway Lighting & Specular Hotspot (`SampleScene.unity`)**: `Cutaway_Fill_Light` (`intensity 1.45`) produces a bright circular glare hotspot on the curved VBS vessel / Sony PCM recorder (`v34_live_samplescene.png`), while outer hull flanks drop into near-black silhouette in deep water.
2. **Cartoony Ocean Surface Caustics (`LightweightOcean.shader`)**: `EvaluateCausticWeb()` uses intersecting low-frequency `sin/cos` waves producing visible diamond/rectangular grid tiles on the water surface when viewed from below (`v34_live_coastal_fixed.png`), instead of organic Voronoi/multi-octave water ripples and crisp directional sunlight streaks.
3. **Stark Primitive Coastal Props (`CoastalShowcase.unity`)**: `Coastal_Reef_Rocks` are uniform dark grey `PrimitiveType.Sphere` ovals sitting cleanly on a flat untextured sandy plane (`v34_live_coastal_fixed.png`), reducing underwater bay realism.
4. **Wake Bubble & Trajectory Dot Scale Close-Up (`v34_live_rear_view.png`)**: In `Rear` camera preset, unlit `Trail_Dot` spheres (`Trail_Dot_*`) render as flat bright cyan circles near the lens right alongside rim-lit specular bubbles, creating mixed visual styles.

---

## 3. Geometry Problems
1. **Side Ducted Fan Placement Mismatch**: In `AUVVisualRig.cs`, all 4 side fans (`Port_Fwd/Aft`, `Stbd_Fwd/Aft`) are placed at `z = -0.22` and `z = -0.49` (both aft of CG `z = 0.0`), leaving a large gap forward and crowding Zone 4. Furthermore, their housings protrude past `R = 0.315 m` without smoothly flared hull-integrated aerodynamic cowling tunnels.
2. **Cutaway Sub-Assembly Primitive Looks**: Several interior components (`ESC_Controller_Module`, `FOG_IMU_Chassis`, `Guide_Vane_1..4`, `Hydrophone_Pylon`) remain sharp un-chamfered `PrimitiveType.Cube` / `Cylinder` blocks instead of smoothly beveled/lathed CAD geometry.
3. **Hull Open/Closed Edge Seam**: `Hull_Starboard_Shell` and `Hull_Port_Cover` meet at a flat radial plane at `114°` / `246°` without a stepped gasket/machined latch lip.

---

## 4. Missing Components & Actuation Inconsistency
1. **Thruster Allocation Matrix Discrepancy (`sota_auv_generator.py` vs Unity)**:
   - `sota_auv_generator.py` computes differential forward/aft side fan RPMs (`rpm_fwd`, `rpm_aft`) assuming symmetric `±0.55 m` lever arms around CG and adds an arbitrary unmodeled vertical assist (`tau_actual[2] += clip(tau_des[2], ...)`), rather than deriving the full `6 × 5` effectiveness matrix `B = [d_i; r_i × d_i]` directly from the true 3D mounting coordinates and thrust axes of all 5 thrusters (+ 4 X-stern fins + VBS).
2. **Missing Environments (`Part 4`)**: Currently only 2 playable environments exist (`SampleScene.unity` Open Ocean and `CoastalShowcase.unity` Shallow Sea). **Deep Underwater** and **Engineering Inspection** scenes are missing.
3. **Missing Orientation & 6-Axis Manual Controls (`Part 7`)**: Python `apply_ui_payload` & `compute_do_mpc` do not accept `target_roll`, `target_pitch`, `target_yaw`, or `6-axis` manual wrench/rate inputs (`guidance_mode = "attitude" | "manual"`). No direct numerical inputs (`FloatField`), rotary/pad controls, or keyboard/gamepad bindings exist.
4. **Missing Presentation vs Engineering Toggle & Record/Replay (`Part 12`)**: No 1-click fullscreen clean showcase mode vs full telemetry mode, and no telemetry recording/replay tool.

---

## 5. Control, Scene-Management & Dashboard Problems
1. **State Loss Across `SceneManager.LoadScene`**: `AUV_Telemetry_Client` and `AUVDashboardController` live inside each scene GameObject, so loading `CoastalShowcase` tears down and rebinds UDP `5006`, wipes `Painter2D` chart history, resets UI toggles (`PINN`, `4 FANS`, quality tier, trail style), and briefly drops packets.
2. **Unconnected Orientation / Manual Path**: Users cannot command Roll, Pitch, or Yaw directly from the HUD, nor drive the AUV manually via keyboard (`WASD/QE/Arrows`) or connected gamepad (`UnityEngine.InputSystem.Gamepad`).
3. **Polar Current Controls Missing from UI**: Backend supports `current_speed` + `current_dir_deg`, while the UI still exposes raw Cartesian `current_vx / current_vy` only without speed + compass heading readouts or numerical input fields.

---

## 6. Code-Quality & Performance Problems
1. **URP GPU Resident Drawer (`BatchRendererGroup`) Runtime Error**: `Assets/Settings/PC_RPAsset.asset` has `m_GPUResidentDrawerMode: 1`, `m_MainLightShadowmapResolution: 2048`, `m_ShadowCascadeCount: 4`, and `m_SoftShadowQuality: 3`. During `CoastalShowcase` dynamic scene load (`v34_live_coastal_fixed.png` run, `seq 64–65`), `BatchRendererGroup` logged two `<null>` `MaterialID` errors (`Plane` / `Sphere`) under `SHADOWCASTER`. High shadow cascades + 2048 maps also waste integrated GPU budget.
2. **Draw Call & Hierarchy Spread**: Live Play Mode runs `drawCalls: 291`, `triangles: 302,043`, `cpuFrameTimeMs: 16.30 ms` at `1280×720`. Merging static interior rack/frame sub-meshes and disabling `GPUResidentDrawer` in favor of SRP Batcher (`m_UseSRPBatcher: 1`) will cut draw calls and eliminate runtime `BatchRendererGroup` errors.
3. **Root Folder Clutter**: Python scripts, training scripts, datasets, `.onnx` files, and `Gemini_Generated_Image_*.png` schematics sit mixed together at workspace root; however Unity paths and `.gitignore` rules require keeping root Python entrypoints cleanly linked if reorganized (`README.md` / imports).

---

## 7. Git History Findings on Shallow-Sea Switching
- Searched `Assets/`, `docs/`, and `_Recovery/` (`0.unity`, `0 (1).unity`): Early baselines (`docs/05_UNITY_AND_NEXT_STEPS.md`, `_Recovery/0.unity`) contained only the single open-ocean `Bathymetric_Seabed` at `-75 m`. The **Coastal / Shallow-Sea** environment (`Assets/Scenes/CoastalShowcase.unity` with `Sandy_Coastal_Seabed` at `-11 m` and `OPEN OCEAN / COASTAL BAY` scene switch) was introduced in V3.3 (`docs/23_PRESENTATION_AUDIT.md`, `docs/25_PRESENTATION_CHANGELOG.md`) via `SceneManager.LoadScene()`, without a persistent `DontDestroyOnLoad` simulation manager across scenes. V3.5 will elevate this into a **persistent 4-scene architecture** (`Open Ocean`, `Shallow Sea`, `Deep Underwater`, `Engineering Inspection`) preserving UDP connection, backend state, controller mode, and UI state seamlessly across switches.
