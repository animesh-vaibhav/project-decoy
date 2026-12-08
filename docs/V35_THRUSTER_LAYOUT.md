# V3.5 FIVE-THRUSTER + X-FIN + VBS ACTUATOR LAYOUT & CONTROLLABILITY

## 1. Coordinate Frames & Reference Geometry
- **Body Frame (Fossen NED)**: Origin at mid-hull geometric center (`+x` Bow, `+y` Starboard, `+z` Ventral Down).
- **Center of Gravity (`CG`)**: `r_CG = (0.00, 0.00, +0.02) m` (`2 cm` below geometric centerline; Center of Buoyancy `CB = (0, 0, 0) m` provides passive hydrostatic righting torque `W·Z_G = 8.4 N·m/rad` in pitch & roll).
- **Unity Mapping**: `Unity X = East (+y_NED)`, `Unity Y = Up (-z_NED)`, `Unity Z = North (+x_NED)`.

---

## 2. Physical 5-Thruster Configuration (Exact Match Across Unity & Python)

Instead of placing all 4 side thrusters aft of CG, V3.5 mounts the 4 side ducted thrusters symmetrically fore/aft around the mid-section with a `±22°` Port/Starboard mirror-symmetric vertical cant (`cos 22° = 0.9272`, `sin 22° = 0.3746`), matching the 6-DOF vectoring schematics (`Gemini_Generated_Image_pqu3rgpqu3rgpqu3.png`):

| Actuator ID | Mounted Location `p_i` (Body NED `m`) | Unity Local Pos (`m`) | Unit Thrust Axis `d_i` (`x, y, z`) | Max Thrust `f_max` (`N`) |
|---|---|---|---|---|
| `T0` Main Aft Shrouded Prop | `(-1.22, 0.000, 0.00)` | `(0.000, 0.00, -1.22)` | `(1.0000, 0.0000, 0.0000)` | `±798.6 N` (`2200 RPM`) |
| `T1` Port Fwd Ducted Fan (`PF`) | `(+0.34, -0.305, 0.00)` | `(-0.305, 0.00, +0.34)` | `(0.0000, +0.9272, +0.3746)` | `±38.0 N` (`1800 RPM`) |
| `T2` Port Aft Ducted Fan (`PA`) | `(-0.44, -0.305, 0.00)` | `(-0.305, 0.00, -0.44)` | `(0.0000, +0.9272, +0.3746)` | `±38.0 N` (`1800 RPM`) |
| `T3` Stbd Fwd Ducted Fan (`SF`) | `(+0.34, +0.305, 0.00)` | `(+0.305, 0.00, +0.34)` | `(0.0000, +0.9272, -0.3746)` | `±38.0 N` (`1800 RPM`) |
| `T4` Stbd Aft Ducted Fan (`SA`) | `(-0.44, +0.305, 0.00)` | `(+0.305, 0.00, -0.44)` | `(0.0000, +0.9272, -0.3746)` | `±38.0 N` (`1800 RPM`) |

*(Note: Flush tunnel thruster provides additional pure-horizontal sway up to `±75 N` scaled by cross-flow decay `exp(-1.4|u_rel|)` when forward speed is near zero.)*

---

## 3. Exact `6 × 5` Thruster Effectiveness Matrix `B_thr` (`tau = B_thr @ f`)

Each column `i` is `b_i = [ d_i ; (p_i - r_CG) × d_i ]`:

- **Row 0 (Surge `X`)**: `[ 1.0000, 0, 0, 0, 0 ]`
- **Row 1 (Sway `Y`)**: `[ 0, 0.9272, 0.9272, 0.9272, 0.9272 ]` (`max ~140.9 N` from 4 side fans + `75 N` tunnel)
- **Row 2 (Heave `Z`)**: `[ 0, +0.3746, +0.3746, -0.3746, -0.3746 ]` (`max ~56.9 N` direct thruster heave at hover!)
- **Row 3 (Roll `K`)**: `[ 0, -0.0957, -0.0957, -0.0957, -0.0957 ]` (slight sway-roll cross-coupling passively stabilized by `W·Z_G` righting moment and X-stern roll control)
- **Row 4 (Pitch `M`)**: `[ -0.0200, -0.1274, +0.1648, +0.1274, -0.1648 ]` (`±22.2 N·m` pitch torque at hover!)
- **Row 5 (Yaw `N`)**: `[ 0, +0.3152, -0.4080, +0.3152, -0.4080 ]` (`±55.0 N·m` yaw torque at hover!)

### Controllability & Conditioning Verification (`numpy.linalg.svd`)
- **Thruster-only Matrix `B_thr` (`6 × 5`)**:
  - **`rank(B_thr) = 5`** (full rank across its 5 independent thrusters!).
  - Singular values (symmetric `±0.42 m` reference check): `[1.8642, 1.0002, 0.7788, 0.7492, 0.3146]` -> well-conditioned (`cond = 5.93`).
  - Controllable thruster-only DOFs at zero speed (`u = 0`): **5 DOFs directly (`Surge`, `Sway`, `Heave`, `Pitch`, `Yaw`)**; the single unactuated thruster-only direction at `u = 0` aligns primarily with **`Roll (K)`** (`[-0.103 Y, -0.995 K]`), which is passively righted by metacentric separation (`Z_G > Z_B`).
- **Secondary Actuators**:
  - **4× X-Stern Hydrofoil Fins (`z = -1.02 m`, `±45°/±135°`, `±25°` deflection)**: Exact orthogonal Hadamard mapping across **`Roll (K)`, `Pitch (M)`, `Yaw (N)`** scaled by dynamic pressure `q = 0.5·rho·V^2`. For cruise speeds `|V| >= 0.25 m/s`, the combined actuator effectiveness matrix **`[B_thr, B_fins]` achieves full `rank = 6` across all 6 DOFs**!
  - **Variable Buoyancy System (`VBS`, `±2.0 L` oil bladder @ `1.2e-4 m³/s`)**: Slow static heave buoyancy trim (`±20.1 N` in `1025 kg/m³` seawater) relieving continuous thruster power during steady depth keeping.
- **Physical Consistency Guarantee**: In `sota_auv_generator.py`, `allocate_actuators()` solves weighted damped least-squares (`pinv(B_thr)`) over `[T0..T4]` + flush tunnel + Hadamard X-fins, returning the exact physically realized `tau_actual = B_thr @ f_clamped + tau_tunnel + tau_fins`, eliminating ad-hoc additive forces (`tau_actual[2] += ...`).
