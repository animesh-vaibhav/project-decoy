# V3.5 Performance Report (Observed & Optimization Design)

## Target Hardware Envelope
- **Platform**: HP EliteBook 6 G1a (`32 GB` RAM, integrated AMD Radeon GPU)
- **Target**: `>= 30 FPS` @ `1280×720` Unity viewport, stable `20 Hz` Python Fossen/PINN UDP loop.

## URP & Shader Optimizations Implemented (`PC_RPAsset.asset`, `OceanWaveSurface.cs`, Shaders)
- `PC_RPAsset.asset`: Reduced `m_MainLightShadowmapResolution` (`2048 -> 1024`), `m_AdditionalLightsShadowmapResolution` (`2048 -> 1024`), `m_ShadowDistance` (`60 -> 45`), `m_ShadowCascadeCount` (`4 -> 2`), and disabled `m_GPUResidentDrawerMode` (`1 -> 0`) while keeping SRP Batcher enabled (`m_UseSRPBatcher: 1`).
- Procedural Ocean (`LightweightOcean.shader` + `OceanWaveSurface.cs`): Tiered vertex grid (`Low: 32×32`, `Med: 56×56`, `High: 76×76`) paired with analytical single-pass 2-octave Voronoi caustics and Fresnel horizon fade.
- Seabed Caustics (`SandySeabedCaustics.shader`): Driven via single global float `Shader.SetGlobalFloat("_SimTime", Time.time)` with exponential underwater depth attenuation.
- Trajectory & Wake: Zero runtime `Instantiate`/`Destroy` inside telemetry update (84-dot static pool, capped particle counts).

## Verified Python Suite Performance
- Command: `pytest tests/test_backend.py -v -k "not udp"` (after final Python edits).
- Result: **16 passed, 2 deselected** in **15.06 s** (covers `fossen` & `pinn` ONNX MPC, 12-DOF RK4, UKF, NDO, Airy waves, symmetric side-fan allocation, attitude RPY tracking, and 6-axis manual fly-by-wire SAS).
- *Live Unity Editor Profiler FPS across `SampleScene`, `CoastalShowcase`, `DeepUnderwater`, and `EngineeringInspection` remains unmeasured until Unity Editor runs outside the sandbox.*
