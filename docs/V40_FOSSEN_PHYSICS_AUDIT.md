# V4.0 Complete Fossen 6-DOF Physics Audit

**Files**: [sota_auv_generator.py](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/sota_auv_generator.py), [sota_interactive_backend.py](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/sota_interactive_backend.py)

---

## 1. Governing 6-DOF Formulation
$$M(\nu)\dot{\nu} + C(\nu)\nu + D(\nu)\nu + g(\eta) = \tau + \tau_{\text{env}}$$

- **State Vector**: $\eta = [N, E, D, \phi, \theta, \psi]^T$ (NED meters, rad) integrated with quaternion/wrapped Euler RK4 at $dt = 0.05\text{ s}$ ($20\text{ Hz}$). Body velocity $\nu = [u, v, w, p, q, r]^T$.
- **Rigid-Body & Added Mass ($M = M_{RB} + M_A$)**: Verified symmetric positive definite (`test_fossen_mass_matrix_spd`). `M_rho` scales added mass linearly with local saltwater density $\rho(T, S, z)$.
- **Coriolis ($C(\nu) = C_{RB}(\nu) + C_A(\nu)$)**: Energy-conserving skew-symmetric structure (`test_coriolis_energy_conservation`: $v^T C(v) v = 0$). Uses wave-and-current-relative velocity $\nu_{\text{rel}} = \nu - \nu_c - \nu_{\text{wave}}$.
- **Damping ($D(\nu)$)**: Linear + quadratic hydrodynamic drag + aft tail weathervane damping (`D_M`) restoring pitch/yaw stability in forward flow.

---

## 2. Confirmed Hydrodynamic & Hydrostatic Defect Fixed in V4.0

### Root Cause: Surface & Shallow-Water Wave Roll Arm Bug (`compute_wave_velocity_and_forces`)
- **Defect**: Previous baseline multiplied wave orbital shear by full hull `LENGTH` (`2.5 m`) instead of radial beam lever when computing wave rolling moment `m_roll`, generating `~121 Nm` orbital roll torque—exceeding the side/vertical thruster roll budget (`30.8 Nm`).
- **Observed Impact Before Fix**:
  - `3_SURFACE_FLOAT_WAVES_1_5M`: capsized upside-down (`max|roll| = 177.6°`, `z = 2.28 m`).
  - `5_STORM_SHALLOW_COASTAL_11M`: capsized (`max|rpy| = [82.4°, 43.7°, 179.4°]`, `err = 4.61 m`).
  - `6_SHALLOW_WAYPOINT_NOISY`: `max|roll| = 75.0°`.
- **V4.0 Fix**: Replaced roll moment lever with hydrostatic cylindrical beam scale `0.28 * DIAMETER` and added physically consistent waterline immersion factor `sub_frac` + surface splash pitch/roll damping.
- **Post-Fix Result**: `3_SURFACE_FLOAT_WAVES_1_5M` stayed upright (`max|roll| = 3.8°`), `5_STORM_SHALLOW_COASTAL_11M` stayed upright (`18.6°`), and `6_SHALLOW_WAYPOINT_NOISY` settled with `0.08 m` error (`4.5°` roll).

---

## 3. Zero-Disturbance Equilibrium Verification
In calm water (`wave_height = 0`, zero current, `add_sensor_noise = False`), holding origin `(0, 0, 50)`:
- Position error `< 0.01 m` horizontal, `z = 50.000 ± 0.02 m` depth.
- Attitude remains `< 0.25°`.
- Aft axial propeller holds `0.0 RPM` and 4 horizontal side fans hold `0.0 RPM` (passive vertical trim <= 35 RPM compensates ~2.47 N positive buoyancy at 50 m).
