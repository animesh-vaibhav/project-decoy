# Marine Digital Twin V3.9 Changelog

**Branch**: `v3.9-dynamics-stability` (forked from V3.8 `3711ce6`)

## Summary of Engineering Changes
- **Physics & Actuators (`sota_auv_generator.py`, `sota_interactive_backend.py`)**:
  - Aligned equatorial horizontal side ducted fans at `z = Z_G` (`0` parasitic sway-roll moment).
  - Added full-rank `B_EIGHT_THRUSTERS` (`6x8`: 4 horizontal + 4 vertical hull ducted fans, `rank = 5 -> 6` combined with aft prop & fins) alongside legacy `4fan` selector, removing phantom hover heave forces.
  - Added aft X-stern & Kort shroud weathervane restoring/flow damping opposing Munk pitch/yaw instability above `0.94 m/s`.
  - Repaired `manual` (+/-1.0 surge gimbal inversion), `velocity` (Earth-frame `z_dot` trim eliminating sway sink), and `attitude` (independent R/P/Y integral+derivative tracking).
  - Added Adaptive ILOS outer guidance + automated `patrol` perimeter & `survey` lawnmower trajectories.
  - Added waterline partial-submergence hydrostatics (`z <= 0.16 m`), solid seabed normal/friction boundary (`seabed_depth_m - 0.17 m`), `inspection_mode` isolation, and port `5007` (`14f`) extended telemetry stream.
- **Unity Digital Twin & Dashboard (`Assets/`)**:
  - Added dual-port UDP receiver (`5006` `42f` + `5007` `14f`), per-scene `seabedDepthM` & `inspectionMode` sync, solid seabed `MeshCollider` guards, and unsmoothed `useRawPose = true` startup default.
  - Fixed `AUVVisualRig` zero-RPM bubble emission floor bug and added **5-way variant cycling** (`Cutaway`, `Original`, `Closed`, `Ghost Overlay`, `Side-by-Side`), independent `Bow Spot / Interior / Underside` lighting switches, and `SetInspectionIsolation`.
  - Upgraded `AUVDashboard.uxml/.uss/.cs` with `WAYPOINT/PATROL/SURVEY` + `8-FAN/4-FAN` controls, **Dual Virtual Joysticks**, interactive `Painter2D` **Acoustic Sonar Scope**, `ENG/SHOW` UI mode toggle, and logical reset buttons.
- **Verification**:
  - Created `tests/test_v39_matrix.py` (10 tests) + preserved `tests/test_backend.py` (18 tests) -> **28/28 pytest passed**.
  - Verified live Unity Play Mode across `SampleScene`, `EngineeringInspection`, and `CoastalShowcase` (`57–68 FPS`, `20 Hz` lock, zero errors).
