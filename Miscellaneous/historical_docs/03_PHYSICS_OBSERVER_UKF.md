# 03 — Fossen 6-DOF Physics, Environment, UKF & NDO

## Equations (`sota_auv_generator.py` & `sota_interactive_backend.py`)
1. **Plant**:
   `M(rho) * nu_dot + C_RB(nu) * nu + C_A(nu_r, rho) * nu_r + D(nu_r, rho, mu) * nu_r + g(eta, rho, vbs) = tau_cmd + tau_dist_ext`
2. **Fluid-Relative Current**:
   `nu_r = nu - [R_b_to_n(eta)^T * v_c_ned, 0, 0, 0]`, separating true water current velocity (`m/s`) from external disturbance forces (`N`).
3. **Environmental Coupling**:
   - `rho(T, S, z) = 1000 + 0.805*S - 0.065*T - 0.0045*T^2 + 0.0045*z` scales buoyancy `B`, added mass `M_A`, and quadratic drag `D_QUAD`.
   - `mu(T, S)` (Sharqawy-style empirical fit) scales linear viscous damping `D_LIN`.
   - `c(T, S, z)` (Medwin equation) drives DRFM `spoof_delay` and `spoof_doppler`.
4. **Coriolis Energy Conservation**:
   `compute_coriolis` includes `Z_G` off-diagonal `M_RB` momentum coupling (`p_rb = m*(v + omega x r_g)`, `pi_rb = I*omega + m*(r_g x v)`), guaranteeing `nu^T C(nu) nu == 0`.
5. **Dynamic UKF & NDO**:
   - UKF (`_ukf_fx`) integrates nominal Fossen dynamics via 2nd-order midpoint with circular Euler mean/residuals (`_ukf_state_mean`, `_ukf_residual`) and realistic heterogeneous `SENSOR_NOISE_STD`.
   - NDO: `z_dot = -L * (tau_cmd + tau_d_hat - C*nu - D*nu - g)`, `tau_d_hat = clip(z + L * M(rho) * nu, -150, 150)`.
