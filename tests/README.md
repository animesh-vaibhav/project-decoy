# Project Decoy Test Suite (`tests/`)

All automated backend, integration, regression, model/dataset integrity, and performance tests live under `tests/`:

| Directory | Scope |
| :--- | :--- |
| `backend/` | Unit & physics tests (Fossen 6-DOF, CTD, propulsion, UKF/NDO, ONNX v1/v2, dataset & model checksums) |
| `integration/` | UDP port `5005/5006/5007` packet draining, latching, and 42f/14f binary schema checks |
| `regression/` | Golden-reference equivalence vs pre-V5 snapshot (`fixtures/baseline_golden.json`) + V3.9–V4.4 verification matrices |
| `performance/` | 20 Hz (`50 ms`) real-time step budget, ONNX inference latency, and memory stability checks |
| `fixtures/` | Golden-reference baseline snapshots (`baseline_golden.json`) |

## Commands (run from project root or via `scripts/run_tests.bat`)

```powershell
# Run the complete backend, integration, regression & performance suite
pytest tests/ -v

# Run a single category
pytest tests/backend/ -v
pytest tests/integration/ -v
pytest tests/regression/ -v
pytest tests/performance/ -v
```

## Unity Tests & Live Play Mode Verification
- Unity's `com.unity.test-framework` (`1.8.0`) requires any Unity Editor/PlayMode test assemblies (`.asmdef`) to reside inside `frontend/unity/Assets/`. Currently, live multi-scene Unity verification is performed via `scripts/unity_live_verify/V42LiveVerify.cs` executed with `unity command script run` against `frontend/unity` and verified against `console status` (zero compile/runtime errors).
- Model validation plots and metric tables are reproduced via:
  - `python backend/models/fossen/validation/generate_plots.py`
  - `python backend/models/pinn_onnx/validation/generate_plots.py`
