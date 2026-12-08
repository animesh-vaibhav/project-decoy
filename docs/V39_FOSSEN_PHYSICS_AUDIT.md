# V3.9 Fossen 6-DOF Physics & Equations-of-Motion Audit

**Branch**: `v3.9-dynamics-stability`  
**Audited Files**: `sota_auv_generator.py`, `sota_interactive_backend.py`

---

## 1. Rigid-Body, Hydrostatic & Hydrodynamic Parameters Verified

| Property | Symbol / Code Constant | Verified Value | Physical Role |
| :--- | :--- | :--- | :--- |
| Dry Mass | `MASS_DRY` | `165.0 kg` | Rigid-body mass |
| Base Displaced Volume | `VOLUME_BASE` | `0.161 m³` | Near-neutral buoyancy at `REF_RHO = 1025.0 kg/m³` |
| Envelope | `LENGTH`, `DIAMETER` | `2.50 m`, `0.32 m` | Torpedo-form hull (`HULL_RADIUS_M = 0.16 m`) |
| CG / CB Vertical Offset | `Z_G`, `Z_B` | `+0.025 m`, `-0.015 m` | Metacentric arm `BG = 0.040 m` -> `BG * W = 64.7 N*m/rad` |
| Rigid Inertia | `I_XX, I_YY, I_ZZ` | `0.85, 9.20, 9.20 kg*m²` | Roll/Pitch/Yaw inertias |
| Added Mass (`SNAME`) | `X_u_dot .. N_r_dot` | `-12, -85, -85, -0.15, -6.5, -6.5` | Accelerates fluid inertia in `M(rho)` and `C_A(nu_r, rho)` |
| Linear Damping | `D_LIN` | `[12, 35, 35, 0.4, 4.5, 4.5]` | Viscous skin friction scaling with `viscosity(T, S)` |
| Quadratic Damping | `D_QUAD` | `[28, 130, 130, 1.2, 18, 18]` | Pressure form drag scaling with `rho(T, S, z)` |

---

## 2. Root Causes Discovered & Repaired

### 2.1 Munk Destabilizing Pitch Moment vs Aft Weathervane Fin/Shroud Physics
- **Defect**: `compute_coriolis` computes the physical slender-body potential-flow Munk cross-term `(X_u_dot - Z_w_dot) * u * w = +73 * u * w` (and yaw `-73 * u * v`), whose destabilizing stiffness `73 * u²` exceeds passive hydrostatic righting stiffness `64.7 N*m/rad` above `u = 0.94 m/s`. However, `compute_damping` / `compute_actuator_forces` previously generated **zero passive weathervane restoring or rotational damping** on the 4 X-stern fins (`x = -0.95 m`) and Kort shroud (`x = -1.18 m`) when `delta_i = 0`, causing open-loop surge (`Fx >= 200 N`) to pitch to `-85°`.
- **Fix (`sota_auv_generator.py::compute_damping` & `sota_interactive_backend.py::_nominal_derivatives_batch`)**: Added passive aft tail-fin & Kort shroud weathervane restoring (`-95.0 * rho_scale * max(u_r, 0) * w_r` in pitch, `+95.0 * rho_scale * max(u_r, 0) * v_r` in yaw) and forward/reverse rotational flow damping (`-4.0 * |u_r| * p`, `-85.0 * |u_r| * q`, `-85.0 * |u_r| * r`). Preserves zero cross-terms during pure-surge damping tests (`v=w=p=q=r=0`) and preserves `nu^T C(nu) nu == 0` identically.

### 2.2 Rigid-Body CG Offset Coupling & Manual Surge Pitch Inversion
- **Defect**: `M_rb[0, 4] = MASS_DRY * Z_G = +4.125 kg*m` couples forward acceleration `u_dot` directly into nose-down pitch acceleration `q_dot`. In `manual` mode, `manual_scales[0] = 450 N` without surge velocity damping or CG pitch feedforward drove `u` to `3.31 m/s`, hit an artificial `[-45, +45] Nm` torque clamp (`allocate_actuators` was discarded above `45 Nm`), saturated X-fins (`sat = 2.00`), and hit the `+/-85°` pitch gimbal clamp at `t = 3.45 s`.
- **Fix**:
  - Slew-shaped pilot stick inputs (`2.8 /s` ramp-up, `6.0 /s` crisp release), surge damping + cruise balance (`360 N`, `-42 * nu[0]`), and explicit inertial CG feedforward `+MASS_DRY * Z_G * u_dot_est`.
  - Strong Pitch/Roll SAS (`-140 * eta[4] - 42 * nu[4]`, `-95 * eta[3] - 26 * nu[3]`), Earth-frame depth hold when heave stick is centered, and removal of the artificial `45 Nm` cap (`+/-120 Nm`).

### 2.3 Pure Sway Parasitic Roll & Lateral-Depth Sinking
- **Defect**: (1) `SIDE_FAN_POSITIONS[:, 2] = 0.0` sat `+0.025 m` above `R_CG_BODY[2] = Z_G = +0.025 m`, creating parasitic continuous roll torque (`+0.025 * F_y`); (2) `velocity` mode controlled body `w_ref = 0` rather than Earth-frame `z_dot = 0`, converting slight roll angles `v * sin(phi)` directly into steady downward sinking (`+2.47 m` in `15 s`); (3) un-ramped step sway velocity `1.2 m/s` demanded `M_rho[3,1] * 2.64 = -10.9 Nm` feedforward based on unreachable acceleration.
- **Fix**: Aligned equatorial side fans at `z = Z_G = +0.025 m` (`B_SIDE_THRUSTERS[3, :] = 0.0`), regulated Earth-frame vertical rate `w_ref = (z_dot_cmd + sin(theta)*u - cos(theta)*sin(phi)*v) / max(cos(theta)*cos(phi), 0.25)` with VBS depth trim, slew-shaped velocity setpoints within actuator acceleration bounds, and added integral Roll/Pitch trim (`_att_err_int`).

### 2.4 Physical Waterline & Solid Seabed Contact Boundaries
- **Free-Surface Waterline (`_waterline_submerged_fraction`, `z <= 0.16 m`)**: Displaced buoyancy `B` and fluid thrust scale smoothly across `z in [-0.16, +0.16] m` with free-surface splash vertical damping `-320 * (1 - sub_frac) * w`. Vehicle floats naturally at the surface (`z ≈ 0.13..0.16 m`) instead of rising above air.
- **Solid Seabed (`seabed_depth_m - 0.17 m`)**: Enforces normal non-penetration, eliminates downward velocity `v_ned[2] = max(v_ned[2], 0)` -> `0`, applies `0.65` skeg sliding friction and damped bottom settling (`p, q *= 0.75`, `roll, pitch *= 0.90`).
