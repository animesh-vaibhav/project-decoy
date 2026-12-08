# V3.5 Physics, Control & Guidance Audit

## 1. Symmetric 5-Thruster Layout Alignment
Matched [sota_auv_generator.py](../sota_auv_generator.py) constants directly to `AUVVisualRig.cs`:
- 4 side ducted fans mounted flush at `x_fwd = +0.42 m`, `x_aft = -0.42 m`, `y = ±0.305 m`, `0°` cant (`SIDE_FAN_CANT_DEG = 0.0`), `35.0 N/unit` (`140 N` total sway).
- Prioritizes sway station-keeping with decoupled differential fore/aft yaw (`±38.5 N·m`) and eliminates roll-sway cross-coupling observed during canted prototype tests.

## 2. Guidance & Pilot Control Modes (`sota_interactive_backend.py`)
`AUVSimulationBackend.apply_ui_payload()` and `compute_do_mpc()` support 4 distinct modes:
1. **`position` (XYZ Hold)**: Waypoint tracking with VBS depth trim and cross-current weathervaning assist.
2. **`velocity` (UVW Track)**: Body-frame surge/sway/heave velocity regulation.
3. **`attitude` (RPY Track)**: Holds target `(x, y, z)` gently via VBS/position gains while tracking `target_roll_deg`, `target_pitch_deg`, and `target_yaw_deg` using `tanh(err[3:6] * 2.0)` to remove quadratic deadband near level attitude.
4. **`manual` (6-DOF Fly-By-Wire)**: Maps normalized `[-1, 1]` axes (`manual_surge`, `manual_sway`, `manual_heave`, `manual_roll`, `manual_pitch`, `manual_yaw`) through `allocate_actuators()`. Compensates passive net heave buoyancy (`g_passive[0:3]`) while keeping metacentric righting stiffness (`Z_G > Z_B`), cancels bare-hull rotational Munk destabilization (`+c_fossen[3:6]`), and adds uncommanded SAS roll/pitch/yaw trim so the vehicle accelerates straight under pure forward throttle without pitch or yaw diverge.

## 3. CTD, Waves, NDO, UKF & ONNX PINN
- Continuous 12-DOF RK4 integration with circular angle wrapping (`ukf` uses Merwe scaled sigma points with `hx`/circular residual & mean).
- Medwin speed of sound, Sharqawy-style viscosity fit, and seawater density $\rho(T, S, z)$ update dynamically on every UI packet.
- Polar current inputs (`current_speed`, `current_dir_deg`) supported natively alongside Cartesian (`current_vx`, `current_vy`) and injected body forces (`dist_force_x/y`).
