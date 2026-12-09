# 02 — System Architecture & Data Flow

```text
Unity HUD (AUVDashboardController)
   │  slider / button events (20 Hz or on-change)
   ▼
AUV_Telemetry_Client.SendInteractiveData()  ──[UDP 127.0.0.1:5005 JSON]──▶ drain_latest_ui_packets()
                                                                                │
                                                                                ▼
Unity Transform, Prop, Waypoint, UKF Marker ◀──[UDP 127.0.0.1:5006 96B]── AUVSimulationBackend.step()
   ▲                                                                            ├─ CTD: rho(T,S,z), c(T,S,z), mu(T,S)
   │  AUV_Telemetry_Client.ReceiveData()                                        ├─ Dynamic UKF (midpoint fx, circular mean)
   └────────────────────────────────────────────────────────────────────────────├─ NDO: tau_d_hat = z + L * M(rho) * nu
                                                                                ├─ DO-MPC (Fossen analytical or PINN ONNX)
                                                                                ├─ RK4 plant (fluid-relative nu_r + ext tau_d)
                                                                                └─ DRFM acoustic spoof delay & Doppler
```

## UDP Packet Schemas
- **Unity → Python (`127.0.0.1:5005`, UTF-8 JSON)**:
  `target_x`, `target_y`, `target_z`, `current_vx`, `current_vy`, `dist_force_x`, `dist_force_y`, `temperature`, `salinity`, `drfm_freq_hz`, `drfm_dist_m`, `drfm_vel_mps`, `controller_mode` (`"fossen"|"pinn"`), `reset_sim` (`bool`, preserved across queue drain). Legacy keys `ocean_current_x/y` remain accepted as external force aliases.
- **Python → Unity (`127.0.0.1:5006`, 96 bytes = `24 × float32` little-endian)**:
  - `[0..5]`: `x, y, z, phi, theta, psi` (NED truth)
  - `[6..7]`: `u, v` (m/s)
  - `[8..9]`: `spoof_delay (s), spoof_doppler (Hz)`
  - `[10..12]`: `tau_cmd[0..2]` (Surge, Sway, Heave N)
  - `[13..15]`: `ukf_x, ukf_y, ukf_z` (NED UKF estimate)
  - `[16..18]`: `tau_d_hat[0..2]` (NDO estimate N)
  - `[19..20]`: `rho (kg/m^3), c_sound (m/s)`
  - `[21..23]`: `w (m/s), aft_rpm, sim_time_s`
