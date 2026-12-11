# V4.0 Actuator Allocation Matrix Audit (`B_EIGHT_THRUSTERS`)

**Files**: [sota_auv_generator.py](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/sota_auv_generator.py), [test_v40_matrix.py](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/tests/test_v40_matrix.py)

---

## 1. Allocation Matrix Properties ($\tau = B f$)
- **4-Side + Aft Baseline (`B_SIDE_THRUSTERS`, `6 × 4` lateral + `1` aft surge)**: Controls Surge, Sway, Pitch, Yaw (`rank(B_side)=2` on Sway/Yaw/Roll coupling), leaving direct Heave dependent on VBS + forward X-fin pitch lift.
- **8-Side + Aft Configuration (`B_EIGHT_THRUSTERS`, `6 × 8` side + `1` aft surge)**:
  - `B_EIGHT_THRUSTERS.shape == (6, 8)`, `np.linalg.matrix_rank(B_EIGHT_THRUSTERS) == 5` (Sway, Heave, Roll, Pitch, Yaw).
  - Augmented 9-actuator matrix `[B_aft, B_EIGHT_THRUSTERS]` (`6 × 9`) has **full `rank = 6`** (complete 6-DOF hover force + torque controllability at zero forward speed).
  - Balanced symmetric `[±0.42, ±0.22, ∓0.21]` lever arms (`np.sum(VERT_FAN_POSITIONS, axis=0) == [0, 0, 0]`).

---

## 2. Priority Saturation Clipping (Heave vs Roll/Pitch)
In `8fan` saturation, unconstrained pseudo-inverse clipping could exhaust vertical thrusters on heave and collapse roll/pitch restoring torque in heavy waves. V4.0 applies:
1. Roll/Pitch torque demand prioritized within the 4V vertical group (`[K, M]`) before distributing remaining vertical thrust budget (`[Z]`) evenly across all 4 vertical thrusters.
2. Yaw torque prioritized cleanly with lateral sway across the 4H equatorial thrusters.
3. Normalized `saturationRatio` reflects true bottleneck utilization (`sat >= 0.99` sets `envelope_exceeded` flag bit 1).

Verified by `test_v40_eight_fan_allocation_geometry_and_priority` and `test_v39_inspection_isolation_and_8fan_rank_and_ext_packet`.
