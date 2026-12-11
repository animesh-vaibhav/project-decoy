# V3.9 Propulsion RPM & Motion Accuracy Audit

**Audited Code**: `sota_auv_generator.py::estimate_aft_rpm_from_surge`, `allocate_actuators`, `AUV_Telemetry_Client.cs`, `AUVVisualRig.cs`

## 1. Main Propeller & Ducted Fan RPM Model
- **Aft Propeller (`estimate_aft_rpm_from_surge`)**: `required_prop = desired_surge_n + 1.2 * u_rel * |u_rel|`; stiction deadband `< 0.20 N` returns exact `0.0 RPM`, eliminating false `9–14 RPM` wave flicker at hover; clamped cleanly to `[-2200, 2200] RPM`.
- **4x Horizontal Side Fans & 4x Vertical Hull Fans**: Linear thruster-to-RPM scaling `f_cmd / 35.0 * 1800.0` (`[-1800, 1800] RPM`), zeroed below `0.05 N`.
- **Observed Steady-State Validation**:
  - Calm equilibrium: `0.0 RPM` across aft prop, 4H side fans, and 4V vertical fans.
  - `manual_surge = +1.0` (`u = +2.75 m/s`): `aft_rpm = +1239.9 RPM`.
  - `manual_surge = -1.0` (`u = -2.75 m/s`): `aft_rpm = -1239.9 RPM`.
  - Pure Sway `+1.2 m/s`: horizontal side fans drive lateral velocity cleanly with Earth-frame depth hold (`0.00 m` sink).

## 2. Wake & Micro-Bubble Visual Sync (`AUVVisualRig.cs`)
- Fixed previous particle emission floor bug (`Mathf.Clamp(..., 2f, 45f)`) so `fineMistPs` and `wakePs` emit **0 particles/sec** whenever `|currentAftRpm| <= 25 RPM` or when `inspectionModeIsolated` is active.
