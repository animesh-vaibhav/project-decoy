# Project Decoy V5.0 — Reconstruction, Audit & Regression Report

## 1. Executive Summary

Project Decoy has been restructured from a flat, mixed script repository into a cleanly separated cyber-physical engineering system:

- **Frontend (`frontend/unity/`):** Unity `6000.6.3f1` (`URP 17.6.0`) simulation project with C# scripts grouped cleanly under `Assets/Scripts/{Camera,Communication,Controls,Core,Diagnostics,Environment,Vehicle}/` while preserving all `.meta` GUIDs, scene references, materials, and shaders (`0` missing `.meta` files, `0` compilation errors, `0` console errors/warnings).
- **Backend (`backend/decoy_backend/`):** Modular Python 6-DOF simulation package organized into `configuration/`, `physics/`, `sensors/`, `estimation/`, `ml_inference/`, `navigation/`, `communication/`, `control/`, `simulation/`, and `main.py` CLI entry point.
- **Models (`backend/models/`):** Independent model hubs for `fossen/` (`ABOUT.md`, `PARAMETERS.md`, `validation/`) and `pinn_onnx/` (`sota_pinn_nndo_v2.onnx`, `v1_baseline/sota_pinn_nndo.onnx`, `pinn_scalers.pt`, `manifest.json`, `ABOUT.md`, `PARAMETERS.md`, `training/`, `validation/`), each with reproducible validation scripts, tables, JSON metrics, and 5 publication-ready plots.
- **Datasets (`datasets/`):** Raw datasets isolated in `datasets/raw/` (`sota_auv_dataset.h5`, `sota_auv_dataset.csv`, `sota_auv_dataset_100k_v1.csv`) with full SHA-256 checksums and provenance documented in `datasets/DATASET_CATALOG.md` and `datasets/manifests/sota_auv_dataset_manifest.json`.
- **Tests (`tests/`):** Centralized pytest suite organized into `tests/{backend,integration,regression,performance,fixtures}/`.
- **Documentation, Launch Scripts, Reports & Future Roadmap:** Complete root `README.md`, `PROJECT_STRUCTURE.md`, `CHANGELOG.md`, `docs/`, `scripts/`, `reports/`, `future_development/`, and audited `miscellaneous/` cleanup manifest.

---

## 2. Preservation & Pre-V5 Snapshot

- **Git Tag / Branch:** Tag `PROJECT_DECOY_PRE_V5_RECONSTRUCTION` on branch `v5.0-reconstruction` (commit `7a44974`, including 31 URP-upgraded `.mat` files).
- **Filesystem Snapshot:** `backups/PROJECT_DECOY_PRE_V5_RECONSTRUCTION/` containing `626` files (`365.41 MB`) plus `git_history.bundle` covering 17 Git refs, SHA-256 verified against the pre-cleanup project tree.
- **Model & Dataset Bit-Identity Verified:** All active ONNX binaries (`.onnx` and `.onnx.data` external weights), PyTorch scaler bundle (`pinn_scalers.pt`), and HDF5/CSV datasets match pre-V5 SHA-256 digests identically.

---

## 3. Before-and-After Numerical & Behavioural Regression

### A. Golden Numerical Equivalence (`tests/fixtures/baseline_golden.json`)

| Verification Check | Pre-V5 Baseline | V5.0 Modular Output | Max Abs Diff | Result |
| :--- | :--- | :--- | :--- | :--- |
| Fossen 6-DOF derivative (`f_nom`) | 12-state reference vector | `decoy_backend.physics.fossen_dynamics` | `0.000e+00` | EXACT MATCH |
| 120-step Closed-Loop `fossen` Trajectory Terminal Pos (NED m) | `[7.3846, -3.6633, 4.4967]` | `[7.3846, -3.6633, 4.4967]` | `0.000e+00` | EXACT MATCH |
| 120-step Closed-Loop `pinn` Trajectory Terminal Pos (NED m) | `[7.3581, -3.6784, 4.6145]` | `[7.3581, -3.6784, 4.6145]` | `0.000e+00` | EXACT MATCH |
| ONNX Runtime `v2` & `v1` Inference Outputs | Golden reference tensors | `PinnOnnxRuntime` | `< 1e-6` | EXACT MATCH |

### B. Automated Test Suite

- **Pre-V5 Baseline (`pytest`):** `75 passed`, `0 failed` (`161.40 s`).
- **Post-Restructuring V5.0 Suite (`pytest tests/ -v`):** **`82 passed` in `181.22 s` (`0 failed`, `0 skipped`)**, covering unit tests (`backend`), binary/UDP roundtrip (`integration`), V3.9–V4.4 & golden regression matrices (`regression`), and step-budget/ONNX latency tests (`performance`).

### C. Live Unity + Backend Integration Verification

- Launched `scripts/run_backend.bat pinn` (`task-432`) and confirmed binary UDP `5005/5006/5007` roundtrip (`42f` = 168 bytes primary, `14f` = 56 bytes extended).
- Connected live Unity `6000.6.3f1` (`frontend/unity`) in Play Mode across `SampleScene`, `CoastalShowcase`, `DeepUnderwater`, and `EngineeringInspection` (`task-499`):
  - Active 20 Hz UDP bidirectional communication (`20.0 - 20.6 Hz` receive rate, `776 - 779` byte JSON upstream packets).
  - Live `controllerMode = pinn` execution (`0.62 - 0.72 ms` telemetry ONNX latency) and active bounded `patrol` progression (`wp=7/8`, `wp=2/8`, `wp=4/8`).
  - `EngineeringInspection` verified `inspectionMode = True` (`flags = 449`).
  - `consoleErrors = 0`, `consoleWarnings = 0`, `compilationFailed = false`, clean graceful shutdown.

---

## 4. Scientific Validation Summary (`backend/models/`)

- **Fossen 6-DOF Validation (`backend/models/fossen/validation/generate_plots.py`):**
  - Terminal position error: `0.2125 m` (step response); `0.75 m` settling time: `11.6 s`; climb overshoot: `0.0 m`.
  - Calm equilibrium hold position error: `3.0e-6 m`; Coriolis/centripetal work skew conservation: `9.24e-13 W` max.
  - RK4 `dt=0.05 s` vs `dt=0.005 s` fidelity: Pos MAE `1.05e-7 m`, Pos RMSE `1.83e-7 m`, Vel RMSE `1.29e-7 m/s`.
  - Shallow storm `5x5` matrix: Mean err `0.2566 m`, Max err `0.4863 m`, Max roll `12.15 deg`; seabed `4x5` min clearance `1.2365 m`; LHS `N=20` mean err `0.2506 m` (max `0.2681 m`).
- **PINN ONNX (`v2`, opset `18`, `30,170` params) Validation (`backend/models/pinn_onnx/validation/generate_plots.py`, `N=5,000` held-out):**
  - Per-axis MAE: `[1.4911, 2.2953, 0.7679, 1.1718, 19.5509, 75.4616]`.
  - Per-axis RMSE: `[2.8634, 3.6191, 1.6382, 2.2388, 35.4454, 107.7714]`.
  - Per-axis $R^2$: `[0.99987, 0.99362, 0.99979, 0.58065, 0.01215, -0.01391]`.
  - Within-10-unit tolerance accuracy: `[98.30%, 97.32%, 99.54%, 99.16%, 59.96%, 30.92%]`.
  - Coriolis skew conservation error: `7.355e-15 W`; NNDO disturbance event detection (`|tau_dX| > 15 N`): Acc `0.6732`, P `0.4461`, R `0.0748`, F1 `0.1281`.
  - Precision/Recall/F1 for Fossen ODEs: Marked `N/A` (continuous physical dynamical system, not classification).

---

## 5. Known Boundaries & Status Classification

- **Implemented & Tested:** Separated `frontend/unity` and `backend/decoy_backend` (`48` Python files, `9` Unity C# scripts), bit-exact physics/ONNX parity (`0.000e+00` diff), `82/82` automated tests, reproducible Fossen/PINN plots and metrics, and live 4-scene Unity Play Mode UDP verification.
- **Preserved Intact:** Pre-V5 backup snapshot (`626` files), all ONNX weights & scalers, all 3 raw HDF5/CSV datasets, Unity GUIDs & scenes.
- **Archived (`miscellaneous/`):** Pre-V4.2 historical docs (`94` files), V4.2 design concept images (`12` PNGs), superseded `validate_v42_pinn_physics.py`.
- **Removed as Confirmed Redundant:** Root monolithic copies (`sota_auv_generator.py`, `sota_interactive_backend.py`), duplicate ONNX/scaler/dataset copies, empty `animesh vaibhav/omni_raw_data/`, old scattered `tests/test_*.py`, and `__pycache__`/`.ipynb_checkpoints/`.
- **Future Research (`future_development/`):** Ocean wave shaders, interactive underwater obstacles, moving-hazard avoidance simulation, and multi-agent cooperative mesh networking (explicitly separated as non-implemented roadmap items).
