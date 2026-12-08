# 01 — Project Overview & Status

- **Authoritative Physics**: `sota_interactive_backend.py` (`AUVSimulationBackend`, 20 Hz, `dt = 0.05 s`, RK4). Unity (`AUV_Telemetry_Client.cs`) is strictly a visualization and operator-input client (no `Rigidbody` physics fighting Python).
- **Vehicle**: Submerged 6-DOF AUV (`LENGTH = 2.5 m`, `DIAMETER = 0.32 m`, `MASS_DRY = 165.0 kg`, `VOLUME_BASE = 0.161 m^3`).
- **Coordinate Frames**:
  - Python Fossen NED (`{n}`): `x = North`, `y = East`, `z = Down (depth m)`; Body (`{b}`): `u = Surge`, `v = Sway`, `w = Heave`.
  - Unity World (left-handed Y-up): `X = East (y_n)`, `Y = Up (-z_n)`, `Z = North (x_n)`, via `AUV_Telemetry_Client.NedToUnityPosition` and `NedToUnityRotation`.

## Implementation Maturity Matrix
- **Verified**: 6-DOF Fossen dynamics + `Z_G` Coriolis energy conservation; fluid-relative currents (`nu_r = nu - R^T v_c`) + `rho(T,S,z)` & `mu(T,S)` environmental scaling; dynamic midpoint UKF with circular Euler mean; NDO disturbance estimation; 24-float (`96`-byte) UDP protocol + discrete `reset_sim` preservation; `ConditionedFossenPINN` (`sota_pinn_nndo_v2.onnx`); Unity UI Toolkit HUD & URP underwater scenery.
- **Known Limitations**: Interactive DO-MPC outputs generalized 6-DOF wrench (`[-300, 300] N/N*m`) with inverted aft RPM estimation rather than constrained fin-level control allocation; UKF observes full 12-state vector with synthetic Gaussian noise rather than asynchronous multi-rate DVL/USBL/IMU measurements.
