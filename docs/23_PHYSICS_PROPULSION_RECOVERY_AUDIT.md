# 23 — Physics, Propulsion, Waves & Recovery Audit (V3.2 Stages 3–5)

## 1. Authoritative 6-DOF Fossen Model & Parameter Provenance
In [sota_auv_generator.py](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/sota_auv_generator.py) and [sota_interactive_backend.py](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/sota_interactive_backend.py):

- **Design / Geometric Parameters**: `LENGTH = 2.5 m`, `DIAMETER = 0.32 m`, `MASS_DRY = 165.0 kg`, `VOLUME_BASE = 0.161 m^3`, `Z_G = 0.025 m`, `Z_B = -0.015 m` (CG below CB for passive metacentric stability).
- **Literature-Derived Physical Equations**:
  - Fossen (2011) 6-DOF relative-velocity dynamics:
    `M(rho)*nu_dot + C_RB(nu)*nu + C_A(nu_r, rho)*nu_r + D(nu_r, rho, mu)*nu_r + g(eta, rho, vbs) = tau_act + tau_wave + tau_dist_ext`
  - Medwin empirical sound speed `c(T, S, z)`.
  - Sharqawy-style dynamic viscosity `mu(T, S)` scaling linear skin friction `D_LIN`.
  - Airy linear wave theory (`compute_wave_velocity_and_forces`): `omega = 2*pi/T_w`, `k = omega^2 / g`, exponential depth decay `exp(-k*z)`.
- **Estimated Hydrodynamic & Actuator Parameters** (calibrated cylindrical AUV strip-theory estimates, not tank-measured):
  - Added mass: `X_u_dot=-12`, `Y_v_dot=Z_w_dot=-85 kg`, `K_p_dot=-0.15`, `M_q_dot=N_r_dot=-6.5 kg*m^2`.
  - Damping: `D_LIN = [12, 35, 35, 0.4, 4.5, 4.5]`, `D_QUAD = [28, 130, 130, 1.2, 18, 18]`.
  - Actuators: Aft prop (`MAX_AFT_RPM=2200`, `~798.6 N`), Flush tunnel (`MAX_LAT_THRUST=75 N`, `exp(-1.4*|u_r|)` decay), Optional Side Ducted Fans (`SIDE_FAN_MAX_THRUST=140 N`, `exp(-0.4*|u_r|)` decay), 4x X-Stern fins (`±25 deg`), VBS bladder (`±0.005 m^3`, `0.0005 m^3/s`).

## 2. Why Environmental Recovery Previously Failed (§8)
1. **Unmodeled Actuator Saturation vs. Broadside Quadratic Drag**: A `1.0 m/s` cross-current exerts `35*1 + 130*1^2 = 165 N` laterally, exceeding the single `75 N` flush tunnel thruster (`MAX_LAT_THRUST`), and tunnel authority decays as `exp(-1.4*|u_r|)` during forward motion.
2. **Fixed Heading Without Weathervaning**: Holding `psi = 0°` broadside forces the low-authority lateral thruster to fight peak drag instead of turning the bow (`psi_ref`) so the `798 N` aft propeller works along the low-drag surge axis (`D_QUAD[0] = 28`).
3. **Frozen VBS**: `current_env[4]` was previously fixed at `0.0 m^3`, ignoring the `±50 N` VBS pump capability.

## 3. V3.2 Cascaded Control & Actuator Allocation Architecture (§7)
- **Single Authoritative Loop**: Outer Guidance (LOS + auto-weathervaning `psi_ref` + rate-limited VBS bladder trim) -> Body-frame DO-MPC (`Fossen` or `ConditionedFossenPINN` + `NDO`) -> Exact physical `allocate_actuators()` -> Saturation & operating-envelope monitor (`envelope_exceeded`).

## 4. Underwater Acoustic Sonar vs. EM Radar Scope (§11)
- **Underwater Acoustic (Simulated)**:
  - **DRFM Acoustic Decoy**: `12–38 kHz` sonar ping, Medwin sound speed `c(T,S,z)`, spoofed echo delay `2R/c`, artificial Doppler shift.
  - **4-Beam Janus DVL**: Downward seabed acoustic lock beams (`altitude = 75 - z` m).
- **Above-Water EM Radar (Out of Underwater Scope)**: Seawater conductivity attenuates RF radar within centimeters; HUD explicitly marks EM Radar as `ATTENUATED SUBMERGED (z > 1 m)` (only relevant at surface `z <= 1 m`).
