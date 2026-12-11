# Project Decoy V5.0 — Model Catalog (`docs/MODEL_CATALOG.md`)

| Model | Location | Version / Type | Verified Key Metrics |
| :--- | :--- | :--- | :--- |
| **Fossen 6-DOF Analytical Dynamics** | [backend/models/fossen/](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/backend/models/fossen/ABOUT.md) | Analytical Physics (`M_RB + M_A`, Skew `C`, Env-scaled `D`, `g(eta)`, RK4) | Coriolis work $\le 9.24\times 10^{-13}\text{ W}$; RK4 `0.05s` pos MAE `1.05e-7 m`; `5x5` shallow storm mean err `0.2566 m`; min seabed clearance `1.2365 m` (`Classification P/R/F1: N/A`) |
| **Conditioned PINN ONNX (Active)** | [backend/models/pinn_onnx/](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/backend/models/pinn_onnx/ABOUT.md) | `ConditionedFossenPINN` v2 (`30,170` params, ONNX opset `18`) | Held-out `N=5,000`: Surge $R^2=0.99987$ (`RMSE=2.86 N`), Sway $R^2=0.99362$ (`RMSE=3.62 N`), Heave $R^2=0.99979$ (`RMSE=1.64 N`), Roll $R^2=0.58065$ (`RMSE=2.24 N·m`); Skew work `7.36e-15 W`; `0.171 ms` CPU latency |
| **Calibrated PINN ONNX (Baseline)** | [backend/models/pinn_onnx/v1_baseline/](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/backend/models/pinn_onnx/manifest.json) | `CalibratedPINN_NNDO` v1 (`33,622` params, ONNX opset `14`) | Held-out `N=5,000`: Surge $R^2=0.99985$ (`RMSE=3.04 N`), Sway `RMSE=4.66 N`, Heave `RMSE=2.96 N`, Roll `RMSE=3.45 N·m`; Skew work `0.240 W`; `0.102 ms` CPU latency |

See each model's `ABOUT.md`, `PARAMETERS.md`, and `validation/results/*.json` for complete per-axis MAE, RMSE, $R^2$, tolerance accuracy, OOD sweeps, and reproducible plotting scripts.
