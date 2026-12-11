# V4.1 Optional Vertical Sonar-Up Orientation

**Files**: [sota_auv_generator.py](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/sota_auv_generator.py), [sota_interactive_backend.py](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/sota_interactive_backend.py), [AUVDashboardController.cs](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/animesh%20vaibhav/decoy/Assets/UI/AUVDashboardController.cs)

---

## Singularity-Free Quaternion Kinematics & Control
- **Previous Limitation**: `compute_kinematics` used `tan(theta) / sec(theta)` Euler derivatives and clamped `theta <= 85°`, causing gimbal singularity when pointing the bow sonar dome skyward (`+90°` pitch).
- **V4.1 Architecture**:
  - Propagates unit quaternion `self.q_bn` inside RK4 (`_plant_derivatives_quat`: `q_dot = 0.5 * q ⊗ [0, p, q, r]`, `R_bn = quat_to_rot(q)`) and evaluates restoring forces directly from body-projected Down vector `d_down = R_bn[2, :]`.
  - Guards UKF sigma-point Euler denominator `c_th_safe` smoothly near `±90°`.
  - Computes shortest-arc 3D rotational error `quat_attitude_error_body(q_bn, q_des)` cleanly across arbitrary `0° <-> +90°` transitions (`24°/s` slew).
  - Projects 3D NED target errors through `R_bn.T`: in Sonar-Up vertical pose, the **Aft Axial Propeller** maintains Earth Depth (`-Z_NED`) while all **8 Symmetrical Side Ducted Fans** translate North/East horizontally and stabilize roll/yaw around the vertical cylinder.

## Live Verification
- `5_VERTICAL_SONAR_UP_MODE`: Reached **`90.0°` pitch (`HOLD`, `end_err = 0.21 m`, `hits = 0`)**.
- Verified in live Unity `SampleScene` (`v41_vertical_sonar_up.png`): vehicle stood vertically sonar-up at `(2.42, -1.43, 46.42 m)` with all 8 symmetrical cylinder pods active around the hull.
