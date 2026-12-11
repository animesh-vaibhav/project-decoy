# V3.9 Performance & Hardware Verification

**Target Hardware**: HP EliteBook 6 G1a (`AMD Ryzen AI 7 350`, `AMD Radeon 860M` iGPU, `32 GB RAM`, Windows)  
**Resolution & Frame Target**: `1280 x 720`, ~30 FPS rendered / 20 Hz backend (`50.0 ms` cycle budget)

## 1. Python Backend Timing (`benchmark_pinn_v39.py`)
- **Fossen Mode (`CPU`)**: Mean step `3.786 ms` (`p95 = 5.270 ms`), **`263.1 Hz` max throughput** (`7.6%` of `50 ms` 20 Hz real-time budget).
- **PINN ONNX Mode (`CPUExecutionProvider`, `sota_pinn_nndo_v2.onnx`)**: Mean step `4.178 ms` (`p95 = 5.619 ms`), ONNX inference mean **`0.287 ms`**, **`238.5 Hz` throughput**.

## 2. Live Unity URP Runtime Frame Rate (`1280 x 720`, Play Mode Game View)
- **`SampleScene` (Ocean + Shadows + DVL + Ghost Overlay)**: `57 - 60.2 FPS` (`~16.6 ms` frame time).
- **`CoastalShowcase` (Shallow Seabed + Caustics + Sunlit Waves)**: `68 FPS`.
- **`EngineeringInspection` (Cutaway Dry-Dock)**: `60 FPS` (`0.04 ms` backend idle isolation).
- **Pipeline Tier (`QUAL: LOW` Default)**: `PC_RPAsset` (`Forward` renderer, `MSAx1`, clean lightweight un-smoothed pose streaming).
