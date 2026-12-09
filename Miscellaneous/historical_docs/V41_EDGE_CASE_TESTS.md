# V4.1 Edge-Case & Full Regression Test Results

**Branch**: `v4.1-architecture-navigation-visual-upgrade`  
**Verification Run**: `pytest tests/test_backend.py tests/test_v39_matrix.py tests/test_v40_matrix.py tests/test_v41_matrix.py -v` (`94.07s` / `1m34s`)  
**Total Result**: **56 PASSED, 0 FAILED, 0 SKIPPED**

## 1. Test Suite Breakdown

| Suite File | Cases | Outcome | Scope Verified |
|---|---|---|---|
| `tests/test_backend.py` | 18 | **18 / 18 PASSED** | Fossen M SPD, RK4 yaw wrapping, CTD monotonicity, Coriolis skew symmetry, NDO/UKF convergence, UDP drain/latch/reset, 4/8 side-fan allocation, velocity/attitude/manual modes, calibrated ONNX outputs, strong-current envelope detection |
| `tests/test_v39_matrix.py` | 10 | **10 / 10 PASSED** | Calm equilibrium zero-RPM, +/-1.0 surge no spin, pure sway depth stability, ILOS patrol/survey coherence, independent roll/pitch/yaw decoupling, waterline & solid seabed contact, inspection isolation |
| `tests/test_v40_matrix.py` | 12 | **12 / 12 PASSED** | V4.0 zero-disturbance equilibrium, high forward/reverse surge, sway/heave decoupling, 6-DOF orientation, 8-fan priority allocation, capture/hold hysteresis, shallow coastal storm, storm escalation, PINN fin smoothing, high-speed seabed contact |
| `tests/test_v41_matrix.py` | 16 | **16 / 16 PASSED** | All V4.1 upgrades & extreme operating edge cases (details below) |
| **Total** | **56** | **56 / 56 PASSED** | Zero skipped assertions, zero relaxed physics constraints |

## 2. Detailed V4.1 Matrix (`tests/test_v41_matrix.py`)

1. `test_v41_shallow_navigation_terrain_and_reef_clearance[terrain_cfg0..3]` (4 cases):
   - Very shallow (`4.8 m` flat, Survey), coastal (`11.0 m` flat, Patrol), sloping (`10.5 m`, `-0.14` slope, Patrol), and uneven (`11.0 m` undulating, Survey) all ran `360` steps with `hits == 0` and local clearance `> 0.55 m`.
   - Reef column push check on `(5.4, -6.2, 4.5)` at `11.0 m` depth confirmed `waypoint_clamped_safe == True` and `hypot >= 2.0 m`.
2. `test_v41_shallow_storm_recovery_and_current_reversal[fossen, pinn]` (2 cases):
   - Transited to `(16.0, -8.0, 4.5)` at `11.0 m` seabed against `[-1.10, +0.75] m/s` (`1.33 m/s` diagonal current + `2.8 m` waves) within `< 2.2 m`, zero seabed hits, pitch/roll `< 35°`, then survived sudden reversal to `[+0.90, -0.60] m/s` settling `< 0.90 m` and `< 10°` roll.
3. `test_v41_symmetrical_eight_thrusters_and_mass_preservation`:
   - Verified `MASS_DRY == 165.0 kg`, `8x3` thruster bays mean `(0, 0, 0)`, `rank(B9) == 6`, `cond(B9) == 2.38 < 3.0`, and stable `4fan` fallback (`< 0.8 m`).
4. `test_v41_vertical_sonar_up_maneuver_and_translation[fossen, pinn]` (2 cases):
   - Reached vertical sonar-up posture (`R_bn[2,0] < -0.96`, within `16°` of zenith) cleanly with quaternion kinematics and translated to `(3.0, -2.0, 46.0)` within `< 0.70 m`.
5. `test_v41_extreme_target_geometries` (5 cases):
   - Targets behind `(-16, 0, 50)`, 36 m directly above `(0, 0, 14)`, 38 m directly below `(0, 0, 88)`, micro-step `(0.3, -0.2, 50.1)`, and distant diagonal `(28, -22, 44)` all settled within `< 1.0 m`.
6. `test_v41_high_initial_vel_large_yaw_err_and_resets`:
   - Recovered from `[u=2.4, v=-1.1] m/s` + `175°` yaw error to `(8, 4, 48)` `< 0.70 m`, followed by repeated `pinn`/`fossen` resets with finite states near `50.0 m`.
7. `test_v41_onnx_latency_and_fallback_resilience`:
   - Verified mean CPU ONNX latency `< 5.0 ms` and finite fallback stepping when `ort_session` is `None`.
