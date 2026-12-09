# V4.1 Storm Recovery & Extreme-Condition Control

**Files**: [sota_interactive_backend.py](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/sota_interactive_backend.py), [sota_auv_generator.py](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/sota_auv_generator.py)

---

## Root Cause
Under shallow storm conditions (`curr = -1.15 / +0.85 m/s`, `H = 3.0 m`), previous velocity scaling `u_cruise * max(0.15, cos^2(err_yaw))` throttled surge speed below the opposing current whenever wave orbital slope yawed the nose `>35°`, blowing the vehicle backward along a bent arc (`7.38 m` Fossen / `6.62 m` PINN stall after 25 s). In addition, tangential clipping and aggressive roll PD gains injected wave-frequency roll chatter.

## Engineering Changes
1. Removed `cos^2` speed collapse (`cos_factor = max(0.32, cos(err_yaw))`) and lifted `u_cruise` cap (`2.25 m/s`) with physics stopping envelope `u_brake = sqrt(2 * 0.56 * max(dist - 0.25, 0))`.
2. Uncapped surge wrench clip (`800 -> 1080 N`) to utilize upgraded `MAX_AFT_RPM = 2500` headroom cleanly.
3. Tuned `ndo_gain` (`[2.2, 2.2, 2.0, 1.5, 1.5, 1.5]`) and softened roll/pitch damping (`7.5, -4.8` / `8.5, -5.2`) so orbital wave slopes do not excite roll oscillations.
4. Maintained clear hysteresis state transitions (`PATH_FOLLOWING -> APPROACH -> CAPTURE -> HOLD <-> RECOVERY`) plus transparent `envelope_exceeded` warning when disturbances exceed hardware saturation limits.

## Post-Fix Verification
- `3_SHALLOW_STORM_WAYPOINT_FOSSEN`: converged to **`end_err = 1.66 m` (`CAPTURE`)**, `hits = 0`, `max|roll| = 17.7°`.
- `4_SHALLOW_STORM_WAYPOINT_PINN`: converged to **`end_err = 1.70 m` (`CAPTURE`)**, `hits = 0`, `max|roll| = 15.5°`.
