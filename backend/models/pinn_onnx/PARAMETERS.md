# PINN ONNX Model Parameters (`backend/models/pinn_onnx/PARAMETERS.md`)

All parameters match [train_conditioned_pinn.py](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/backend/models/pinn_onnx/training/train_conditioned_pinn.py), [train_pinn_nndo.py](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/backend/models/pinn_onnx/training/train_pinn_nndo.py), and [pinn_onnx_runtime.py](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/backend/decoy_backend/ml_inference/pinn_onnx_runtime.py).

## 1. Training Hyperparameters (`ConditionedFossenPINN` v2)
| Parameter | Meaning | Default Value | Range / Schedule | Source |
| :--- | :--- | :--- | :--- | :--- |
| `epochs` | Training epochs | `30` (local) / `60` (Kaggle) | `1..60` | `train_conditioned_pinn.py` |
| `batch_size` | Mini-batch size | `2048` | Fixed | `train_conditioned_pinn.py` |
| `lr` | MLP AdamW learning rate | `4e-3` | CosineAnnealing to 0 | `train_conditioned_pinn.py` |
| `L_base_lr` | Cholesky base `L_base` learning rate | `0.02` (`weight_decay=0.0`) | CosineAnnealing to 0 | `train_conditioned_pinn.py` |
| `weight_decay` | MLP AdamW weight decay | `1e-5` | Fixed | `train_conditioned_pinn.py` |
| `train_val_split` | Random permutation split (`seed=42`) | `85% / 15%` | Fixed | `train_conditioned_pinn.py` |
| `loss_weights` | `[M, C, D, phys_ODE, nndo]` | `[1.0, 1.0, 1.0, 0.35, 0.05]` | Fixed | `train_conditioned_pinn.py` |
| `augment` | Synthetic $T\in[0,35], S\in[28,42]$ RK4 aug | `True` (`min(40000, N//5)`) | Boolean | `augment_environmental_samples` |

## 2. Embedded Input Conditioning & Architectural Constants (v2)
| Name | Meaning | Units / Formula | Range / Clamp |
| :--- | :--- | :--- | :--- |
| `nu_scale` | Training velocity std (`clamp >= 0.25`) | m/s, rad/s | `nu_norm` clamped to `[-5, 5]` |
| `rho_feat` | Dimensionless density offset | `10.0 * (rho / 1025.0 - 1.0)` | `rho/1025` clamped to `[0.9, 1.1]` |
| `visc_feat` | Dimensionless viscosity ratio offset | `mu(T, S) / mu_ref - 1.0` | `T in [-2, 40]`, `S in [0, 45]` |
| `eye6` | Cholesky SPD jitter (`1e-3 * I_6`) | kg / kg·m² | Guarantees `M_dyn > 0` |
| `d_diag` | Strictly positive damping diagonal | `25.0 * softplus(raw) + 0.05` | `>= 0.05` |

## 3. Runtime Safety & Residual Blending Parameters
| Parameter | Meaning | Units | Default Value | Where Used |
| :--- | :--- | :--- | :--- | :--- |
| `trans_residual_clip` | Max translational PINN force residual | N | `[-15.0, +15.0]` | `pinn_onnx_runtime.py` |
| `rot_residual_clip` | Max rotational PINN torque residual | N·m | `[-3.0, +3.0]` | `pinn_onnx_runtime.py` |
| `ood_pitch_start_deg` | Pitch angle where rot residual begins fading | deg | `35.0` (zero by `55.0°`) | `pinn_onnx_runtime.py` |
| `res_ema_alpha` | Exponential smoothing factor on residual | dimensionless | `0.22` new / `0.78` prev | `pinn_onnx_runtime.py` |
