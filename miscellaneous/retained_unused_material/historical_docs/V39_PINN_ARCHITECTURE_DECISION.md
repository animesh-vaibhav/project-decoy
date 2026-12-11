# V3.9 PINN vs Third-Model Architecture Decision

**Benchmark Script**: `benchmark_pinn_v39.py` (CPU ONNX Runtime `CPUExecutionProvider`)  
**Existing Model**: `sota_pinn_nndo_v2.onnx` (and fallback `sota_pinn_nndo.onnx`)

## 1. Quantitative 300-Step (`15 s`) Closed-Loop Benchmark (`Target: [14, -8, 42]`, `Current: [0.4, -0.25] m/s`)

| Controller Mode | Wall Time (`300 steps`) | Throughput | Mean Step (`ms`) | `p95` Step (`ms`) | ONNX Inference (`ms`) | Mean Residual | Final 3D Error (`m`) |
| :--- | :--- | :--- | :--- | :--- | :--- | :--- | :--- |
| **Fossen DO-MPC (`fossen`)** | `1.140 s` | **`263.1 Hz`** | `3.786 ms` | `5.270 ms` | `0.000 ms` | `0.000` | `0.572 m` |
| **PINN ONNX (`pinn`)** | `1.258 s` | **`238.5 Hz`** | `4.178 ms` | `5.619 ms` | **`0.287 ms`** | `2.621` | `0.662 m` |

## 2. Engineering Decision
- **Decision**: Retain deterministic **Fossen 6-DOF DO-MPC + NDO + UKF + Adaptive ILOS** as primary control and **preserve the existing calibrated `sota_pinn_nndo_v2.onnx` / `sota_pinn_nndo.onnx`** without retraining or introducing a third neural network.
- **Justification**:
  1. Control instabilities traced to rigid-body CG coupling, missing aft tail weathervane damping, Earth-frame `z_dot` trim omissions, and un-ramped manual steps — not neural-network approximation error.
  2. Existing `sota_pinn_nndo_v2.onnx` already executes in `0.287 ms` on CPU (`238.5 Hz` full-loop simulation — `11.9x` faster than the `20 Hz` target budget) while preserving `nu^T C(nu) nu == 0` skew-symmetry and converging within `0.662 m`.
  3. Adding a third network or retraining would increase model complexity without resolving any physical or control root cause.
