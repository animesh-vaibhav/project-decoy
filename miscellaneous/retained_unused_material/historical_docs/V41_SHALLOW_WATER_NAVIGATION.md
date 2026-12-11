# V4.1 Shallow-Sea Navigation & Bathymetry Path Planning

**Files**: [sota_interactive_backend.py](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/sota_interactive_backend.py), [AUVDashboardController.cs](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/animesh%20vaibhav/decoy/Assets/UI/AUVDashboardController.cs)

---

## Root Cause
Previously (`reproduce_v41_baseline.py`), `_generate_path_waypoints` copied `target_state[2]` without checking seabed topography or vehicle keel+DVL clearance, and `AUVDashboardController` clamped deep presets (`PATROL 14,-8,42`) directly onto `10.8 m` just `0.2 m` above the `11.0 m` sandy seabed. In `1_SHALLOW_UI_PATROL_CLAMP_10.8M`, the AUV struck the seabed **`149` times** (`clr = 0.17 m`) and scraped boulders.

## Engineering Solution
1. **Local Bathymetry (`evaluate_seabed_depth`)**: Supports `"flat"`, `"sloping"` (`terrain_slope_n/e`), and `"uneven"` undulating seafloor depths.
2. **Dynamic Clearance Envelope (`get_safe_depth_bounds`)**: Accounts for hull radius (`0.16 m`) + ventral DVL housing (`0.21 m`) + dynamic pitch margin (`1.25 m` minimum seabed clearance in waters `>= 4.5 m`, proportional `max(0.65, 0.28 * seabed)` in ultra-shallow bays, `>= 0.55 m` below water surface).
3. **Obstacle & Depth-Safe Planner (`plan_safe_waypoint`)**: Validates every Patrol, Survey, and Position waypoint against local seabed depth and `Coastal_Reef_Rocks` obstacle columns; automatically routes unsafe near-floor/deep presets onto safe mid-column cruise depth (`~0.48 * seabed`) and sets `waypoint_clamped_safe` (HUD bit `12`).
4. **Dashboard Bounds (`AUVDashboardController.cs`)**: Set `CoastalShowcase` slider max to `9.75 m` (`1.25 m` clearance above `11 m`) and shallow presets to `4.2–5.2 m`.

## Post-Fix Verification
- `1_SHALLOW_UI_PATROL_CLAMP_10.8M`: **`hits = 0`**, `z = [4.50..5.48 m]`, `clr = 5.52 m`, `max|roll| = 4.0°`.
- `2_VERY_SHALLOW_5M_SURVEY`: **`hits = 0`**, `z = [2.29..2.65 m]`, `clr = 2.35 m`.
- `6_SLOPING_SEABED_PATROL`: **`hits = 0`**, `z = [3.89..4.50 m]`, `clr = 5.50 m`.
