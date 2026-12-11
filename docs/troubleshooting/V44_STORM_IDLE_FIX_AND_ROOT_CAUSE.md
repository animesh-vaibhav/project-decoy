# Project Decoy V4.4 — Shallow-Ocean Storm Idle Stopping: Root Cause, Fix & Verification

---

## 1. Issue Summary

During shallow-ocean (`CoastalShowcase`, seabed `11.0 m`, depth `4.5 m`) **Storm** idling (`current_vx = -1.05`, `current_vy = +0.70`, `wave_height = 3.0 m`, `wave_period = 5.0 s`, `wave_direction_deg = 120°`), the vehicle exhibited abrupt, wall-like stopping and directional jolts appearing predominantly on the right/starboard side (`+Y_E` downstream of the `120°` storm drift).

---

## 2. Verified Root Causes (Forensic Pipeline Audit)

Unity collider/rigidbody inspection confirmed `AUV_Digital_Twin` carries **zero Unity `Rigidbody` physics (`NoRB`)** and procedural objects strip colliders (`Destroy(Collider)`), proving the stopping/jolting behavior originated strictly inside the Python closed-loop NDO + weathervaning + transit-switching control pipeline (`sota_interactive_backend.py`):

1. **Period-2 (`10 Hz`) Nyquist NDO Ping-Pong & Missing Anti-Windup (`_update_ndo`):**
   - Forward-Euler NDO (`L = diag([2.2, 2.2, 2.0, ...])`) reacting to 1-step UKF lag and wave orbital surges without anti-windup back-calculation bounced `tau_d_hat[0]` by `±80 N` on consecutive `50 ms` frames (`+96.2 -> +9.0 -> +91.5 -> +30.4 N`), driving `10 Hz` alternating thrust/braking (`-263.5 N <-> +9.0 N`).
2. **Un-hysteresed `weathervaning_active` Chatter & Instantaneous Heading Snap:**
   - Unfiltered lateral NDO oscillations across `0.85 * lat_cap` (`136 N`) flipped `weathervaning_active` `13–31` times in `30 s`. In stationary modes (`!in_transit`), `guided_target[5]` overwrote target yaw via `arctan2(...)` **with zero slew rate**, snapping heading up to `±121.4°` in a single `50 ms` tick (`+60.6° -> -60.8° -> -31.3°`), triggering sudden side-thruster slaps.
3. **Discontinuous `in_transit` Control-Law Step (`0.95–1.35 m` Invisible Wall):**
   - Crossing `dist_3d > 1.35 m` flipped `HOLD -> RECOVERY` (`in_transit = True`), collapsing `u_cruise` to `0.0` or `-0.65` (`cos_factor` cliff) and commanding up to **`-579.0 N`** full reverse braking in one step (`max_jerk = 110.7 m/s^3` on pre-move storm settle, leaving the craft stuck `3.64 m` off-target).

---

## 3. Implemented Fixes (`sota_interactive_backend.py`)

1. **Calibrated Anti-Windup NDO (`_update_ndo`, `__init__`):**
   - Tuned NDO gain to `diag([1.35, 1.35, 1.40, 1.25, 1.25, 1.25])`, added exact integral back-calculation anti-windup behind `±150 N` saturation (`self.ndo_z = raw_clamped - L @ (M_rho @ nu)`), and applied light `10 Hz`-suppressing blend (`0.42 * raw_clamped + 0.58 * self.tau_d_hat`).
2. **Low-Pass Filtered Schmitt-Trigger Weathervaning & Always-Rate-Limited Heading (`compute_do_mpc`):**
   - Added `_ndo_wv_filt` (`alpha = 0.06`, `~0.8 s` tau) with Schmitt hysteresis (`0.85 * lat_cap` engage / `0.55 * lat_cap` release and `dist_xy > 0.55 / 0.30 m`) plus universal `±32–34 deg/s` slew-limited `_guided_psi` tracking in all mission states.
3. **$C^0$ Continuous Transit Blending & Slewed `u_cruise`:**
   - Smoothly blended `nu_dot_hold` and `nu_dot_transit` across `dist_xy in [1.25, 2.50] m`, smoothed `cos_factor` past `90°`, and slew-limited `_u_cruise_filt` (`±2.4 m/s² * dt`), eliminating `1.35 m` recovery braking walls from every direction.

---

## 4. Before vs. After Reproduction Evidence (`pinn` Mode, `600` Steps @ `20 Hz`)

| Scenario | Before (`max_jerk`, `wv_flips`, `end_pos`) | After (`max_jerk`, `wv_flips`, `end_pos`) |
| :--- | :--- | :--- |
| **Coastal Storm Preset** (`-1.05, +0.70`, `H=3.0m @ 120°`) | `22.2 m/s^3`, `13` flips, `[-0.23, 0.31, 4.48]` | **`7.8 m/s^3`**, **`0` flips**, `[0.011, 0.317, 4.453]` |
| **Symmetric Right Current** (`+1.5 m/s @ +90°`, `wd=+90°`) | Asymmetric spike up to `37.6 m/s^3` (`+Y`) | **`11.5 m/s^3`**, `5` flips, `[0.114, +1.520, 4.403]`, `psi=-142.0°` |
| **Symmetric Left Current** (`+1.5 m/s @ -90°`, `wd=-90°`) | Asymmetric spike up to `84.9 m/s^3` (`-Y`) | **`11.5 m/s^3`**, `5` flips, `[0.110, -1.495, 4.379]`, `psi=+140.3°` |
| **High-Speed Move -> Storm Idle** (`target 6m -> 0m`) | **`110.7 m/s^3`**, stalled at `[-3.64, 0.73, 4.65]` | **`12.3 m/s^3`** (`-88.9%`), settled `[-0.081, 0.515, 4.591]` |
