# Project Decoy V5.0 — Troubleshooting (`docs/TROUBLESHOOTING.md`)

| Symptom | Likely Cause | Fix |
| :--- | :--- | :--- |
| Dashboard badge stays `WAITING (UDP 5006)` | Python backend not running or port `5005`/`5006` already bound by an orphaned `python.exe` | Stop any existing `decoy_backend` process, start `scripts\run_backend.bat pinn`, then toggle Unity Play Mode |
| `ModuleNotFoundError: No module named 'decoy_backend'` | Running Python directly without `backend/` on `PYTHONPATH` | Use `scripts\run_backend.bat`, `scripts\run_tests.bat`, or `set PYTHONPATH=backend` (or `pip install -e backend/`) |
| `ONNXRuntimeError` loading `.onnx.data` | `.onnx` and `.onnx.data` separated or renamed | Keep `sota_pinn_nndo_v2.onnx` beside `sota_pinn_nndo_v2.onnx.data` with original filenames |
| Pink materials or missing scripts in Unity | `.meta` files separated or URP settings altered | Ensure every asset/script `.meta` stays intact; verify `PC_RPAsset` / `Mobile_RPAsset` in Graphics Settings |
| Low FPS on integrated Radeon 860M | `HIGH` ocean shader tier or Bloom over-exposure | Switch quality tier in UI to `MED` or `LOW`; see [V42_SETUP_EXECUTION_AND_TROUBLESHOOTING.md](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/docs/installation/V42_SETUP_EXECUTION_AND_TROUBLESHOOTING.md) |
| Shallow storm idle oscillations (historical) | Unfiltered NDO / unlatched weathervaning | Fixed in V4.4; see [V44_STORM_IDLE_FIX_AND_ROOT_CAUSE.md](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/docs/troubleshooting/V44_STORM_IDLE_FIX_AND_ROOT_CAUSE.md) |
