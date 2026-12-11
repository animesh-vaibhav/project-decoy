# Conditioned PINN ONNX Model (`backend/models/pinn_onnx/`)

## 1. Purpose
The Physics-Informed Neural Network + Neural Nonlinear Disturbance Observer (`ConditionedFossenPINN`, v2) provides a fast ($< 0.2\text{ ms}$) learned surrogate for the vehicle's 6-DOF mass matrix $\mathbf{M}_{\text{dyn}}$, Coriolis matrix $\mathbf{C}_{\text{dyn}}$, hydrodynamic damping matrix $\mathbf{D}_{\text{dyn}}$, and disturbance estimate $\hat{\boldsymbol{\tau}}_d$, while preserving analytical Fossen physical invariants by architectural construction.

## 2. Architecture
- **Active Model (`v2`):** `ConditionedFossenPINN` ([train_conditioned_pinn.py](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/backend/models/pinn_onnx/training/train_conditioned_pinn.py))
  - **`hydro_net`:** MLP `14 -> 128 (SiLU) -> 128 (SiLU) -> 48`
    - Outputs `L_res` (36) -> $\mathbf{M}_{\text{dyn}} = \mathbf{L}\mathbf{L}^\top + 10^{-3}\mathbf{I}_6$ (strictly SPD via Cholesky)
    - Outputs generalized momentum `p_lin` (3), `pi_ang` (3) -> block skew-symmetric $\mathbf{C}_{\text{dyn}}$ ($\boldsymbol{\nu}^\top \mathbf{C}_{\text{dyn}}\boldsymbol{\nu} \equiv 0$)
    - Outputs `d_raw` (6) -> strictly positive diagonal $\mathbf{D}_{\text{dyn}} = \text{diag}(25\,\text{softplus}(d_{\text{raw}}) + 0.05)$
  - **`nndo_net`:** MLP `14 -> 64 (SiLU) -> 64 (SiLU) -> 6` predicting $\hat{\boldsymbol{\tau}}_d$.
- **Preserved Baseline (`v1`):** `CalibratedPINN_NNDO` in `v1_baseline/` (`11 -> 128 (GELU) -> 128 (GELU) -> 108` + `18 -> 64 (GELU) -> 6`).

## 3. Training Methodology
- Trained with PyTorch `AdamW` + `CosineAnnealingLR` using composite physics-informed loss:
  $$\mathcal{L} = \mathcal{L}_{\mathbf{M}} + \mathcal{L}_{\mathbf{C}} + \mathcal{L}_{\mathbf{D}} + 0.35\,\mathcal{L}_{\text{Fossen-ODE}} + 0.05\,\mathcal{L}_{\text{NNDO}}$$
- Includes synthetic environmental augmentation broadening $T \in [0, 35]^\circ\text{C}$ and $S \in [28, 42]\text{ PSU}$ with exact RK4 next-state targets.

## 4–11. Inputs, Normalization, Outputs & Denormalization
Verified directly from the ONNX graph (`manifest.json`):
- **Inputs (unnormalized physical `float32` tensors):**
  1. `state_x` `[1, 12]`: `[x, y, z, phi, theta, psi, u, v, w, p, q, r]` (`m, rad, m/s, rad/s`). Only body velocities `nu = state_x[:, 6:12]` enter `hydro_net` in v2, preserving SE(3) pose invariance.
  2. `env_params` `[1, 5]`: `[T (°C), S (PSU), rho (kg/m³), sound_c (m/s), vbs_vol (m³)]`.
  3. `control_u` `[1, 6]`: `[aft_rpm, lat_thrust_N, fin1..4 (rad)]`.
- **Input Normalization (embedded inside ONNX graph):**
  - `nu_norm = clamp(nu / nu_scale, -5, 5)`
  - `rho_feat = (clamp(rho / 1025.0, 0.9, 1.1) - 1.0) * 10.0`
  - `visc_feat = (mu(T, S) / mu_ref) - 1.0`
  - `u_norm = clamp((control_u - u_mean) / u_std, -5, 5)`
- **Outputs (physical SI units, `float32`, no external denormalization required):**
  1. `M_dyn` `[1, 6, 6]` (`kg`, `kg·m`, `kg·m²`)
  2. `C_dyn` `[1, 6, 6]` (`kg/s`, `kg·m/s`, `kg·m²/s`)
  3. `D_dyn` `[1, 6, 6]` (`N/(m/s)`, `N·m/(rad/s)`)
  4. `tau_d_hat` `[1, 6]` (`N`, `N·m`)

## 12–14. Parameter Counts & ONNX Export Details
- **Active v2 (`sota_pinn_nndo_v2.onnx`):** `30,170` trainable PyTorch parameters, `99` registered buffer elements, `30,307` ONNX initializer elements, `106` graph nodes, `55` initializers, ONNX **opset 18**, IR version **10**, external weights stored in `sota_pinn_nndo_v2.onnx.data`.
- **Baseline v1 (`v1_baseline/sota_pinn_nndo.onnx`):** `33,622` trainable PyTorch parameters, `82` buffer elements, `33,718` ONNX initializer elements, `40` graph nodes, `30` initializers, ONNX **opset 14**, IR version **10**, external weights in `sota_pinn_nndo.onnx.data`.

## 15–17. Datasets, Validation & Inference Pipeline
- **Training Dataset:** [sota_auv_dataset.h5](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/datasets/raw/sota_auv_dataset.h5) (`250,000 × 56` float32), 85/15 train/validation split (`seed=42`) after filtering boundary-reset rows ($|\Delta z| < 5.0\text{ m}$).
- **Held-Out Evaluation (`2026-12-11`, `N = 5,000` strided from `37,500`-row 15% held-out validation split, [pinn_validation_results.json](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/backend/models/pinn_onnx/validation/results/pinn_validation_results.json)):**
  - **Surge X:** MAE `1.4911 N`, RMSE `2.8634 N`, $R^2 = 0.99987$, `within_10N_acc = 98.30%`
  - **Sway Y:** MAE `2.2953 N`, RMSE `3.6191 N`, $R^2 = 0.99362$, `within_10N_acc = 97.32%`
  - **Heave Z:** MAE `0.7679 N`, RMSE `1.6382 N`, $R^2 = 0.99979$, `within_10N_acc = 99.54%`
  - **Roll K:** MAE `1.1718 N·m`, RMSE `2.2388 N·m`, $R^2 = 0.58065$, `within_10Nm_acc = 99.16%`
  - **Pitch M / Yaw N:** RMSE `35.4454` / `107.7714 N·m` ($R^2 = 0.01215 / -0.01391$; reflects dataset omission of aft-fin cross-coupling compensated at runtime via `tau_diag_ref`)
  - **Physical Invariants & Latency (v2):** Coriolis skew error `7.355e-15 W`, `0` dissipation violations, mean CPU inference `0.171 ms` (`p95 = 0.250 ms`).
  - **Precision / Recall / F1:** `N/A` for continuous hydrodynamic matrix regression. Evaluated separately on NNDO binary high-disturbance detection ($|\tau_{dX}| > 15\text{ N}$): `accuracy = 0.6732`, `precision = 0.4461`, `recall = 0.0748`, `f1 = 0.1281` (confirming why closed-loop control uses the analytical momentum-based NDO rather than open-loop `tau_d_hat`).
  - **Epoch Training/Validation Loss Curves:** `N/A` (historical epoch loss logs were not saved on disk alongside `train_pinn_kaggle.ipynb`; all other visualizations in `validation/figures/fig01..fig08_*.png` are generated directly from `sota_auv_dataset.h5` and live ONNX evaluations).
- **Inference Pipeline:** [pinn_onnx_runtime.py](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/backend/decoy_backend/ml_inference/pinn_onnx_runtime.py).

Reproducible figures (`fig01..fig08`) are stored in `validation/figures/`:
- `fig01_pinn_dataset_and_correlations.png` — Held-out velocity/density/force distributions and 12-feature correlation matrix
- `fig02_pinn_v1_v2_parity_6dof.png` — 6-DOF predicted vs Fossen analytical scatter parity (`v1` vs `v2`)
- `fig03_pinn_residuals_and_distributions.png` — Residual histograms, box plots, error vs speed `|u|`, Coriolis skew conservation
- `fig04_pinn_ood_and_generalization.png` — 4-DOF RMSE ablation, T/S OOD generalization, pitch OOD gate curve
- `fig05_pinn_latency_and_nndo_diagnostics.png` — Single-step CPU latency boxplot and NNDO high-disturbance confusion matrix
- `fig06_pinn_all_axes_metrics_and_correlations.png` — Full 6-DOF MAE, $R^2$, within-10-unit tolerance accuracy & `6x6` prediction correlation matrix
- `fig07_pinn_normalization_and_error_sensitivity.png` — Normalized feature distributions, error vs temperature, in-dist vs fringe box plots, and RAM footprint
- `fig08_pinn_roc_pr_and_ablation.png` — NNDO high-disturbance ROC curve (`AUROC=0.565`), Precision-Recall curve (`AP=0.384`), and v1/v2 scorecard

## 18. Interaction with Fossen & the Backend
At runtime (`--controller pinn`), `PinnOnnxRuntime` computes `raw_res = (M_dyn @ nu_dot_ref + C_dyn @ nu + D_dyn @ nu) - tau_diag_ref`, clips translational residuals to `±15 N` and rotational residuals to `±3 N·m`, smoothly zeroes rotational residuals above `35°` pitch (and in `vertical_sonar_mode`), applies a `0.22 / 0.78` EMA filter, and adds the result to `tau_fossen`. Subtracting `tau_diag_ref` prevents double-counting diagonal terms while preserving the analytical aft-fin Munk weathervaning term (`95 * u_fwd * v`).

## 19. Runtime Dependencies
`onnxruntime>=1.19` (`CPUExecutionProvider`), `numpy>=2.0` (inference); `torch>=2.5`, `onnx>=1.16`, `h5py>=3.11` (training/export).

## 20. Limitations
- Raw dataset targets omit the updated aft-fin off-diagonal coupling (`95 * u_fwd * v`), causing raw open-loop yaw moment $R^2 \approx -0.203$ against the full Fossen plant; residual isolation (`tau_diag_ref`) resolves this in closed-loop control.
- Trained primarily on normal-pitch trajectories ($|\theta| < 55^\circ$); high-pitch vertical sonar-up (`+90°`) relies on the $\pm 35^\circ$ OOD gate to hand full rotational authority to the quaternion Fossen controller.

## 21. Model Checksums & Versions
See [manifest.json](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/backend/models/pinn_onnx/manifest.json) for exact SHA-256 checksums (`v2`: `670355DB5C556696...`, `v1`: `A8F2D3F6BF191A55...`).
