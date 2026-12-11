# V4.1 PINN / ONNX Audit & Comparison

**Files**: [sota_interactive_backend.py](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/sota_interactive_backend.py), [sota_pinn_nndo_v2.onnx](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/sota_pinn_nndo_v2.onnx)

---

## Verification Scope (`Mode A: Fossen` vs `Mode B: PINN/ONNX`)
- **Normalization & Parity**: Queries unnormalized `state_x (1x12)`, `env_params (1x5)`, and calibrated `control_u (1x6)` with `sota_pinn_nndo_v2.onnx` internal scalers (`test_onnx_calibrated_outputs`, `test_conditioned_pinn_coriolis_and_ood_stability`).
- **Residual Safety & Fallback**: Validates positive-definiteness of `0.5*(M + M^T)` and finiteness across all matrices, extracts filtered diagonal-residual (`_pinn_res_filt` clipped `[±15 N, ±3 Nm]`), and falls back transparently to exact analytic Fossen dynamics if `ort_session` is unavailable (`test_v41_onnx_latency_and_fallback_resilience`).
- **Head-to-Head Results**:
  - **Shallow Storm (`11 m` bay)**: Fossen `err = 1.66 m`, PINN `err = 1.70 m` (both `CAPTURE`, zero seabed hits).
  - **Live Unity `CoastalShowcase` Play Mode (`v41_coastal_searchlight_clean.png`)**: `PINN ONNX` running at **`0.55 ms`** CPU inference (`residual = 0.072`), **`0.07 m` steady hover error**, **`FPS = 63`**.
  - **Architecture Decision**: Preserved deterministic Fossen + NDO/UKF + Bounded PINN/ONNX; no 3rd ML model introduced.
