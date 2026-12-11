# V4.0 PINN / ONNX Fin Instability Root-Cause Audit

**Files**: [sota_interactive_backend.py](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/sota_interactive_backend.py), [sota_auv_generator.py](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/sota_auv_generator.py), [train_conditioned_pinn.py](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/train_conditioned_pinn.py)

---

## 1. Quantified Pre-Fix Failure (`1b8ced7`)
- `9_PINN_HOVER_NOISY`: Extreme **`49.69 deg/step`** (`±25°` full-throw fin slamming every 50 ms frame).
- `8_WAYPOINT_SETTLING_PINN_NOISY`: **`29.6°` transient pitch overshoot** during transit.

---

## 2. Three Confirmed Root Causes
1. **Training Model Bias vs Plant Weathervane Damping**: Inspecting `train_conditioned_pinn.py` confirmed `sota_pinn_nndo_v2.onnx` was supervised against strictly diagonal `D_true` targets without the aft tail weathervane damping term (`D_M` PINN = `+0.45 Nm` vs Fossen plant = `-89.87 Nm`). Using raw un-calibrated PINN outputs directly as damping feedforward injected destabilizing pitch/yaw energy during forward transit.
2. **Low-Speed `1 / fin_k` Singularity**: At near-zero speed (`u ≈ 0`), lateral/rotational fin effectiveness dropped to `fin_k = 1.08 Nm/rad`. Any `0.3–1.0 Nm` ONNX/sensor noise residual divided by `1.08` saturated all 4 X-fins to `±25°` reversals every single step.
3. **Lack of Servo Rate Limit**: Unbounded step jumps permitted instantaneous `50°` reversals within `50 ms` (`1000°/s`).

---

## 3. V4.0 Engineering Repair & Post-Fix Results
- **Diagonal-Residual Isolation + Clipping + Low-Pass Filter**: Extract only bounded physical correction (`_pinn_res_filt`, `±15 N` / `±3 Nm`) rather than overriding weathervane restoring damping.
- **Flow-Blended Fin Authority**: Smooth ramp `fin_flow_authority = clip((v_rel_mag - 0.15) / 0.45, 0.0, 1.0)` prevents stationary thruster noise from actuating fins in dead water.
- **Physical Fin Servo Slew Limit**: Capped at `140 deg/s` (`7 deg/step`).
- **Measured Result (`reproduce_v40_baseline.py` & `benchmark_ml_v40.py`)**:
  - `9_PINN_HOVER_NOISY`: `49.69 deg/step` -> **`0.00 deg/step`**!
  - `8_WAYPOINT_SETTLING_PINN_NOISY`: `29.6°` max pitch -> **`1.4°`**!
  - Live Unity `CoastalShowcase` Play Mode (`v40_coastal_showcase.png`): **`PINN ONNX` at `0.98 ms` inference, `0.04 m` hover error, `FPS = 59`**.
