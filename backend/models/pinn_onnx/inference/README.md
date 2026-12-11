# PINN ONNX Runtime Inference Reference

The single active ONNX Runtime inference wrapper lives in:

- [pinn_onnx_runtime.py](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/backend/decoy_backend/ml_inference/pinn_onnx_runtime.py)

## Inference Pipeline

1. **Session Load:** `PinnOnnxRuntime.__init__` opens `sota_pinn_nndo_v2.onnx` (or falls back to `v1_baseline/sota_pinn_nndo.onnx`) with `CPUExecutionProvider`.
2. **Input Preparation:** Physical (unnormalized) `float32` tensors `state_x [1, 12]`, `env_params [1, 5]`, and `control_u [1, 6]` are passed directly because normalization is embedded in the ONNX graph.
3. **Matrix Validation:** Checks `np.isfinite` on `M_dyn`, `C_dyn`, `D_dyn` and verifies all eigenvalues of the symmetrized `M_dyn` are strictly positive.
4. **Residual Isolation & OOD Gate:** Computes `raw_res = (M_mat @ nu_dot_ref + C_mat @ nu + D_mat @ nu) - tau_diag_ref`, clips translational residuals to `[-15, 15] N` and rotational residuals to `[-3, 3] N*m`, attenuates rotational residuals smoothly above `35 deg` pitch (`0` in `vertical_sonar_mode`), applies a `0.22 / 0.78` EMA filter, and adds the result to `tau_fossen`.
