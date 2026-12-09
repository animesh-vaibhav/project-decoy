# V4.1 Eight Symmetrical Side Thrusters Configuration

**Files**: [sota_auv_generator.py](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/sota_auv_generator.py), [AUVVisualRig.cs](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/animesh%20vaibhav/decoy/Assets/Scripts/AUVVisualRig.cs)

---

## Symmetry Defect Corrected
In V4.0, `VERT_FAN_POSITIONS` staggered two forward-upper and two aft-lower thrusters diagonally around the hull (`4` asymmetric corners). When pitched vertically upward with the nose sonar facing upward, that configuration lacked `90°` rotational symmetry around the cylinder axis.

## Symmetrical 4 × 90° × 2 Cylindrical Layout
- **4 Circumferential Bays (`45°, 135°, 225°, 315°`, 90° apart)**:
  - Bay 0 (Port-Lower): `y = -0.215 m, z = +0.215 m`
  - Bay 1 (Port-Upper): `y = -0.215 m, z = -0.215 m`
  - Bay 2 (Stbd-Upper): `y = +0.215 m, z = -0.215 m`
  - Bay 3 (Stbd-Lower): `y = +0.215 m, z = +0.215 m`
- **2 Fans Vertically/Axially Separated at Each Position**: `x_fwd = +0.42 m`, `x_aft = -0.42 m` (strictly above/below each other when standing vertically sonar-up, completely clearing the central Zone 3 Port cutaway window).
- **1 Rear Axial Propeller**: `x = -1.24 m` inside Kort shroud.
- **Matrix Conditioning**:
  - `np.mean(ALL_8_POSITIONS, axis=0) == [0.0, 0.0, 0.0]` (`exact < 1e-9`).
  - `B_EIGHT_THRUSTERS` (`6 × 8`, `rank = 5`) + Aft Prop (`6 × 9`, `rank = 6`) -> **`cond(B9) = 2.38`** (improved from `4.55`), delivering equal `294.2 N` Sway / `294.2 N` Heave (`52 N/fan`) and `~126.5 Nm` Roll torque with non-starving proportional allocation.
