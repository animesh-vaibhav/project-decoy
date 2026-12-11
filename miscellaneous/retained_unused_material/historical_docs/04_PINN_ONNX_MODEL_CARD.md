# 04 — PINN Model Card & ONNX Benchmarking

## Models
- **Immutable Baseline**: `models/baseline/sota_pinn_nndo.onnx` (and root `sota_pinn_nndo.onnx` + `.onnx.data`).
  - Trained by `train_pinn_nndo.py` (`CalibratedPINN_NNDO`), opset 14, static `[1, *]` I/O (`state_x`, `env_params`, `control_u` -> `M_dyn`, `C_dyn`, `D_dyn`, `tau_d_hat`).
  - Known flaw: ingests raw z-scored `env_params` where training `env_std[1] = 0.157 PSU`, causing large OOD extrapolation errors when salinity varies outside `[34.4, 35.4]` PSU, and unconstrained `C_dyn` violates `nu^T C nu == 0`.
- **Conditioned Candidate**: `sota_pinn_nndo_v2.onnx` (backed up in `models/candidate/`).
  - Trained by `train_conditioned_pinn.py` (`ConditionedFossenPINN`) with `T in [0, 35] C` and `S in [28, 42] PSU` synthetic RK4 augmentation.
  - Uses dimensionless `rho / 1025` and `mu(T,S) / mu_ref` features only; enforces `M_dyn = L L^T + eps I` (SPD), exact skew-symmetric momentum `C_dyn` (`nu^T C nu == 0`), and `softplus`-floored dissipative `D_dyn`.

## Validation Comparison (2,000-sample augmented val split)
| Metric | Baseline (`sota_pinn_nndo.onnx`) | Candidate (`sota_pinn_nndo_v2.onnx`) |
|---|---:|---:|
| MAE `M` | `2.6605` | `0.2029` |
| MAE `C*nu` | `4.2282` | `0.6198` |
| MAE `D*nu` | `3.5303` | `0.8393` |
| Max `|nu^T C nu|` (W) | `24.3835` | `0.00015` |
| OOD `|dM|` (`T:4->30C, S:30->40`) | `351.42` | `3.27` |
| OOD `|dD|` (`T:4->30C, S:30->40`) | `53.89` | `8.17` |

## Retraining on Kaggle GPU
Upload `sota_auv_dataset.h5`, `sota_auv_generator.py`, `train_pinn_nndo.py`, `train_conditioned_pinn.py`, and `train_pinn_kaggle.ipynb` to Kaggle, enable GPU, and run `train_pinn_kaggle.ipynb` (`epochs=60, max_samples=250000`) to produce an even tighter `sota_pinn_nndo_v2.onnx`.
