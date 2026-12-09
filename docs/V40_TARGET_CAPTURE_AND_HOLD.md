# V4.0 Target Approach, Braking, Capture & Station-Keeping (`HOLD`)

**Files**: [sota_interactive_backend.py](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/sota_interactive_backend.py), [AUV_Telemetry_Client.cs](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/animesh%20vaibhav/decoy/Assets/AUV_Telemetry_Client.cs), [AUVDashboardController.cs](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/animesh%20vaibhav/decoy/Assets/UI/AUVDashboardController.cs)

---

## 1. Six-State Mission Finite-State Machine
Encoded directly into UDP 5006 `flags` bits `8..10` (`(mission_state_id & 7) << 8`) and decoded live onto the Unity top-bar badge (`lblEnvelope`):
1. **`IDLE`** (`0`): Neutral origin rest (`0 RPM` prop).
2. **`PATH_FOLLOWING`** (`1`): `dist_xy > 5.0 m` or active `patrol`/`survey` leg; ILOS transit speed profile.
3. **`APPROACH`** (`2`): `0.95 m < dist_xy <= 5.0 m`; velocity bounded by stopping-distance braking curve $v_{\text{cap}} = \sqrt{2 \cdot 0.50 \cdot \max(\text{dist} - 0.30, 0)}$ so fast arrivals decelerate cleanly without target overshoot or circling.
4. **`CAPTURE`** (`3`): `dist_xy <= 0.95 m`; 8-fan precision terminal station-keeping + heading trim. Accumulates `_capture_dwell_s` when `dist_3d <= 0.60 m`, `v_horiz <= 0.25 m/s`, and `|yaw_err| <= 12°`.
5. **`HOLD`** (`4`): Latched (`_hold_latched = True`) after `0.50 s` dwell inside capture criteria; deadbanded smooth station-keeping without chatter.
6. **`RECOVERY`** (`5`): Triggered only if external disturbance/override pushes `dist_3d > 1.35 m` (hysteresis exit margin prevents noisy boundary oscillation between `HOLD` and `APPROACH`).
