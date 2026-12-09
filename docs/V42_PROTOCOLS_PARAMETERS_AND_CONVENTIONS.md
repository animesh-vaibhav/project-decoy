# Marine Digital Twin V4.2 — UDP Protocols, Coordinate Frames & Parameter Dictionary

---

## 1. Coordinate Frames & Exact Axis Transformations

### Python / Marine Engineering World (`NED`, Right-Handed)
- `+X_N`: **North** (meters)
- `+Y_E`: **East** (meters)
- `+Z_D`: **Down / Depth** (meters; `0.0 m` = mean sea surface, `> 0` underwater)
- **Body Frame:** `+X` surge forward, `+Y` sway starboard, `+Z` heave downward; ZYX Euler `[roll phi, pitch theta, yaw psi]` (rad).

### Unity 3D World (`Y-up`, Left-Handed) — `AUV_Telemetry_Client.NedToUnityPosition()`
```text
Unity.X = +Y_East
Unity.Y = -Z_Down    (water surface @ Y = 0; seabed @ Y = -seabedDepthM)
Unity.Z = +X_North
```
- Rotation is transmitted smoothly via Euler `[roll, pitch, yaw]` in `42f` (or full `SO(3)` unit quaternion for high-pitch vertical maneuvers), converted with `NedToUnityRotation()` (`LookRotation(forwardUnity, upUnity)`) so Unity `+Z` aligns with body bow `+X` and Unity `+Y` aligns with body dorsal up (`-Z_body`).

---

## 2. Bidirectional UDP Socket Architecture (`127.0.0.1`)

| Port | Direction | Format & Payload Size | Rate / Timing | Purpose |
| :--- | :--- | :--- | :--- | :--- |
| **`5005`** | Unity -> Python | UTF-8 JSON object (`38` standard keys + optional `"init_z"`) | `20 Hz` + dirty-flag instant send | Pilot commands, guidance targets, path modes, environment/CTD settings, DRFM params, reset/pause flags |
| **`5006`** | Python -> Unity | Little-endian `"42f"` (`42` × float32 = **`168 bytes`**) | `20 Hz` (`dt = 0.05 s`) | Core 12-DOF state, NDO, UKF, aft RPM, `4` side fans, fins, VBS, DRFM outputs, ONNX timing, status bitmask |
| **`5007`** | Python -> Unity | Little-endian `"14f"` (`14` × float32 = **`56 bytes`**) | `20 Hz` paired with `5006` | Upper `4` vertical fan RPMs, ILOS desired heading / cross-track / heading error, active seabed depth, waypoint index/count & world target |

> **Anti-Lag Packet Draining (`drain_latest_ui_packets`):** At the start of every `0.05 s` tick, Python drains all queued `5005` datagrams cleanly, OR-ing discrete edge-triggered events (`reset_sim`, `init_z`) so fast resets are never dropped while stale continuous slider packets are discarded.

---

## 3. Port `5005` Incoming JSON Command Keys (`AUV_Telemetry_Client.SendInteractiveData`)

| Category | Exact JSON Keys (38 Base + `init_z`) | Units / Allowed Values |
| :--- | :--- | :--- |
| **Modes & Config** | `guidance_mode`, `path_mode`, `actuator_config`, `terrain_mode`, `controller_mode`, `enable_side_fans`, `inspection_mode`, `vertical_sonar_mode`, `paused` | `"position"\|"velocity"\|"attitude"\|"manual"`, `"waypoint"\|"patrol"\|"survey"`, `"8fan"\|"4fan"`, `"flat"\|"sloping"\|"uneven"`, `"fossen"\|"pinn"`, bools |
| **Targets** | `target_x`, `target_y`, `target_z`, `target_vx`, `target_vy`, `target_vz`, `target_roll_deg`, `target_pitch_deg`, `target_yaw_deg` | Meters (NED), `m/s` (body), degrees (`[-85..85]` roll, `[-90..90]` pitch, yaw) |
| **Manual 6-DOF** | `manual_surge`, `manual_sway`, `manual_heave`, `manual_roll`, `manual_pitch`, `manual_yaw` | Normalized `[-1.0 .. +1.0]` |
| **Environment** | `seabed_depth_m`, `current_vx`, `current_vy`, `dist_force_x`, `dist_force_y`, `temperature`, `salinity`, `wave_height`, `wave_period`, `wave_direction_deg` | `m`, `m/s`, `N`, `deg C`, `PSU`, `m`, `s`, `deg` |
| **DRFM & Events** | `drfm_freq_hz`, `drfm_dist_m`, `drfm_vel_mps`, `reset_sim`, *(optional)* `init_z` | `Hz`, `m`, `m/s`, bool, `m` |

---

## 4. Port `5006` (`42f`, `168 B`) & Port `5007` (`14f`, `56 B`) Field Layout

### Port `5006` Main Telemetry (`struct.pack("42f", ...)`)

| Indices | Fields | Units |
| :--- | :--- | :--- |
| `0..2` | `current_x[0..2]` (NED Position `N, E, D`) | `m` |
| `3..5` | `current_x[3..5]` (Euler `phi, theta, psi`) | `rad` |
| `6..7` | `current_x[6..7]` (Body Surge `u`, Sway `v`) | `m/s` |
| `8..9` | `spoof_delay`, `spoof_doppler` (DRFM acoustic echo outputs) | `s`, `Hz` |
| `10..12` | `last_tau_cmd[0..2]` (Allocated forces `FX, FY, FZ`) | `N` |
| `13..15` | `ukf.x[0..2]` (UKF filtered NED position) | `m` |
| `16..18` | `tau_d_hat[0..2]` (NDO disturbance estimates) | `N` |
| `19..20` | `rho` (density), `c_sound` (sound speed) | `kg/m^3`, `m/s` |
| `21..23` | `w` (Heave `m/s`), `last_aft_rpm`, `sim_time_s` | `m/s`, `RPM`, `s` |
| `24..27` | `last_fins[0..3]` (X-stern fin angles) | `rad` |
| `28..30` | `last_side_fan_rpm` (mean), `vbs_vol`, `last_saturation` | `RPM`, `m^3`, `[0..2]` |
| `31` | `flags` bitmask (see table below) | bitfield as float |
| `32..35` | `last_side_fan_rpms[0..3]` (`PL_Fwd, PL_Aft, SL_Fwd, SL_Aft`) | `RPM` |
| `36..39` | `last_step_ms`, body rates `p, q, r` (`current_x[9..11]`) | `ms`, `rad/s` |
| `40..41` | `last_onnx_ms`, `last_pinn_residual` | `ms`, residual norm |

#### Bitmask `flags` (Index `31`, cast to `int`):
- `1`: `enable_side_fans` | `2`: `envelope_exceeded` | `4`: `weathervaning_active` | `8`: `paused`
- `16`: `seabed_contact` | `32`: `surface_contact` | `64`: `inspection_mode` | `128`: `8fan` config active
- `bits 8..10 ((flags >> 8) & 7)`: `mission_state` (`0=IDLE, 1=PATH_FOLLOWING, 2=APPROACH, 3=CAPTURE, 4=HOLD, 5=RECOVERY`)
- `2048`: `vertical_sonar_mode` | `4096`: `waypoint_clamped_safe`

### Port `5007` Extended Guidance (`struct.pack("14f", ...)`)

| Indices | Fields | Units |
| :--- | :--- | :--- |
| `0..3` | `last_vert_fan_rpms[0..3]` (`PU_Fwd, PU_Aft, SU_Fwd, SU_Aft`) | `RPM` |
| `4..6` | `desired_heading_deg`, `cross_track_m`, `heading_err_deg` | `deg`, `m`, `deg` |
| `7..10` | `seabed_depth_m`, `path_id` (`0=wp, 1=patrol, 2=survey`), `path_wp_idx`, `len(path_waypoints)` | `m`, enum, idx, count |
| `11..13` | `target_state[0..2]` (Active guidance waypoint `N, E, D`) | `m` |
