# Marine Digital Twin V4.2 — Physics, Control, Propulsion & Navigation Guide

---

## 1. Fossen 6-DOF Rigid-Body & Hydrodynamic Model

Implemented identically across [sota_auv_generator.py](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/sota_auv_generator.py) and [sota_interactive_backend.py](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/sota_interactive_backend.py):

$$\mathbf{M}(\rho)\dot{\boldsymbol{\nu}} + \mathbf{C}(\boldsymbol{\nu}, \boldsymbol{\nu}_r, \rho)\boldsymbol{\nu} - \mathbf{D}(\boldsymbol{\nu}_r, \rho, \mu)\boldsymbol{\nu}_r + \mathbf{g}(\boldsymbol{\eta}, \rho, \Delta V_{\text{VBS}}) = \boldsymbol{\tau}_{\text{act}} + \boldsymbol{\tau}_{\text{dist}} + \boldsymbol{\tau}_{\text{wave}}$$

*(Note: `compute_damping()` returns negative dissipative forces `-|d| * nu_r`, hence `+ d_forces` in `_plant_derivatives_quat()`.)*

### Vehicle Physical Parameters (`sota_auv_generator.py`)

| Constant | Value | Meaning & Origin |
| :--- | :--- | :--- |
| `MASS_DRY` | `165.0 kg` | Rigid-body dry mass (preserved unmodified across V3.x–V4.2) |
| `VOLUME_BASE` | `0.161 m^3` | Base displaced hull volume (~neutral buoyancy in `1025 kg/m^3` seawater) |
| `LENGTH` / `DIAMETER` | `2.5 m` / `0.32 m` | Torpedo hull length and cylinder diameter (`HULL_RADIUS_M = 0.16 m`) |
| `Z_G` / `Z_B` | `+0.025 m` / `-0.015 m` | Vertical CG below / CB above centerline -> passive metacentric righting pendulum |
| `I_XX, I_YY, I_ZZ` | `0.85, 9.20, 9.20 kg*m^2` | Principal moments of inertia |
| `X_u_dot, Y_v_dot, Z_w_dot` | `-12.0, -85.0, -85.0 kg` | Translational added mass (scales proportionally with `rho / 1025.0`) |
| `K_p_dot, M_q_dot, N_r_dot` | `-0.15, -6.50, -6.50 kg*m^2` | Rotational added inertia |
| `D_LIN` | `[12, 35, 35, 0.40, 4.5, 4.5]` | Linear hydrodynamic damping baseline (`u, v, w, p, q, r`) |
| `D_QUAD` | `[28, 130, 130, 1.20, 18, 18]` | Quadratic cross-flow & rotational drag coefficients |
| `REF_RHO` | `1025.0 kg/m^3` | Reference ocean density at `15.0 deg C`, `35.0 PSU` |

### Environmental Column (CTD & Waves)
- **Seawater Density:** `compute_seawater_density(T, S, z)` models thermal, haline, and depth compressibility effects.
- **Sound Speed:** `compute_medwin_sound_speed(T, S, z)` evaluates Medwin's empirical speed-of-sound formula (`~1508 m/s`) used both in DVL/DRFM timing (`spoof_delay`, `spoof_doppler`) and UI readouts.
- **Surface Waves & Free-Surface Emergence:** `_waterline_submerged_fraction(z)` smoothly scales wave orbital velocity, wave excitation, damping, and thrust when crossing the `z = 0` sea surface, preventing sudden buoyancy snaps above water.
- **Terrain-Aware Solid Seabed Contact:** `evaluate_seabed_depth(n, e)` supports `flat`, `sloping`, and `uneven` seabeds; `_step` clamps depth at `z_contact = seabed - SEABED_CLEARANCE_M` (`0.17 m`), zeroes downward vertical velocity, and applies sliding friction (`0.65`) and roll/pitch settling (`0.90`).

---

## 2. 9-Unit Propulsion & Actuator Allocation

`build_eight_thruster_matrix()` constructs the `6 x 8` effectiveness matrix `B_8` combining eight symmetrical ducted side thrusters plus the main aft propeller:

1. **Aft Axial Propeller:** `MAX_AFT_RPM = 2500.0` (~`1031 N` peak static surge thrust).
2. **8 Symmetrical Side Ducted Thrusters:** Two axial rings (`SIDE_FAN_X_FWD = +0.42 m`, `SIDE_FAN_X_AFT = -0.42 m`) with four circumferential bays separated by `90°` (`45°, 135°, 225°, 315°`, `SIDE_FAN_PER_UNIT_MAX = 52.0 N`, `SIDE_FAN_MAX_RPM = 2100.0`).
   - `side_fan[0..3]`: Lower Port/Starboard pairs (`PL_Fwd, PL_Aft, SL_Fwd, SL_Aft`).
   - `vert_fan[0..3]`: Upper Port/Starboard pairs (`PU_Fwd, PU_Aft, SU_Fwd, SU_Aft`).
   - Can switch live to `4fan` legacy layout for ablation comparison.
3. **Variable Buoyancy System (VBS):** `VBS_MAX_DELTA_VOL = ±0.005 m^3`, slew-limited at `VBS_PUMP_RATE = 0.0005 m^3/s`.
4. **X-Stern Control Fins:** Deflection clamped within `MAX_FIN_ANGLE = ±25 deg` for pitch/yaw steering efficiency at forward speed.

---

## 3. State Estimation: Vectorized UKF, NDO & High-Pitch `SO(3)` Guard

- **Vectorized UKF (`_predict_ukf_vectorized`):** Propagates all `25` Merwe-scaled sigma points via a vectorized 2-stage midpoint integrator in ~`0.5 ms` using cached `(M(rho), M(rho)^-1)`.
- **V4.2 UKF Process Noise Calibration:** Calibrated `Q` standard deviations (`[1.2e-2, 1.2e-2, 5e-3]` pos, `[1.5e-2, 1.5e-2, 4e-3]` vel) eliminated the `0.65 m` storm tracking bias observed when `Q` was over-tightened.
- **V4.2 Singularity-Free Vertical Orientation (`vertical_sonar_mode`):** Past `±55°` pitch (or during `+90°` vertical sonar-up deployment), the Euler UKF covariance encounters gimbal-lock sign flips. `step()` switches the attitude observer cleanly onto the quaternion trajectory `q_bn` (`_plant_derivatives_quat`) and blends `target_pitch` via slew-limited `quat_attitude_error_body()`, eliminating `-637.5 N` torque spikes and depth drops.
- **NDO (`_update_ndo`):** Uses observer gains `L = diag(2.2, 2.2, 2.0, 1.5, 1.5, 1.5)` to estimate slowly varying ocean currents and tether/environmental disturbances (`tau_d_hat`) without windup.

---

## 4. Control Architecture, C-Infinity Depth Control & Navigation

```text
User Command / Path Mode (Waypoint | Patrol | Survey)
  |--(Mode Switch Anchored Once @ _path_anchor_xy, -26..+26m bounds)
  v
Terrain & Obstacle Planner (_plan_path_sequence + plan_safe_waypoint)
  |-- Skirts COASTAL_ROCKS with 1.35m radial clearance + 1.25m keel clearance above seabed
  v
Guidance Mode Selector:
  - position : Adaptive ILOS (Transit >= 2.2m) -> Braking Approach -> Hysteresis HOLD (< 1.35m)
  - velocity : Body-frame (u, v, w) slew-limited tracking + depth hold when w ~ 0
  - attitude : Decoupled XYZ hold + quaternion RPY tracking (handles +/-90 deg vertical)
  - manual   : 6-DOF direct joystick/keyboard normalized input [-1..+1] + heave SAS
  - vert_sonar: +90 deg upward sonar alignment + 3D body-frame thruster station-keeping
```

### Key V4.2 Navigation & Vertical Stability Repairs
1. **Bounded, Anchor-Locked Patrol & Survey:** `_path_anchor_xy` is captured *once* on mode activation and cached (`_last_ui_seabed_m`, `_last_ui_terrain_mode`, `_last_ui_path_z`) so `20 Hz` UI heartbeats never regenerate or drag the patrol loop infinitely out of bounds. `Survey` terminates cleanly (`path_completed = True` -> `HOLD` at final grid node); `Patrol` runs a closed 4-corner loop strictly within `[-26, +26] m`.
2. **Smooth $C^\infty$ Vertical Control & VBS Blend:** Eliminated both the `err_z = 2.0 m` switching jump (`+512.2 N` discontinuity) and the `0.08 m` VBS deadband step. Uses a smooth `4.2 * (1.30 * tanh(0.30 * err_body[2]) - nu[2])` vertical acceleration law and linear `vbs_blend = clip(1.0 - |err_pos[2]| / 0.45, 0, 1)`.
