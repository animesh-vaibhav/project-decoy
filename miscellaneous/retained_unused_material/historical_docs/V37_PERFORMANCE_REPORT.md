# V3.7 Backend & Rendering Performance Report

## Python Backend 20 Hz Profile (`profile_backend_v36.py`, Sequential Run)

Target simulation budget at `20 Hz`: `50.0 ms/step`.

| Mode | Steps | Mean Step Time | p95 Step Time | Max Step Time | ONNX Inference | Resident Memory (RSS) |
|---|---:|---:|---:|---:|---:|---:|
| `fossen` (6-DOF RK4 + UKF + NDO) | 200 | `3.60 ms` | `5.64 ms` | `10.94 ms` | `0.00 ms` | `148.4 MB` |
| `pinn` (Fossen + `sota_pinn_nndo.onnx`) | 200 | `4.18 ms` | `5.89 ms` | `13.04 ms` | `0.29 ms` (p95 `0.43 ms`) | `150.9 MB` |

Both modes maintain >88% headroom within the `50.0 ms` loop budget. *(Note: an earlier parallel run encountered an OpenBLAS allocation error under simultaneous pytest + asset audit load; sequential verification succeeded cleanly with exit code 0.)*

## Unity Render & Compute Budget Choices

- **Ocean Mesh Density:** Default `32×32` grid (`1,089` vertices / `2,048` triangles), expandable to `56×56` (`MED`) or `76×76` (`HIGH`).
- **Shader Complexity Reduction:** Replaced nested Voronoi `[unroll]` iterations in `LightweightOcean.shader` and `SandySeabedCaustics.shader` with loop-free trigonometric caustic networks at `#pragma target 2.0`.
- **GC & Material Churn Prevention:** Replaced per-frame shared-material mutations in `AUVVisualRig.cs` with a cached `MaterialPropertyBlock`, and cleaned up owned `OceanWaveSurface` meshes/materials in `OnDestroy()`.

> **Not Measured:** Live Unity `FrameTiming` / GPU frame time (`FPS` at `1280×720`) was not measured because `unity.exe` execution is blocked inside this sandbox (`Access is denied`).
