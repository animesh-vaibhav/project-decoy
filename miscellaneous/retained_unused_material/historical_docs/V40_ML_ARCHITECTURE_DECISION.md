# V4.0 Machine Learning Architecture Evaluation & Decision

**Benchmark Script**: `scratch/benchmark_ml_v40.py`  
**Hardware**: HP EliteBook 6 G1a (`AMD Ryzen AI 7 350`, `AMD Radeon 860M`, `32 GB RAM`)

---

## 1. Quantitative 3-Way Comparison (400 steps @ 20 Hz, `SENSOR_NOISE` enabled)

| Architecture | Scenario | Mean Pos Err (Last 3s) | `max \|RPY\|` | Fin Activity (`deg/step`) | Mean / p95 Step (`ms`) | ONNX Time (`ms`) |
| :--- | :--- | :---: | :---: | :---: | :---: | :---: |
| `1_Fossen_PD_NoNDO` | Transit `(14,-8,45)` + Curr | `4.43 m` | `112.5°` | `0.56` | `5.41 / 7.49` | `0.00` |
| **`2_Fossen_NDO_UKF_Default`** | Transit `(14,-8,45)` + Curr | **`0.19 m`** | **`0.1°`** | `0.45` | **`5.41 / 7.50`** | `0.00` |
| `3_Fossen_NDO_PINN_ONNX` | Transit `(14,-8,45)` + Curr | `0.20 m` | `0.1°` | `0.52` | `5.88 / 7.91` | `0.33` |
| `1_Fossen_PD_NoNDO_Storm` | Storm (`H=3.0m, 1.26 m/s`) | `1.35 m` | `28.5°` | `2.17` | `5.32 / 7.12` | `0.00` |
| **`2_Fossen_NDO_UKF_Storm`** | Storm (`H=3.0m, 1.26 m/s`) | **`0.16 m`** | `0.8°` | `0.22` | **`5.43 / 7.53`** | `0.00` |
| `3_Fossen_NDO_PINN_Storm` | Storm (`H=3.0m, 1.26 m/s`) | `0.16 m` | **`0.6°`** | **`0.19`** | `5.87 / 7.58` | `0.40` |

---

## 2. Engineering Decision: Do NOT Introduce a 3rd ML Model
- **Justification**:
  1. **NDO + UKF + Analytic Fossen (`Default`)** already achieves **`0.16–0.19 m`** steady accuracy and **`< 0.8°` attitude stability** even in severe storms, consuming only **`~10.8%` (`5.4 ms / 50 ms`)** of the 20 Hz CPU step budget.
  2. **Bounded PINN/ONNX (`sota_pinn_nndo_v2.onnx`)** matches deterministic tracking (`0.16–0.20 m`, `0.6°` storm roll/pitch) at just **`0.33–0.40 ms`** CPU inference per step.
  3. Adding a 3rd black-box ML controller (e.g., RL policy or end-to-end neural thruster allocator) would sacrifice analytical guarantee, introduce new out-of-distribution risks (as demonstrated earlier by un-calibrated PINN fin chatter), and bring zero measurable tracking benefit over `0.16 m` sensor-noise-limited accuracy.
- **Selected Architecture**: Retain **Fossen 6-DOF + NDO/UKF** as primary deterministic baseline and **Bounded Filtered PINN/ONNX** as selectable secondary neural dynamics mode.
