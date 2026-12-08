# V3.9 Master Validation Matrix & Acceptance Summary

**Commit Branch**: `v3.9-dynamics-stability`  
**Automated Suite**: `tests/test_backend.py` (18 tests) + `tests/test_v39_matrix.py` (10 tests)  
**Live Unity Verification**: `Unity 6000.6.3f1` (`PID 11580`), zero compile/runtime errors across Play Mode & 4 scenes (`v39_hud_manual_joysticks.png`, `v39_hud_sonar.png`, `v39_ghost_overlay.png`, `v39_engineering_inspection.png`, `v39_coastal_seabed.png`).

| ID | Requirement / Scenario | Before V3.9 (Baseline) | After V3.9 (Verified) |
| :--- | :--- | :--- | :--- |
| **A1/A2** | Manual +/-1.0 Surge stability | `+85°` gimbal flip at `3.45s`, `r=120°/s` | `max\|rpy\| <= [0.00°, 0.18°, 0.00°]`, `z=50.00m` |
| **B1/B2** | High velocity `+2.5 / -2.0 m/s` | Stable in pitch but un-ramped | `max\|rpy\| <= [0.00°, 0.05°, 0.00°]`, `z=50.00m` |
| **C/D/E** | Pure Sway `+1.2 m/s` depth hold | `+15.14°` roll, **`+2.47 m` depth sink** | `Δz < 0.03 m`, end roll `-0.08°`, transient `<= 5.52°` |
| **F** | Zero-input calm equilibrium | `14 RPM` wave jitter | `0 RPM` prop & side fans, exact depth equilibrium |
| **G/H/I** | ILOS Waypoint / Patrol / Survey | Sideways crabbing (`2°` yaw, `0.66 m/s`) | Smooth Adaptive ILOS turn (`~1.65 m/s`, `Δz <= 0.25m`) |
| **J1-J3** | Independent R/P/Y decoupling | Unactuated hover attitude spring sag | `14.78°` R / `15.16°` P / `90.82°` Y (`< 1°` cross) |
| **K** | Prop / Fan RPM & bubble accuracy | `>= 2-3/s` forced bubbles at `0 RPM` | Exact `0` bubbles when `\|RPM\| <= 25`, 8-fan orthogonal |
| **L** | Free-surface waterline flotation | Climbed out above `z = 0` | Physical Archimedes surface float `z ~ 0.13 m` |
| **M** | Solid seabed contact & friction | Tunneled freely past seabed | Halts solidly at `seabed_depth - 0.17 m` + skeg friction |
| **N** | Engineering Inspection isolation | Oscillated with waves, bubbles, DVL ON | `0 RPM`, `0°` drift, bubbles OFF, DVL OFF, `INSPECT LAB` |
| **O/P/Q** | Ghost, Sonar UI, Lighting, HUD | Missing | 5-mode Ghost/Side×2, `Painter2D` Sonar, 3 Lights, Dual V-Sticks |
