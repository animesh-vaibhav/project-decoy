# V3.6 Performance Report

## Measured Target Hardware
- **CPU**: `AMD Ryzen AI 7 350 w/ Radeon 860M` (`AMD64`, `16` logical CPUs)
- **GPU**: `AMD Radeon (TM) 860M Graphics` (`Driver 32.0.32029.2010`, `512 MB` dedicated carve-out + shared system memory)
- **RAM**: `31.28 GB` physical (`~7.08 GB` free during concurrent Editor/IDE/session activity)

## Measured Python Backend & ONNX Performance (`profile_backend_v36.py`, `200` steps @ `dt=0.05 s`)
- **Fossen 6-DOF DO-MPC + NDO + UKF**:
  - Step time (`50.0 ms` `20 Hz` budget): **`3.77 ms` mean**, **`5.57 ms` p95**, **`11.55 ms` max**
  - Working set RSS: **`148.2 MB`** (Peak `148.2 MB`)
- **Conditioned ONNX PINN (`sota_pinn_nndo_v2.onnx`, CPU)**:
  - Step time (`50.0 ms` `20 Hz` budget): **`4.12 ms` mean**, **`5.66 ms` p95**, **`12.43 ms` max**
  - ONNX inference latency: **`0.30 ms` mean**, **`0.51 ms` p95**
  - Working set RSS: **`150.9 MB`** (Peak `150.9 MB`)

## Unity Rendering & Shader Optimizations Implemented
- `LightweightOcean.shader` & `SandySeabedCaustics.shader`: Replaced `3×3` unrolled Voronoi (`18` cell evals/pixel) with `2×2` dual-octave Voronoi (`8` cell evals/pixel), targeting `#pragma target 3.5` for clean Radeon 860M iGPU throughput.
- `PC_RPAsset.asset`: `1024px` 2-cascade shadow maps, `45 m` shadow distance, `m_SoftShadowQuality: 2`, `m_GPUResidentDrawerMode: 0`.
- `AUVDashboardController.ApplyQualityTier()` defaults to **`LOW`** (`renderScale = 0.85f`, `shadowDistance = 30f`, `32×32` ocean grid, `bubbleIntensityScale = 0.65f`), with instant cycling to `MED` and `HIGH`.
- **Not Tested**: Live Unity Editor FPS, CPU/GPU frame time, and GPU VRAM telemetry require running Play Mode in Unity Editor outside the sandbox.
