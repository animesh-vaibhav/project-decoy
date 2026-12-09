# V4.0 Hardware Benchmark & Performance Report

**Hardware Target**: HP EliteBook 6 G1a (`AMD Ryzen AI 7 350`, `AMD Radeon 860M` iGPU, `32 GB RAM`)  
**Settings**: `1280 × 720`, URP Low (`renderScale = 0.85`, `shadowDistance = 30 m`, MSAA `1x`, Low-Tier Ocean Grid), Python `20 Hz` (`dt = 0.05 s`)

---

## 1. Python Backend & ONNX CPU Inference (`benchmark_ml_v40.py`, 400 steps)

| Mode | Mean Step (`ms`) | p95 Step (`ms`) | ONNX Inference (`ms`) | 20 Hz (`50 ms`) CPU Headroom |
| :--- | :---: | :---: | :---: | :---: |
| `Fossen + NDO/UKF (Default)` | `5.41–5.43 ms` | `7.50–7.53 ms` | `0.00 ms` | **~89% spare CPU budget** |
| `Fossen + NDO/UKF + PINN/ONNX` | `5.87–5.88 ms` | `7.58–7.91 ms` | `0.33–0.40 ms` | **~88% spare CPU budget** |

---

## 2. Live Unity 6000.6.3f1 + URP 17.6.0 Play Mode Telemetry (`1280 × 720`)
Captured with simultaneous Python backend UDP streaming at `20 Hz`:
- **`SampleScene` (Deep Open Ocean, Fossen)**: `FPS = 63` (target `>= 30 FPS`), Backend Step `3.89 ms`.
- **`CoastalShowcase` (Shallow Seabed Caustics, PINN ONNX)**: `FPS = 59`, Backend ONNX Inference `0.98 ms`.
- **`EngineeringInspection` (Cutaway Inspector Lab)**: `FPS = 59`, Backend Idle Step `0.05 ms`.

All three production scenes run smoothly above `~59–63 FPS` (`~2x` above the `30 FPS` laptop target) while maintaining exact `20 Hz` real-time backend determinism.
