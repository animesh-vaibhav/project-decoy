# V4.0 Propulsion Configuration (9-Unit: 8 Side Ducted Fans + Aft Axial Rotor)

**Files**: [sota_auv_generator.py](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/sota_auv_generator.py), [AUVVisualRig.cs](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/animesh%20vaibhav/decoy/Assets/Scripts/AUVVisualRig.cs), [AUVDashboardController.cs](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/animesh%20vaibhav/decoy/Assets/UI/AUVDashboardController.cs)

---

## 1. Physical Geometry Verification
Previously, Python modeled 8 side thrusters mathematically, whereas Unity `AUVVisualRig.cs` constructed only 4 equatorial Port/Starboard horizontal pods (`2` bays × `2` axial stations), omitting the 4 vertical/bilge pods. V4.0 restores **all 8 physical side-mounted ducted fans across 4 circumferential bays × 2 axial stations (`z = +0.42 m` fwd, `-0.42 m` aft)** plus the **1 aft skewed bronze axial propeller** inside its Kort nozzle.

### Exact Layout Coordinates (NED Body Frame / Unity Local)
- **Horizontal 4H Pods (`Side_Duct_Fans/Port_*`, `Stbd_*`)**: `z_fwd/aft = ±0.42 m`, `y_port/stbd = ±0.305 m`, equatorial CG trim `z_NED = +0.025 m` (`Unity y = -0.025 m`), Sway + Yaw thrust vectoring.
- **Vertical 4V Pods (`VERT_FAN_POSITIONS`)**: `x = ±0.42 m`, `y = ±0.22 m` (`±0.22 m` shoulder/bilge beam offset), `z = ∓0.21 m` (`Unity ±0.21 m` vertical offset) across 4 symmetric bays -> zero net moment imbalance ($\sum x = \sum y = \sum z = 0$) -> Heave + Roll + Pitch authority.
- **Aft Axial Main Propeller**: `z = -1.24 m`, Surge propulsion up to `+/-2200 RPM` with `0 RPM` idle rest at zero demand.

---

## 2. Independent Telemetry & Visual Coupling
- UDP Packet (5006, `42f`) carries independent channels for `aft_rpm`, `side_fan_rpms[4]` (`PF, PA, SF, SA`), and `vert_fan_rpms[4]` (`VPF, VPA, VSF, VSA`).
- `AUVVisualRig.SetTelemetryActuators(...)` drives individual rotor angular velocity, shroud intake glow emission, and micro-bubble particle emission separately for all 8 side fans plus aft prop.
- Verified in live Unity `SampleScene` (`VerifyV40UnityPlay.Run()`): `FanPods=8/8`, zeroed to `0 RPM` at `IDLE` equilibrium, and all `8` RPM values rendered in the Dashboard telemetry card (`Fans (4H | 4V)`).
