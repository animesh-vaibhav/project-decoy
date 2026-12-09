# V4.1 Engineering Changelog

Branch: `v4.1-architecture-navigation-visual-upgrade` (branched from V4.0 `f4756b5`)

## `293651d` — V4.1 Stage 0–1: Forensic Baseline Audit & Failure Reproduction
- Created `v4.1-architecture-navigation-visual-upgrade` checkpoint without modifying V4.0 history.
- Audited and documented baseline shallow patrol seabed contacts (`149` hits), shallow storm stall errors (`7.38 m` / `6.62 m`), Euler gimbal clip at `+90°` pitch, and asymmetrical staggered `VERT_FAN_POSITIONS`.
- Recorded findings in `docs/V41_FORENSIC_AUDIT.md`.

## `ebd88fe` — V4.1 Stages 2–7: Bathymetry Planner, Symmetrical 8-Thrusters, Storm Recovery & Vertical Mode
- **`sota_auv_generator.py`**:
  - Preserved `MASS_DRY = 165.0 kg` while upgrading propulsion headroom (`MAX_AFT_RPM = 2500.0`, `SIDE_FAN_PER_UNIT_MAX = 52.0 N @ 2100 RPM`).
  - Rebuilt 8 side bays into exact 4 circumferential bays x `90°` (`45/135/225/315°`) x 2 axial rings `[+-0.42, +-0.215, +-0.215]` with tangent vectors (`[-z_s, +y_s] * sqrt(0.5)`), achieving `rank(B9) = 6`, `cond(B9) = 2.38`, and proportional torque/translation scaling preventing translational starvation.
  - Exported quaternion math utilities (`euler_to_quat`, `quat_to_rot`, `quat_to_euler`, `quat_mul`, `quat_attitude_error_body`).
- **`sota_interactive_backend.py`**:
  - Implemented `evaluate_seabed_depth`, `get_safe_depth_bounds`, and `plan_safe_waypoint` supporting flat, sloping, and uneven bathymetries plus coastal reef boulder obstacle exclusion (`waypoint_clamped_safe` telemetry flag bit `12`).
  - Integrated singularity-free quaternion kinematics (`q_bn`) and RK4 state propagation enabling full `+90°` Vertical Sonar-Up mode (`vertical_sonar_mode`, flag bit `11`) and UKF `c_th_safe` singularity guard.
  - Updated calm passive VBS hover trim (`<= 25 RPM` side bays, `0.0 RPM` aft) and storm transit/capture FSM (`PATH_FOLLOWING -> APPROACH -> CAPTURE -> HOLD <-> RECOVERY`).

## `81ae658` — V4.1 Stages 8–13: Unity Rig, Shaders, Interpolation, Lighting & Environments
- **`LightweightOcean.shader` & `SandySeabedCaustics.shader`**: Added URP `#pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS` and additional point/spot lighting evaluation.
- **`AUVVisualRig.cs`**:
  - Re-parented `DVL_4Beam_Emitter` onto `AUV_Digital_Twin` root so DVL beams persist across Original/Operational/Ghost hull swaps.
  - Swapped Ghost Comparison behavior so Original reference hull stays solid while Operational rig converts to cached semi-transparent `operationalGhostMat`.
  - Aligned 8 ducted fan pods to exact `4x90°x2` geometry; removed internal point light bulb hotspot in favor of diffused `Interior_LED_Channel_Top/Keel/Ring` light strips; repositioned downward `Dorsal_Searchlight` under forward skid `(0, -0.35, 0.70)`; scaled propulsion bubbles continuously by `|RPM/max|^1.35` (zero at idle/Inspection).
- **`AUV_Telemetry_Client.cs`, `SimulationSessionManager.cs`, `AUVDashboard.uxml`, `AUVDashboardController.cs`**:
  - Added timestamp-interpolated `20 Hz -> 60 Hz` pose application (`useRawPose = false` default) and `LateUpdate()` synchronized engineering vectors (`Raw`/`Interp` toggle).
  - Expanded environment enrichment (`EnsureCoastalEnvironmentLife`, `EnsureNormalSeaLife`, `EnsureDeepEnvironmentLife`) and placed `EnsureInspectionDaytimeBackdrop` strictly inside `EngineeringInspection` scene.
  - Added V4.1 dashboard controls (`SONAR-UP VERT`, `[-90..90]` pitch range, `HULL: ORIG+GHOST`, `POSE: INTERP`, Coastal `9.75 m` shallow depth cap and safe patrol presets).

## Final Commit — V4.1 Stage 14–16: Large Vertical & Post-Overshoot Storm Tuning, 56/56 Test Matrix & Documentation
- **`sota_interactive_backend.py`**: Prevented post-overshoot forward-surge divergence (`cos_factor = 0` when target >90° off nose, negative braking projection when `weathervaning_active` and `err_body[0] < -0.15`) and enabled physics-braked full-heave transit (`1.28 m/s` ceiling) for deep vertical dives/climbs (`> 2 m`).
- **`tests/test_v41_matrix.py`**: Added 16 parameterized V4.1 edge-case and acceptance tests; verified **56/56** full suite pass cleanly.
- **`docs/V41_*.md`**: Completed full 19-document V4.1 engineering audit and verification package.
