# Additional Research Opportunities (`RESEARCH_IDEAS.md`)

| Idea | Description & Benefit | Dependencies | Hardware / Complexity | Stages |
| :--- | :--- | :--- | :--- | :--- |
| **Telemetry Replay & Scenario Recording** | Record timestamped `(UI_cmd, 42f_pkt, 14f_pkt)` streams to `.jsonl`/`.parquet` for deterministic playback and debugging | `udp_bridge.py`, `AUV_Telemetry_Client.cs` | Minimal CPU/RAM; **Low** | 1. Logger hook -> 2. Playback mode in `main.py` -> 3. Timeline scrubber in UI |
| **Scenario Editor** | JSON/YAML mission builder defining currents, sea state, seabed profile, and waypoints reproducibly | `parameters.py`, `guidance_planner.py` | Negligible; **Low–Medium** | 1. Schema -> 2. Loader CLI -> 3. Unity preset selector |
| **Improved Sensor Fusion (DVL Dropouts & USBL)** | Model bottom-lock DVL dropouts at high altitude (> 30 m) and asynchronous USBL range-bearing updates inside `UKFStateEstimator` | `ukf_observer.py`, `acoustic_drfm.py` | `< 0.5 ms` CPU; **Medium** | 1. Measurement gating -> 2. Asynchronous update -> 3. Monte Carlo validation |
| **Digital-Twin Validation Pipeline** | Automated comparison of logged sea-trial / synthetic reference traces against `fossen` and `pinn` predictions | `tests/regression/`, `validation/` | Offline CPU; **Medium** | 1. Trace schema -> 2. Residual report generator |
| **Environmental Mapping (Online Bathymetry)** | Fuse DVL 4-beam altitude into a live 2.5D seabed heightmap grid (`SeabedMesh`) | `AUVVisualRig.cs`, `guidance_planner.py` | `< 50 MB` RAM; **Medium–High** | 1. Beam intersections -> 2. Occupancy/height grid -> 3. Planner query |
| **PINN Model Compression & INT8/FP16 Quantization** | Benchmark ONNX Runtime static quantization / pruning for multi-agent scaling | `pinn_onnx/training/`, `onnxruntime` | CPU / Ryzen AI NPU research; **Medium** | 1. Quantize v2 -> 2. Verify SPD & skew preservation -> 3. Latency benchmark |
| **Automated Test Generation & Profiling** | Property-based fuzzing (`hypothesis`) for UI JSON payloads + `cProfile` / Unity Profiler regression gates | `tests/`, `pytest` | Offline CPU; **Low–Medium** | 1. Payload fuzzers -> 2. Automated flamegraph report |
