# V4.2 Stage 1 — Forensic Audit & Failure Reproduction Report

**Branch**: `v4.2-full-audit-reconstruction` (preserved tag `v4.1-preserved-baseline` at `ee15084`)  
**Scope**: Patrol/Survey navigation regression, vertical target/orientation jumps, 3-dashboard UI inventory, Unity 6000.6.3f1 / URP 17.6.0 & Python/ML asset inventory.

---

## 1. Reproduced Failure #1: Patrol & Survey Pointer Escaping Map Boundaries

### Observed Reproduction (`task-3006`)
Simulating Unity's `20 Hz` `SendInteractiveData()` JSON packet stream (`{"path_mode": "patrol", "target_x": 0, "target_y": 0, "target_z": 20, "seabed_depth_m": 75, "terrain_mode": "flat", ...}`) into `AUVSimulationBackend.apply_ui_payload()`:
- `step=0`:   `pos=[0.01, 0.00, 50.00]` | `tgt=[12.00, -8.00, 20.00]` | `wp_idx=0`
- `step=40`:  `pos=[2.53, -0.70, 49.03]` | `tgt=[14.46, -8.66, 20.00]` | `wp_idx=0`
- `step=80`:  `pos=[5.21, -2.38, 47.18]` | `tgt=[17.14, -10.34, 20.00]` | `wp_idx=0`
- `step=120`: `pos=[7.95, -4.14, 45.09]` | `tgt=[19.89, -12.10, 20.00]` | `wp_idx=0`
- `step=199`: `pos=[13.31, -7.70, 40.74]` | `tgt=[25.24, -15.66, 20.00]` | `wp_idx=0`

### Exact Root Cause
1. `AUV_Telemetry_Client.SendInteractiveData()` (line `1239`) broadcasts the complete UI dictionary (`"path_mode"`, `"target_x"`, `"target_y"`, `"target_z"`, `"seabed_depth_m"`, `"terrain_mode"`) every `0.05 s`.
2. In `sota_interactive_backend.py` line `553` (introduced in `ebd88fe`), the condition checks `"seabed_depth_m" in payload or "terrain_mode" in payload or "target_z" in payload` **by key presence rather than value change**.
3. Because `"target_z"` and `"seabed_depth_m"` are present in every UDP packet, `apply_ui_payload()` re-executes `_generate_path_waypoints(p_mode, self.current_x[0], self.current_x[1], ...)` and resets `self.path_wp_idx = 0` at `20 Hz`.
4. The first waypoint `[current_x + 12, current_y - 8, z]` is perpetually offset ahead of the moving vehicle, dragging `target_state` and `waypointMarker` outside map bounds toward infinity.

---

## 2. Reproduced Failure #2A: Vertical Target Approach Jump (`+512.2 N` Shock)

### Observed Reproduction (`task-3016`)
Commanding vertical ascent `z = 50 m -> 14 m`:
- `i=528`: `z=15.953 m`, `err_z=-1.953 m`, `w=-1.314 m/s`, `tau_z=-222.9 N`, `d_tauz=-0.4 N`
- `i=529`: `z=15.891 m`, `err_z=-1.891 m`, `w=-1.214 m/s`, `tau_z=+289.3 N`, **`d_tauz=+512.2 N`**

### Exact Root Causes
1. `compute_do_mpc()` (line `969`) hard-switches at `abs(err_body[2]) > 2.0` between `3.8 * (w_des - nu[2])` and `1.45 * pos_smooth[2] - 4.2 * nu[2]`, causing a single-step `512 N` reverse step jump.
2. `compute_do_mpc()` (line `978`) hard-switches `g_ctrl_vol` (`0.0 <-> current_env[4]`) at `abs(err_pos[2]) < 0.08`, introducing a `±50 N` VBS restoring step jump near target lock.

---

## 3. Reproduced Failure #2B: Vertical Orientation (`+90°`) Jump & Recalibration Loop

### Observed Reproduction (`task-3006`)
Activating `vertical_sonar_mode = True` (`+90°` pitch):
- `i=80`: `true_rpy=[0.7°, 86.9°, 0.0°]`, `ukf_rpy=[0.4°, 85.0°, -0.1°]`, `z=19.78 m`, `tau_x=-55.5 N`
- `i=90`: `true_rpy=[65.5°, 87.7°, 66.2°]`, **`ukf_rpy=[-175.9°, 82.7°, 179.1°]`**, `z=19.76 m`, **`tau_x=-637.5 N (-1965 RPM)`**
- `i=120`: `true_rpy=[-7.1°, 65.5°, -0.4°]`, **`z=21.02 m` (`+1.26 m` drop)**, `tau_x=+179.3 N (+1043 RPM)`
- Cycle repeats again at `i=220 -> 230` (`true_rpy=[177.0°, 89.9°, 176.9°]`, `tau_x=-574.9 N`, `z=20.00 -> 21.03 m`).

### Exact Root Causes
1. `quat_to_euler(q_bn)` hits the `+90°` Euler coordinate singularity (`roll` and `yaw` jump instantaneously by `±180°` while representing the identical physical attitude).
2. `step()` feeds those wrapped noisy Euler measurements directly into the Euler-kinematic UKF, where `_nominal_derivatives_batch` amplifies gyro noise by `1 / max(|cos(theta)|, 0.08) = 12.5x`, `_predict_ukf_vectorized` hard-clips pitch to `±85°`, and circular averaging across `±180°` corrupts `ukf.x[3:12]` (`eta` and `nu`).
3. `compute_do_mpc()` reads corrupted `ukf.x`, fires `-637 N` aft thrust, drops depth by `~1.3 m`, knocks pitch back to `59°`, and repeats cyclically.
4. Unity `NedToUnityRotation(roll, pitch, yaw)` reconstructs orientation solely from UDP Euler floats (`roll, pitch, yaw`), exposing Unity visuals to near-zenith Euler degeneracy. Meanwhile `AUV_Telemetry_Client.Awake()` line `283` forces `useRawPose = true` instead of smooth `60 Hz` interpolation.

---

## 4. Dashboard & UI Inventory
1. **Top Command & Status Header** (`#top-bar` in `AUVDashboard.uxml`)
2. **Left Control Drawer** (`#control-drawer`: 4 tabs — `GUIDANCE`, `OCEAN`, `SONAR`, `VIEW/RIG`)
3. **Right Telemetry & Sparkline Dashboard** (`#telemetry-card`: Kinematics, Propulsion, CTD/ML, 3 Painter2D graphs)
4. **Runtime Diagnostic Overlay** (`V38DiagnosticHUD.cs`, `[F2]` toggle)

All surfaces currently use dark teal-navy backgrounds (`rgba(7,18,30,0.86)`) with bright cyan `#20D4F2` borders and warm orange `#F5A623` pills — slated for complete cohesive Apple-inspired frosted monochrome glass redesign in Stage 5.
