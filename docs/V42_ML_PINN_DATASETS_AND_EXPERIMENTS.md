# Marine Digital Twin V4.2 — Machine Learning, PINN, Datasets & Experimental Results

---

## 1. Training Dataset (`sota_auv_dataset.h5` & `sota_auv_dataset.csv`)

Generated via `sota_auv_generator.py` from full-excitation 6-DOF RK4 closed/open-loop trajectories:

- **Dimensions:** `250,000` samples × `56` features (`hdf5` + human-readable `csv` mirror).
- **Input Feature Vector (`25` features evaluated by both ONNX models):**
  - `x_0..x_11`: 12-DOF state `[N, E, D, phi, theta, psi, u, v, w, p, q, r]` (m, rad, m/s, rad/s)
  - `u_0..u_5`: 6-channel actuator proxy `[aft_rpm, lat_thrust, fin0, fin1, fin2, fin3]`
  - `env_0..env_6`: Ocean column & disturbance `[temp_c, salinity_psu, rho, sound_speed, vbs_vol, dist_x, dist_y]`
- **Regressed Hydrodynamic & Inertial Physics Targets (`6` DOF + structured matrices):**
  - Model predicts dynamic residual accelerations / forces (`nu_dot_res` / `[FX, FY, FZ, TX, TY, TZ]`) combined with physical priors at runtime.

---

## 2. Model Evolution: `sota_pinn_nndo.onnx` (v1) vs. `sota_pinn_nndo_v2.onnx` (v2)

| Property | Baseline (`sota_pinn_nndo.onnx`, v1) | Conditioned (`sota_pinn_nndo_v2.onnx`, v2) |
| :--- | :--- | :--- |
| **Trainer Script** | `train_pinn_nndo.py` | `train_conditioned_pinn.py` / `train_pinn_kaggle.ipynb` |
| **Environmental Input Conditioning** | Raw narrow-variance z-scores (`T, S, rho, c`) | Dimensionless physical ratios `rho / 1025.0`, `mu(T, S) / mu_ref` |
| **Mass Matrix `M_dyn` Structure** | Unconstrained MLP output | Strictly **SPD** via Cholesky parameterization $L L^\top + \epsilon I$ |
| **Coriolis Matrix `C_dyn` Structure** | Unconstrained | Skew-symmetric generalized momentum form ($\boldsymbol{\nu}^\top \mathbf{C}\boldsymbol{\nu} \equiv 0$) |
| **Damping Matrix `D_dyn` Structure** | Unconstrained | Strictly dissipative positive-diagonal damping ($\boldsymbol{\nu}^\top \mathbf{D}\boldsymbol{\nu} \ge 0$) |
| **Scalers** | Embedded / `pinn_scalers.pt` | Embedded inside ONNX computational graph |

---

## 3. Verified Experimental Metrics (`tools/validate_v42_pinn_physics.py`)

Measured on `2,000` held-out samples from `sota_auv_dataset.h5` and full closed-loop parameter sweeps on local CPU (`HP EliteBook 6 G1a` target):

### A. Offline Held-Out Accuracy & Physics Law Compliance (`validation_metrics.json`)

| Metric | `v1` (`sota_pinn_nndo.onnx`) | `v2` (`sota_pinn_nndo_v2.onnx`) | Outcome |
| :--- | :--- | :--- | :--- |
| **Surge RMSE** | `2.9552 N` (`R^2 = 0.99984`) | `3.1641 N` (`R^2 = 0.99982`) | Parity on primary axis |
| **Sway RMSE** | `4.9728 N` | `3.4942 N` (**-29.7%**) | `v2` markedly better |
| **Heave RMSE** | `2.5902 N` | `1.5107 N` (**-41.7%**) | `v2` markedly better |
| **Roll Torque RMSE** | `3.2124 N*m` | `2.0608 N*m` (**-35.8%**) | `v2` markedly better |
| **Pitch / Yaw RMSE** | `31.18 / 104.26 N*m` (`Yaw R^2 = -0.2035`) | `31.40 / 104.25 N*m` (`Yaw R^2 = -0.2033`) | Explained gap (see Note below) |
| **Coriolis Skew Error (`nu^T C nu`)** | `0.2512 W` | **`7.32e-15 W`** | Exact machine-precision skew symmetry in `v2` |
| **Dissipation Violations** | `0` | `0` | Physically dissipative |
| **Single ONNX Inference Time** | `0.1029 ms` | `0.1545 ms` | Real-time safe (`< 0.2 ms`) |

> **Important Technical Finding (Yaw Munk/Fin Moment):** Both `v1` and `v2` exhibit `Yaw R^2 ~ -0.203` against raw `sota_auv_dataset.h5` because the dataset generator uses an uncoupled yaw fin surrogate omitting the quadratic body-fin Munk weathervaning term (`95 * u * v`) present in `sota_auv_generator.py`'s updated closed-loop plant. At runtime (`sota_interactive_backend.py`), `pinn` mode cleanly wraps **residual acceleration blending** (`tau_diag_ref`) plus a `±35°` rotational OOD guard, keeping yaw stability intact rather than feeding unconditioned yaw torque directly open-loop.

### B. Multi-Parameter Interaction Sweeps (`validation_metrics.json`)

- **Shallow-Water Storm `5 x 5` Grid (`current_vel` × `wave_height`):** Mean terminal error `0.2667 m`, max error `1.3691 m`, max roll `22.26°` (stable recovery across all `25` extreme cells).
- **Depth × Seabed `4 x 5` Clearance Grid:** Minimum seabed clearance maintained across all `20` cells = **`1.2399 m`** (zero grounding/collision).
- **Latin Hypercube Sample (`N = 20` high-dimensional combined extremes):** Mean tracking error `0.1846 m`, max error **`0.2053 m`**.
- **Full `20 Hz` Backend Step Budget (Python + UKF + NDO + RK4):** Mean `4.172 ms` (`p95 = 5.888 ms`) in `fossen` mode; **`4.608 ms`** (`p95 = 6.408 ms`) in `pinn` mode — using `< 13%` of the `50 ms` frame budget.

---

## 4. Analytical Visualizations (`docs/visualizations/v42/`)

All figures below were generated directly by `tools/validate_v42_pinn_physics.py`:

| Figure | Path | What It Demonstrates |
| :--- | :--- | :--- |
| **Fig 01** | [fig01_dataset_and_correlations.png](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/docs/visualizations/v42/fig01_dataset_and_correlations.png) | State/environment coverage distributions and feature correlation matrix across `sota_auv_dataset.h5`. |
| **Fig 02** | [fig02_pinn_v1_v2_parity_and_residuals.png](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/docs/visualizations/v42/fig02_pinn_v1_v2_parity_and_residuals.png) | 6-DOF predicted vs. ground-truth parity plots, residual distributions, and skew-symmetry energy error (`v1` vs `v2`). |
| **Fig 03** | [fig03_parameter_interaction_heatmaps.png](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/docs/visualizations/v42/fig03_parameter_interaction_heatmaps.png) | 2D `current x wave` storm error heatmap, `depth x seabed` clearance matrix, and LHS multi-axis sensitivity. |
| **Fig 04** | [fig04_step_responses_and_ablations.png](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/docs/visualizations/v42/fig04_step_responses_and_ablations.png) | Vertical target capture (`C^infinity` smooth ramp vs legacy jump), `+90°` vertical sonar transition, and `4fan` vs `8fan` storm recovery. |
| **Fig 05** | [fig05_ood_and_cpu_performance.png](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/docs/visualizations/v42/fig05_ood_and_cpu_performance.png) | Extreme temperature/salinity OOD generalization and CPU step latency histograms (`fossen` vs `pinn`). |
