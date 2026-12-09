# V3.7 Regression Test & Verification Matrix (All Passed)

All automated, compiler, live Unity Editor, visual capture, and backend tests ran cleanly after the final fixes:

| Check | Tool / Command | Result | Scope / Notes |
|---|---|---|---|
| **Live Unity Editor Console & Compile** | `unity command console status` (`PID 11580`) | **PASS (`0` errors, `0` warnings)** | `compilationFailed: false`; zero `Shader error` lines in `Logs/Editor.log` |
| **Live Unity Material & Shader Audit** | `V37RenderingReconstructionTool.AuditAllRenderersAndShaders()` | **PASS (`68/68`, `Broken: 0`)** | Active RP: `PC_RPAsset`, Quality: `PC` |
| **Live Scene Builds & Serialization** | `V33PresentationBuilder.BuildAllV33Assets()` | **PASS (`EXIT: 0`)** | Built & saved all 6 presentation/lab scenes + prefabs without crashes |
| **Live `1280×720` Visual Verification** | `unity command capture game_view` | **PASS (Zero pink pixels)** | Inspected `SampleScene` (incl. Play Mode HUD), `URP_Rendering_Diagnostic`, `CoastalShowcase`, `DeepUnderwater`, `EngineeringInspection`, `VehicleComparison` |
| **Unity C# Roslyn Compile** | `verify_unity_cs.py` (`csc.dll` `4.10.0`) | **PASS (`EXIT: 0`)** | Both `Assembly-CSharp` and `Assembly-CSharp-Editor` |
| **UI & Telemetry Contracts** | `check_ui_contracts.py` | **PASS (`147` Q<> IDs, `32` JSON keys)** | `Missing UXML names: []`; `Missing USS classes: []` |
| **Full Backend Suite (incl. UDP)** | `pytest tests/test_backend.py -v` (`BypassSandbox: true`) | **PASS (`18 passed in 14.89s`)** | Includes both `test_udp_drain_preserves_reset_event` and `test_udp_drain_and_latch` |
| **Backend 20 Hz Profiler** | `profile_backend_v36.py` | **PASS** | `fossen` `3.60 ms` mean (`148.4 MB`), `pinn` `4.18 ms` mean (`0.29 ms` ONNX, `150.9 MB`) |
