# V3.9 Intelligent Guidance, Adaptive ILOS & Patrol/Survey Trajectories

**Branch**: `v3.9-dynamics-stability`  
**Implementation**: `sota_interactive_backend.py::compute_do_mpc`, `_generate_path_waypoints`

---

## 1. Root Cause of Previous Sideways Crabbing & Slow 0.66 m/s Recovery
- In V3.8 `position` mode, outer heading stayed fixed at `target_yaw_deg = 0°` unless cross-current load exceeded `0.4 * lat_cap` (`64 N`). Consequently, in calm or moderate water the AUV crabbed sideways to targets with nose pointed North, enduring `4.6x` higher lateral quadratic drag (`D_QUAD[1] = 130` vs `D_QUAD[0] = 28`).
- Position error smoothing `tanh(err_body) * min(|err_body|, 2.0)` capped desired surge velocity at `Kp / Kd * 2 = 2 / 3 = 0.667 m/s`, making Patrol and Survey legs sluggish.

---

## 2. Adaptive Integral Line-of-Sight (ILOS) + Dual-Regime Switching
- **Transit Regime (`dist_xy >= 2.2 m` or multi-waypoint path leg)**:
  - Path tangent `alpha_k = atan2(wp_y - leg_start_y, wp_x - leg_start_x)`.
  - Cross-track error `y_e = -(x - start_x) sin(alpha_k) + (y - start_y) cos(alpha_k)`.
  - Bounded integral cross-track term `y_int` with adaptive lookahead `delta = clip(0.85 * dist_xy, 2.5, 5.5) m`.
  - Desired ILOS course `psi_los = alpha_k + atan(-(y_e + 0.14 * y_int) / delta)` slew-limited at `32°/s` max turn rate (`_guided_psi`).
  - Forward speed profile scales smoothly with heading alignment `u_cruise = min(1.85, 0.72 * dist_xy) * max(0.15, cos^2(h_err))`, slowing naturally through tight corners and accelerating cleanly on straight legs while damping sway `v`.
- **Arrival & Small-Deviation Station-Keeping (`dist_xy < 2.2 m`)**:
  - Smoothly blends desired yaw from transit heading `_guided_psi` into user `target_state[5]` over `[0.8 m, 2.2 m]`.
  - Uses omnidirectional horizontal side thrusters (`+/-140 N`) for precise fine positioning without oscillating heading back and forth.

---

## 3. Smooth Patrol & Survey Modes
- **`patrol`**: 4-waypoint closed perimeter (`cx +12/-4 m` X, `cy +/-8 m` Y) with `2.2 m` lookahead acceptance radius.
- **`survey`**: 6-waypoint boustrophedon lawnmower sweep (`+/-10/-2 m` X transects across `+/-8 m` Y) with automatic leg advancement and vertical depth hold (`z_rng = [49.75, 50.00] m`, `max|pitch| <= 2.7°`).
- Real-time extended telemetry on port `5007` exposes `[desired_heading_deg, cross_track_m, heading_err_deg, path_mode, path_wp_idx, path_total_wps, target_wp_xyz]`.
