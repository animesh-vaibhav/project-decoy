# V4.1 Guidance & Station-Keeping State Machine

**Files**: [sota_interactive_backend.py](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/sota_interactive_backend.py), [AUV_Telemetry_Client.cs](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/animesh%20vaibhav/decoy/Assets/AUV_Telemetry_Client.cs)

---

## State Machine Architecture
`PATH_FOLLOWING` -> `APPROACH` -> `CAPTURE` -> `HOLD` (latched via `0.50 s` dwell inside `dist_3d <= 0.60 m`, `v_horiz <= 0.25 m/s`, `|yaw_err| <= 12°`) -> `RECOVERY` (only on excursion `> 1.35 m`).

- **Adaptive ILOS + Overshoot Return**: Tracks smooth lookahead `delta = clip(0.85 * dist_xy, 2.5, 5.5)` on path legs, while `along_overshoot > -0.25` in single-waypoint mode switches directly to target bearing `atan2(err_y, err_x)` to eliminate downstream drift after external pushes.
- **Patrol & Survey Continuity**: Continuous lookahead corner switching + bathymetry-safe leg clamping (`plan_safe_waypoint`) maintains mid-column depth cleanly across turns without seabed scraping or circular hunting.
- **Target Approaches**: Deceleration governed by `u_brake = sqrt(2 * 0.56 * max(dist_xy - 0.25, 0))`, verified for targets behind, above, below, very close (`0.3 m`), and distant (`36 m`).
