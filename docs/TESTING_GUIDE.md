# Project Decoy V5.0 — Testing & Validation Guide (`docs/TESTING_GUIDE.md`)

## 1. Automated Python Test Suite (`tests/`)
Run the entire suite (`82` tests across unit, model/dataset integrity, UDP integration, golden & V3.9–V4.4 regressions, and 20 Hz CPU performance) from the repository root or via the portable batch script:

```bat
scripts\run_tests.bat
```

Or run individual categories with `pytest`:
```powershell
pytest tests/backend/ -v       # Core physics, UKF/NDO, ONNX & dataset/model checksums
pytest tests/integration/ -v   # UDP 5005/5006/5007 packet draining & binary schema
pytest tests/regression/ -v    # Golden pre-V5 baseline equivalence + V3.9..V4.4 matrices
pytest tests/performance/ -v   # 20 Hz step budget (< 50 ms), ONNX latency & memory stability
```

## 2. Model Validation & Visualization Reproduction
```bat
scripts\run_validation.bat
```
- **Fossen Validation:** `python backend/models/fossen/validation/generate_plots.py` -> generates `figures/fig01..fig05`, `tables/*.csv`, and `results/fossen_validation_results.json`.
- **PINN ONNX Validation:** `python backend/models/pinn_onnx/validation/generate_plots.py` -> evaluates `sota_pinn_nndo.onnx` (v1) and `sota_pinn_nndo_v2.onnx` (v2) on `N=5,000` held-out samples from `datasets/raw/sota_auv_dataset.h5` and writes `figures/fig01..fig05`, `tables/*.csv`, and `results/pinn_validation_results.json`.

## 3. Unity Verification
- Open `frontend/unity` in Unity `6000.6.3f1` (or drive via `unity-cli` with `com.unity.pipeline`).
- Unity Test Framework (`com.unity.test-framework` `1.8.0`) requires any Unity test assemblies (`.asmdef`) to stay inside `frontend/unity/Assets/`.
- Live multi-scene verification (`SampleScene`, `CoastalShowcase`, `DeepUnderwater`, `EngineeringInspection`) uses `scripts/unity_live_verify/V42LiveVerify.cs`:
  ```powershell
  unity command script run --project-path frontend\unity --caller plugin --skill unity-pipeline --file scripts\unity_live_verify\V42LiveVerify.cs --entry V42LiveVerify.RunCoastal
  ```
