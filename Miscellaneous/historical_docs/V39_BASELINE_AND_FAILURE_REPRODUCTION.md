# V3.9 Baseline Audit and Failure Reproduction

**Branch**: `v3.9-dynamics-stability` (forked from `3711ce6` on `v3.8-vehicle-response-recovery`)  
**Target Environment**: HP EliteBook 6 G1a (`AMD Ryzen AI 7 350`, `AMD Radeon 860M`, `32 GB RAM`), `Unity 6000.6.3f1`, `URP 17.6.0`, Python `20 Hz` backend (`dt = 0.05 s`).

---

## 1. Pre-Repair Verification Baseline
- `pytest tests/test_backend.py -v`: **18 passed** (with mocked/deterministic assertions intact from V3.8).
- `verify_unity_cs.py`: Runtime + Editor zero compilation errors.
- `check_ui_contracts.py`: `147` UXML IDs, `0` missing USS classes, `32` JSON keys verified.
- Live Unity Editor (`PID 11580`, IPC port `7801`): `consoleErrors: 0`, `consoleWarnings: 0`.

---

## 2. Quantified Reproduction Matrix (Issues A–Q)

| ID | Scenario / Condition | Observed Baseline Behavior | Root Cause Confirmed in Code |
| :--- | :--- | :--- | :--- |
| **A1/A2** | `+1.0` / `-1.0` Manual Surge (`wave=0`, `15s`) | Accelerates to `u = 3.31 m/s`, pitches violently to `+85°` gimbal clamp at `t = 3.45 s` (`q = +150.9°/s`), then Euler flip `rpy = [-146.9°, 55.2°, -179.1°]`, `max|r| = 120.2°/s`, `sat = 2.00`. | (1) Rigid-body CG coupling `M_rb[0,4] = MASS_DRY * Z_G = +4.125` induces nose-down pitching during surge acceleration (`450 N`); (2) Uncompensated Munk pitch moment `(X_u_dot - Z_w_dot) * u * w = +73 * u * w` exceeds metacentric restoring stiffness `BG*W = 64.7 Nm/rad` above `u = 0.94 m/s`, and neutral X-fins lacked passive tail-fin AoA weathervane stabilization; (3) `manual` mode clipped `tau_manual[4]` at `+/-45 Nm` (discarding half of `~85 Nm` fin torque) and lacked pitch/depth SAS hold. |
| **B1/B2** | High-velocity `target_vx = +/-2.5 m/s` (`15s`) | `x = 34.4 m`, `z = 50 -> 50.486 m`, `rpy = [0, -2.74°, 0]` (stable only because `velocity` mode subtracts `c_forces`). | Lacks step-input acceleration rate limiting and depth trim consistency under combined lateral/pitch load. |
| **C/D** | Neutral equilibrium (`wave=0`, `0` input) & `0.6 m` waves at `50 m` | Still water equilibrium holds `[0, 0, 50.000]`, `rpm = 0`, passive vertical trim `tau_z = 2.482 N`. With `wave = 0.6 m`, tiny `rpm = 9.5..14.3` flicker at `50 m`. | Near-surface waves + `velocity`/`manual` mode missing Earth-frame `z_dot` trim cause heave oscillations when rolling/pitching or operating shallow. |
| **E** | Pure Sway (`target_vy = +1.2 m/s`, `15s`) | **Rolls `+15.14°` and drops depth `+2.467 m` (`50.000 -> 52.467 m`)**. | (1) `M_rb[1,3] = -MASS_DRY * Z_G` accelerates roll `-p` during sway; (2) `velocity` mode regulates body `w_ref = 0` rather than Earth-frame `z_dot = 0`, leaking `v * sin(phi)` directly into vertical sinking! |
| **F** | Unsmoothed motion audit | `AUV_Telemetry_Client.cs` sets `useRawPose = false` (`smoothTime = 0.08s`, `Slerp(..., 10*dt)`), masking physics lag/jitter. | Visual smoothing defaults to ON instead of raw synchronized pose verification. |
| **G/H/I** | Patrol `(14,-8,42)`, Survey `(6,4,12)`, Waypoint `(25,20,50)` (`15s`) | **`G` only reaches `(11.82,-7.36,46.62)`**, heading stays `2.19°` (target bearing `-29.7°`), **crabs sideways** with `rpy = [5.98°, -21.66°, 2.19°]`, `max u = 0.66 m/s`. | `position` mode only triggers `weathervaning_active` if cross-current `|tau_d_hat[1]| > 0.4 * lat_cap` (`64 N`); in calm water yaw stays at `0°`, AND `pos_smooth = tanh(e) * min(|e|, 2.0)` caps speed at `2/3 = 0.667 m/s`! |
| **J/K** | 6-DOF R/P/Y & Prop/Fan RPM check | `mainPropeller` & `sideImpellers` spin cleanly on non-zero RPMs, **but `AUVVisualRig.cs` lines 716 & 721 force `Clamp(..., 2f, 45f)` wake/mist particles even at `0 RPM`!** | Hover fin authority (`q_inf` min `0.05 -> 0.47 Nm` vs `64.7*sin(phi)` restoring) also limits static roll/pitch torque unless ducted actuators/fins flow cleanly. |
| **L** | Surface proximity (`z -> 0 m`) | Vehicle can fly above `z = 0` or oscillate unrealistically (`clip` only prevents `< 0` inside telemetry UI, not waterline hydrostatics). | Missing waterline partial-submergence buoyancy curve `(W - B(z))` for `z <= HULL_RADIUS`. |
| **M** | Seabed collision (`z >= seabed_z`) | **Vehicle passes freely through seabed** (`Plane` at `-75m` SampleScene / `-11m` CoastalShowcase). | No active `seabed_z` sync to Python + no solid normal-reaction / friction contact physics or Unity deck collider enforcement. |
| **N** | `EngineeringInspection` scene oscillation | Vehicle oscillates with `0.6 m` waves, fires `DVL` beams at empty air/deck, and emits prop wake/mist bubbles. | `SimulationSessionManager.cs` leaves simulation unpaused and `showWakeBubbles` / `showDvlBeams` enabled during `EngineeringInspection`. |
| **O/P/Q** | Ghost Comparison, Sonar UI, Lighting & Virtual Joysticks | Only exclusive variants (`OriginalCutaway` vs `EnhancedRestored`), basic `DRFM_Sonar_Ring` line, no interactive sonar panel, single fixed lighting rig, no on-screen dual virtual joysticks. | Requires URP Ghost overlay / side-by-side comparison, upgraded Sonar & lighting toggles, larger readable dashboard + dual virtual joysticks & logical resets. |

---

## 3. Open-Loop vs Closed-Loop Surge Diagnostic (`Fx = 200 / 450 / 1600 N`, `wave = 0`)
- Open-loop `_plant_derivatives` (`Pure Fx = 200 N, tau_M = 0`): finishes at `theta = -85°`, `q = -24.56°/s`, `z = 65.95 m`.
- Open-loop `_plant_derivatives` (`Pure Fx = 450 N, tau_M = 0`): finishes at `theta = -85°`, `q = -75.67°/s`, `z = 63.70 m`.
- Closed-loop `manual_surge = +1.0`: `t=1.05s` reaches `u=2.17 m/s, theta=-7.06°`; `t=2.55s` reaches `u=3.29 m/s, w=+0.29 m/s, theta=+4.59°, tau_cmd[4]=-45.0 Nm` (controller saturated); `t=3.45s` hits `+85.0°` pitch gimbal clamp (`q=+138.6°/s`, `sat=2.00`).
