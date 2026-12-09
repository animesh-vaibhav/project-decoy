# V4.1 Performance & Hardware Benchmark Report

**Target Hardware**: HP EliteBook 6 G1a (AMD Ryzen AI 7 350, AMD Radeon 860M iGPU, 32 GB RAM, Windows)  
**Render Target**: `1280x720` ~`30 FPS`, `20 Hz` (`dt = 0.05 s`, `50.0 ms` budget per step)

## 1. Backend Physics, Guidance & ONNX CPU Benchmarks

Measured post-final-edit via `benchmark_ml_v40.py` and V4.1 timing harness (`CPU` `onnxruntime` inference):

| Scenario / Controller | Mean Step (ms) | P95 Step (ms) | Mean ONNX (ms) | CPU Budget Used (`50 ms` @ 20 Hz) | End Position Error / State |
|---|---:|---:|---:|---:|---|
| Transit + Current Hover — `Fossen_PD_NoNDO` | `5.51` | `8.53` | `0.00` | `11.0%` | `3.17 m` (no disturbance obs.) |
| Transit + Current Hover — `Fossen_NDO_UKF` | `4.42` | `6.41` | `0.00` | `8.8%` | `0.09 m` (`0.1°` max rpy) |
| Transit + Current Hover — `Fossen_NDO_PINN_ONNX` | `4.78` | `6.63` | `0.36` | `9.6%` | `0.11 m` (`0.1°` max rpy) |
| Severe Storm (`3.0m`) — `Fossen_NDO_UKF` | `4.78` | `6.18` | `0.00` | `9.6%` | `0.16 m` (`0.7°` max rpy) |
| Severe Storm (`3.0m`) — `Fossen_NDO_PINN_ONNX` | `5.19` | `7.08` | `0.28` | `10.4%` | `0.14 m` (`0.5°` max rpy) |
| V4.1 Shallow Storm (`11m`) — `Fossen` | `5.914` | — | `0.000` | `11.8%` | `1.132 m` (`CAPTURE` at 15 s) |
| V4.1 Shallow Storm (`11m`) — `PINN_ONNX` | `4.326` | — | `0.191` | `8.7%` | `1.257 m` (`CAPTURE` at 15 s) |
| V4.1 Vertical Sonar-Up (`+90°`) — `Fossen` | `4.246` | — | `0.000` | `8.5%` | `0.304 m` (`HOLD` at 15 s) |
| V4.1 Vertical Sonar-Up (`+90°`) — `PINN_ONNX` | `4.351` | — | `0.231` | `8.7%` | `0.142 m` (`HOLD` at 15 s) |

**Result**: Full 6-DOF RK4 + UKF + NDO + 9-thruster allocator + ONNX neural residual takes `< 6.0 ms` average (`< 12%` of the `50 ms` 20 Hz step window) on laptop CPU alone.

## 2. Live Unity 6000.6.3f1 / URP 17.6.0 Frame Rate (Play Mode Captures)

Captured across live Unity Play Mode verification shots (`81ae658`, `1280x720` / `LOW` URP profile with additional-light ocean + seabed shaders, instanced coastal/deep details, diffused internal LEDs, downward searchlight, solid Original + Ghost operational overlay):

| Scene / Configuration | Measured FPS | Notes |
|---|---:|---|
| `CoastalShowcase` (Original Solid + Operational Ghost + DVL + Reef Life) | `70 FPS` | `2.3x` above 30 FPS target |
| `CoastalShowcase` (PINN ONNX `0.55 ms`, active Spot Searchlight) | `63 FPS` | Clean caustic sand illumination + `0.07 m` tracking error |
| `EngineeringInspection` (Daytime Coastal Backdrop + 8-Bay LEDs + `Aft=0 RPM`) | `64 FPS` | Crisp cutaway bay visibility, zero seabed/bubble clutter |
| `SampleScene` (`DeepUnderwater` / Abyssal Fog + Hydrothermal Vents) | `57 FPS` | `1.9x` above 30 FPS target |

## 3. Stability & Scalability Budget Assessment
- **60 Hz Telemetry Visuals**: Timestamp-bounded linear/quaternion interval interpolation (`LateUpdate`) cleanly decouples `20 Hz` network jitter from `57–70 FPS` Unity frame presentation without extra CPU or GC overhead.
- **Shader Overhead**: URP `_ADDITIONAL_LIGHTS` pixel loops run strictly within `MAX_VISIBLE_LIGHTS` on ocean/sand only, preserving `57–70 FPS` on integrated Radeon 860M graphics.
