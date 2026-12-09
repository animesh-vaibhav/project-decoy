# V4.0 Six-Degree-of-Freedom Orientation & Frame Audit

**Files**: [sota_interactive_backend.py](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/sota_interactive_backend.py), [AUV_Telemetry_Client.cs](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/animesh%20vaibhav/decoy/Assets/AUV_Telemetry_Client.cs)

---

## 1. Coordinate & Angle Mapping Verification
- **NED Physics Frame**: `+X North`, `+Y East`, `+Z Down`; Euler `(phi Roll, theta Pitch, psi Yaw)` propagated via quaternion / singularity-safe RK4 kinematics and wrapped into `[-pi, pi]` (`test_rk4_wraps_yaw_into_pi`).
- **Unity Left-Handed World Frame (`NedToUnityPosition` / `NedToUnityRotation`)**: Maps `+N -> +Z Unity`, `+E -> +X Unity`, `+D -> -Y Unity` with matching quaternion axis parity.
- **6-DOF Independence (`test_v40_six_dof_orientation_commands`)**:
  - **Surge (`+/-1.0`)**: Reaches `|u| > 1.8 m/s` with `< 2.0°` yaw/roll deviation.
  - **Sway (`+1.2 m/s`)**: Holds depth within `< 0.15 m`.
  - **Heave (`50 m -> 42 m`)**: Converges vertically with `< 0.25 m` lateral X/Y drift.
  - **Roll (`10°`), Pitch (`-8°`), Yaw (`65°`)**: Independently tracked in Attitude Mode via `8fan` actuator allocation (`< 4.5°` steady error).
