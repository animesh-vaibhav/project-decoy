# V3.9 Actuator Allocation & Propulsion Configuration Audit (4-Fan vs 8-Fan)

**Branch**: `v3.9-dynamics-stability`  
**Audited Code**: `sota_auv_generator.py::build_side_thruster_matrix`, `build_eight_thruster_matrix`, `allocate_actuators`

---

## 1. Propulsion Geometries Evaluated

### Configuration A: 5-Component / 4-Side-Fan Layout (`4fan` Legacy)
- **Aft Main Brushless Propeller**: `1x` axial thruster along `+X`, quadratic slip model (`1.65e-4 * rpm * |rpm| - 1.2 * u * |u|`, `[-2200, 2200]` RPM -> `+/-798.6 N` max surge).
- **Flush Tunnel Thruster**: `1x` lateral thruster (`+/-75 N` static, `exp(-1.4 * |u|)` crossflow decay).
- **4x Horizontal Equatorial Side Ducted Fans**: Positioned at `x = +/-0.42 m`, `y = +/-0.305 m`, `z = +0.025 m (Z_G)`, thrust axis `+Y`, `+/-35 N` each (`140 N` total sway, `58.8 N*m` differential yaw @ `+/-1800 RPM`).
- **4x X-Stern Control Fins**: Lever `0.95 m`, `S = 0.024 m²`, `+/-25°` (`0.436 rad`), Hadamard orthogonal mixing (`[K, M, N]` proportional to `0.5 * rho * V²`).
- **Variable Buoyancy System (VBS)**: `+/-0.005 m³` bladder (`+/-50.3 N`, `0.0005 m³/s` pump rate -> `10 s` full traverse).

### Configuration B: Enhanced 8-Fan Layout (`8fan` Default Full-Rank 6-DOF)
Retains the aft propeller, flush tunnel thruster, 4x X-stern fins, and VBS, **plus**:
- **4x Vertical Hover / Attitude Ducted Fans**: Positioned symmetrically at `x = +/-0.42 m`, `y = +/-0.22 m`, `z = 0.0 m`, thrust axis `+Z`, `+/-35 N` each (`+/-140 N` hover heave, `+/-30.8 N*m` roll trim, `+/-58.8 N*m` pitch trim).

---

## 2. Linear-Algebraic Controllability & Matrix Comparison

| Configuration | Allocation Submatrix Shape | Matrix Rank | Singular Values | Condition Number (`sv_max / sv_min_nz`) | Controlled Axes |
| :--- | :--- | :--- | :--- | :--- | :--- |
| **`4fan` Side Matrix (`B_SIDE_THRUSTERS`)** | `(6, 4)` | **2** | `[2.0006, 0.8400, 0, 0]` | `2.38` *(rank-deficient in Z, K, M)* | `[Y, N]` only |
| **`8fan` Thruster Matrix (`B_EIGHT_THRUSTERS`)** | `(6, 8)` | **5** | `[2.0000, 2.0000, 0.8400, 0.8400, 0.4400, 0]` | `4.55` | `[Y, Z, K, M, N]` |
| **Combined `[Prop, B4, X-Fins]` (`u = 0.0 m/s`)** | `(6, 9)` | **5** | `[2.0006, ..., 0.0000]` | **Singular (`~2e9`)** | Missing hover `Z`; tiny `u=0` fin `[K,M]` (`< 1 N*m`) |
| **Combined `[Prop, B8, X-Fins]` (`u = 0.0 m/s`)** | `(6, 13)` | **6 (Full Rank)** | `[2.0000, ..., 0.4400]` | **`4.55`** | **Full 6-DOF `[X, Y, Z, K, M, N]`** |
| **Combined `[Prop, B8, X-Fins]` (`u = 1.5 m/s`)** | `(6, 13)` | **6 (Full Rank)** | `[27.58, ..., 1.0000]` | **`27.6`** | **Full 6-DOF** |

---

## 3. Allocation Design & Failure-Mode Fixes
1. **CG Vertical Plane Alignment (`Z_G = +0.025 m`)**: Aligning `SIDE_FAN_POSITIONS[:, 2] = Z_G` eliminated the parasitic `+0.025 * F_y` roll couple (`B_SIDE_THRUSTERS[3, :] == 0.0`).
2. **Elimination of Phantom Hover Heave**: Replaced the ad-hoc `max_heave_assist = 65 N` software patch with physical `B_EIGHT_THRUSTERS[:, 4:8]` orthogonal Hadamard mixing in `8fan` mode (`V1..V4` bounded symmetrically at `+/-35 N` per fan). In `4fan` legacy mode, heave is physically restricted to VBS + prop-wash nozzle/fin deflection.
3. **Zero-Thrust Motor Deadband**: Added physical motor stiction thresholds (`< 0.20 N` aft, `< 0.05 N` fans) so calm hover and stationary equilibrium report exact `0.0 RPM` instead of `9–14 RPM` square-root noise.
4. **Extended UDP Diagnostics**: Primary `42f` (`168 B`) packet on port `5006` maintains bit-exact compatibility (`flags` bit 7 = `128` signals `8fan`), while port `5007` (`14f`, `56 B`) streams individual `[vert_fan_rpms[0..3], desired_heading_deg, cross_track_m, heading_err_deg, seabed_depth_m, path_mode, wp_idx, wp_count, target_wp_xyz]`.
