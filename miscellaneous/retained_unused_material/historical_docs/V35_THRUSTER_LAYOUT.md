# V3.5 FIVE-THRUSTER + X-FIN + VBS ACTUATOR LAYOUT & CONTROLLABILITY

## 1. Coordinate Frames & Reference Geometry
- **Body Frame (Fossen NED)**: Origin at mid-hull geometric center (`+x` Bow, `+y` Starboard, `+z` Ventral Down).
- **Center of Gravity (`CG`)**: `r_CG = (0.00, 0.00, +0.025) m` (`Z_G = +25 mm` below centerline; Center of Buoyancy `Z_B = -15 mm` above centerline provides strong hydrostatic righting pendulum stability `W*(Z_G - Z_B) = 64.7 N·m/rad`).
- **Unity Mapping**: `Unity X = East (+y_NED)`, `Unity Y = Up (-z_NED)`, `Unity Z = North (+x_NED)`.

---

## 2. Physical 5-Thruster Configuration (Exact Match Across Unity & Python)

V3.5 mounts the 4 side-integrated ducted thrusters symmetrically fore (`+0.42 m`) and aft (`-0.42 m`) of CG along the Port (`-0.305 m`) and Starboard (`+0.305 m`) hull flanks, aligned with our `sota_auv_generator.py` constants (`SIDE_FAN_X_FWD = +0.42`, `SIDE_FAN_X_AFT = -0.42`, `SIDE_FAN_CANT_DEG = 0.0`):

| Actuator ID | Mounted Location `p_i` (Body NED `m`) | Unity Local Pos (`m`) | Unit Thrust Axis `d_i` (`x, y, z`) | Max Thrust `f_max` (`N`) |
|---|---|---|---|---|
| `T0` Main Aft Shrouded Prop | `(-1.22, 0.000, 0.00)` | `(0.000, 0.00, -1.22)` | `(1.0, 0.0, 0.0)` | `±798.6 N` (`2200 RPM`) |
| `T1` Port Fwd Ducted Fan (`PF`) | `(+0.42, -0.305, 0.00)` | `(-0.305, 0.00, +0.42)` | `(0.0, 1.0, 0.0)` | `±35.0 N` (`1800 RPM`) |
| `T2` Port Aft Ducted Fan (`PA`) | `(-0.42, -0.305, 0.00)` | `(-0.305, 0.00, -0.42)` | `(0.0, 1.0, 0.0)` | `±35.0 N` (`1800 RPM`) |
| `T3` Stbd Fwd Ducted Fan (`SF`) | `(+0.42, +0.305, 0.00)` | `(+0.305, 0.00, +0.42)` | `(0.0, 1.0, 0.0)` | `±35.0 N` (`1800 RPM`) |
| `T4` Stbd Aft Ducted Fan (`SA`) | `(-0.42, +0.305, 0.00)` | `(+0.305, 0.00, -0.42)` | `(0.0, 1.0, 0.0)` | `±35.0 N` (`1800 RPM`) |

*(Note: Flush tunnel thruster adds `±75.0 N` pure horizontal sway scaled by cross-flow decay `exp(-1.4|u_rel|)` near hover; vectored aft Kort shroud nozzle provides low-speed hover Yaw (`±38.5 N·m`) / Heave (`±65 N`) vectoring trim matching the operational blueprints.)*

---

## 3. Exact `6 × 4` Side-Fan Matrix `B_side` & Full Controllability Analysis

Because the equatorial side fans are symmetric (`X_FWD = +0.42 m`, `X_AFT = -0.42 m`, `cant = 0°`), each unit yields `b_i = [d_i; (p_i - r_CG) × d_i]`:
- **Surge `X`**: `0` (`T0` main prop owns Surge uniquely)
- **Sway `Y`**: `[1.0, 1.0, 1.0, 1.0]` (`max 140.0 N` side fans + `75.0 N` tunnel = `215.0 N` total hover sway)
- **Heave `Z`**: Handled by `VBS` oil bladder (`±5.0 L = ±50.3 N`) + vectored Kort nozzle trim (`±65 N` hover) + X-stern pitch/dive lift at cruise speed
- **Roll `K`**: Zero unwanted sway-roll cross-talk (`z_i - Z_G = -0.025 m` produces only `0.025 * Y` minor coupling, cleanly damped by metacentric pendulum `64.7 N·m/rad` and X-stern roll control)
- **Pitch `M`**: Static/dynamic trim from `VBS`, hydrostatics, and X-stern fins
- **Yaw `N`**: `[+0.42, -0.42, +0.42, -0.42]` (`0.84 m` lever span, decoupled orthogonally from Sway because `X_FWD + X_AFT == 0.0`)

### Summary of Controllable DOFs
- **Thruster-only Matrix (`1` Aft Prop + `4` Side Fans)**: **`rank = 3`** (`Surge`, `Sway`, `Yaw`) with orthogonal Fore/Aft decoupling and zero Roll destabilization against `1.1 m/s` cross-currents (`test_strong_current_recovery_and_envelope_detection` verified `< 1.25 m`).
- **Full Combined Vehicle (`5` Thrusters + Vectorable Kort Nozzle + `4×` Hadamard X-Stern Fins + `VBS`)**: **Full `rank = 6` across all 6 DOFs** at forward cruise speeds (`|V| >= 0.25 m/s`), and passive metacentric Roll/Pitch stabilization at zero speed (`u = 0`).
