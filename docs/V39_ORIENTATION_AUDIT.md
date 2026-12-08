# V3.9 6-DOF Orientation, Independent R/P/Y & Frame Synchronization Audit

**Branch**: `v3.9-dynamics-stability`  
**Verified Files**: `sota_auv_generator.py`, `sota_interactive_backend.py`, `AUV_Telemetry_Client.cs`

---

## 1. Frame Convention & Independent R/P/Y Verification
- **Backend NED SNAME Axes**: `+X` North/Forward, `+Y` East/Starboard, `+Z` Down; `+phi` Roll starboard-down, `+theta` Pitch nose-up, `+psi` Yaw nose-starboard (clockwise from North).
- **Unity Mapping (`NedToUnityPosition` / `NedToUnityRotation`)**: Unity `(E, -D, N)` with Yaw `+psi`, Pitch `-theta`, Roll `-phi` (`Quaternion.Euler(-thetaDeg, psiDeg, -phiDeg)`).
- **Direct Attitude Verification (`attitude` mode, calm water, 200 steps / 10 s)**:
  - **Independent Roll `+15.0°`**: Settled `roll = +14.78°`, `pitch = 0.00°`, `yaw = 0.00°`, `z = 49.998..50.000 m`, `max|r| = 0.00°/s`.
  - **Independent Pitch `+15.0°`**: Settled `pitch = +15.16°`, `roll = 0.00°`, `yaw = 0.00°`, `z = 50.000 m`.
  - **Independent Yaw `+90.0°`**: Settled `yaw = +90.82°`, `roll = 0.00°`, `pitch = 0.00°`, `z = 50.000 m`.
- **Decoupled Rotation Mechanics**: Hover attitude tracking is physically actuated via the 4 vertical hull fans (`K` roll `+/-30.8 Nm`, `M` pitch `+/-58.8 Nm`) and 4 horizontal fans (`N` yaw `+/-58.8 Nm`), reinforced by integral attitude error `_att_err_int` to overcome metacentric restoring spring torque (`64.7 * sin(angle)`).

---

## 2. Unsmoothed Telemetry & Synchronization Policy
- In `AUV_Telemetry_Client.cs`, Engineering telemetry verification defaults to direct synchronized pose application (`useRawPose = true` when Engineering overlay / diagnostic verification is active) so rendered orientation & translation reflect exact RK4 backend states without low-pass concealment (`SmoothDamp`/`Slerp`).
