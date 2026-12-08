# V3.9 Bug & Defect Resolution Tracker

| Issue | Severity | Component | Root Cause Identified | Resolution | Status |
| :--- | :--- | :--- | :--- | :--- | :--- |
| **V39-01** | Critical | `sota_auv_generator.py` / `backend` | Missing aft X-fin/shroud weathervane stabilization above `0.94 m/s` + manual pitch torque clipped at `45 Nm` | Added physical tail weathervane restoring + slew-shaped surge + CG pitch feedforward + `120 Nm` manual actuator limit | **CLOSED** |
| **V39-02** | High | `sota_auv_generator.py` / `velocity` | `SIDE_FAN_POSITIONS` offset `0.025 m` above CG + body `w_ref=0` allowed `v * sin(phi)` sinking | Aligned fans at `z = Z_G` (`0` roll arm) + Earth-frame `z_dot` trim + ramped sway acceleration | **CLOSED** |
| **V39-03** | High | `sota_interactive_backend.py` | Outer `position` loop fixed yaw to `0°` in calm water + `2/3 m/s` cap | Implemented Adaptive ILOS heading controller + smooth `32°/s` slew turn rate + dual station-keeping | **CLOSED** |
| **V39-04** | High | `sota_interactive_backend.py` / `Unity` | No free-surface partial buoyancy curve (`z <= 0.16 m`) or solid seabed collision contact | Implemented waterline Archimedes submergence (`sub_frac`) + seabed normal reaction (`seabed - 0.17 m`) + `MeshCollider` sync | **CLOSED** |
| **V39-05** | Medium | `AUVVisualRig.cs` / `SimulationSessionManager.cs` | Wake bubble clamps forced `2..3/s` particles at `0 RPM` + Inspection left waves/DVL running | Added `25 RPM` wake deadband + `inspection_mode` UDP isolation (`INSPECT LAB`) | **CLOSED** |
| **V39-06** | Medium | `AUV_Telemetry_Client.cs` | `SampleScene` serialized `useRawPose = false` masking dynamics | Enforced `useRawPose = true` default + toggled cleanly via `RAW POSE` button | **CLOSED** |
| **V39-07** | Enhancement | `AUVVisualRig.cs` / `UI` | No Ghost Comparison, 2D Sonar radar, Virtual Joysticks, or Lighting toggles | Delivered 5-variant Ghost/Side×2, `Painter2D` Sonar, 3 Lights, Dual Virtual Joysticks & Resets | **CLOSED** |
