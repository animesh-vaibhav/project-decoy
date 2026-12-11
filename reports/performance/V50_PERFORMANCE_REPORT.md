# Project Decoy V5.0 — Performance Verification Report

Measured after completing the V5.0 modular reconstruction and Unity frontend migration on local Windows hardware (CPU execution for Python backend and ONNX Runtime, Unity `6000.6.3f1` URP `17.6.0` Editor Play Mode).

---

## 1. Python Backend Step Budget & ONNX Inference Latency

Measured directly against `AUVSimulationBackend` (`dt = 0.05 s`, 20 Hz real-time target budget = `50.0 ms/step`) without `tracemalloc` instrumentation overhead during timing (`N = 300` closed-loop control steps per mode, followed by `N = 500` steps under `tracemalloc`):

| Metric | Measured Value | Real-Time Target / Budget | Status |
| :--- | :--- | :--- | :--- |
| Backend Initialization (`AUVSimulationBackend`) | `0.070 s` | `< 2.0 s` | PASS |
| Fossen Mode Step Time (`N = 300`) | Mean `4.032 ms` / P95 `5.520 ms` / Max `11.055 ms` | `< 50.0 ms` (20 Hz) | PASS |
| PINN Mode Step Time (`N = 300`) | Mean `4.707 ms` / P95 `7.116 ms` / Max `24.750 ms` | `< 50.0 ms` (20 Hz) | PASS |
| ONNX Runtime Inference inside Control Step (`N = 300`) | Mean `0.286 ms` / P95 `0.519 ms` / Max `1.275 ms` | `< 5.0 ms` | PASS |
| Standalone Held-Out ONNX Batch/Sample Inference (`v2`, `N = 5,000` validation) | Mean `0.171 ms` / P95 `0.2497 ms` | `< 2.0 ms` | PASS |
| Heap Growth over `500` Steps (`tracemalloc`) | `+24.78 kB` (`~0.05 kB/step`), Peak `153.81 kB` | Bounded / no leak | PASS |

Note: Earlier validation checks confirmed that active `tracemalloc.start()` profiling adds ~6x Python allocator overhead (~`26 ms/step` with tracing enabled vs `4.707 ms/step` normal execution), so timing and allocation measurements are separated.

---

## 2. Unity Frontend & Live UDP Bridge Performance

Measured in live Unity `6000.6.3f1` Play Mode connected to `scripts/run_backend.bat pinn` (`task-499`, `task-432`) via UDP ports `5005/5006/5007`:

| Scene | Frame Rate (Editor Game View) | UDP Receive Rate | Backend Step / ONNX (Telemetry) | Active Path / State Verified |
| :--- | :--- | :--- | :--- | :--- |
| `SampleScene` | `79 FPS` | `20.0 Hz` | `7.90 ms` step / `0.72 ms` ONNX | `mode=pinn`, `path=patrol`, `wp=7/8`, `pos=(-3.82, -6.33, 63.72)` |
| `CoastalShowcase` | `87 FPS` | `20.4 Hz` | `7.78 ms` step / `0.69 ms` ONNX | `mode=pinn`, `path=patrol`, `wp=2/8`, `pos=(10.72, -8.35, 63.61)` |
| `DeepUnderwater` | `88 FPS` | `20.6 Hz` | `5.43 ms` step / `0.62 ms` ONNX | `mode=pinn`, `wp=4/8`, `pos=(11.99, 6.50, 63.68)` |
| `EngineeringInspection` | `111 FPS` | `20.0 Hz` | N/A (rig mode) | `insp=True`, `flags=449`, `pos=(6.54, 8.59, 63.52)` |

Pre-V5 V4.4 baseline Unity frame rates were `55 FPS` (`SampleScene`), `58 FPS` (`CoastalShowcase`), `33 FPS` (`DeepUnderwater`), and `63 FPS` (`EngineeringInspection`) during automated screenshot capture runs (`task-121`), with `0.64 - 0.84 ms` reported ONNX telemetry. V5.0 post-restructuring runs meet or exceed all baseline throughput numbers with `consoleErrors = 0` and `consoleWarnings = 0`.
