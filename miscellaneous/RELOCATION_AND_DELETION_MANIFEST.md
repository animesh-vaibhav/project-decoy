# Project Decoy V5.0 — File Relocation & Deletion Manifest

**Preserved Pre-V5 Snapshot:**
- Git branch/tag: `PROJECT_DECOY_PRE_V5_RECONSTRUCTION`
- Filesystem snapshot: `backups/PROJECT_DECOY_PRE_V5_RECONSTRUCTION/` (`626` files, `365.41 MB`, SHA-256 verified + `git_history.bundle`)

---

## 1. Relocated Active & Archived Files

| Original Path | New Path | Classification | Notes |
| :--- | :--- | :--- | :--- |
| `animesh vaibhav/decoy/` | `frontend/unity/` | Active Frontend | Moved intact with `Assets/`, `Packages/`, `ProjectSettings/`, `Library/`, and all `.meta` GUIDs |
| `Assets/AUV_Telemetry_Client.cs` (+ `.meta`) | `frontend/unity/Assets/Scripts/Communication/` | Active Frontend | GUID preserved |
| `Assets/CameraOrbit.cs` (+ `.meta`) | `frontend/unity/Assets/Scripts/Camera/` | Active Frontend | GUID preserved |
| `Assets/Scripts/AUVVisualRig.cs`, `AUVMasterworkMeshes.cs` | `frontend/unity/Assets/Scripts/Vehicle/` | Active Frontend | GUIDs preserved |
| `Assets/Scripts/AUVManualInputController.cs` | `frontend/unity/Assets/Scripts/Controls/` | Active Frontend | GUID preserved |
| `Assets/Scripts/EnvironmentLifeBuilder.cs`, `OceanWaveSurface.cs` | `frontend/unity/Assets/Scripts/Environment/` | Active Frontend | GUIDs preserved |
| `Assets/Scripts/SimulationSessionManager.cs` | `frontend/unity/Assets/Scripts/Core/` | Active Frontend | GUID preserved |
| `Assets/Scripts/V38DiagnosticHUD.cs` | `frontend/unity/Assets/Scripts/Diagnostics/` | Active Frontend | GUID preserved |
| `train_pinn_nndo.py`, `train_conditioned_pinn.py`, `train_pinn_kaggle.ipynb` | `backend/models/pinn_onnx/training/` | Required Training | Imports updated to `decoy_backend` & `datasets/raw/` |
| `sota_pinn_nndo_v2.onnx(.data)` | `backend/models/pinn_onnx/` | Active Model | Identical SHA-256; original filename kept for ONNX external-data link |
| `sota_pinn_nndo.onnx(.data)`, `pinn_scalers.pt` | `backend/models/pinn_onnx/v1_baseline/` | Baseline Model | Identical SHA-256 |
| `sota_auv_dataset.h5` | `datasets/raw/sota_auv_dataset.h5` | Active Raw Dataset | Identical SHA-256 (`250,000 x 56`) |
| `animesh vaibhav/sota_auv_dataset.csv` | `datasets/raw/sota_auv_dataset.csv` | Active Raw Dataset Mirror | Identical SHA-256 (`250,000 x 56`) |
| `sota_auv_dataset.csv` (`100k`) | `datasets/raw/sota_auv_dataset_100k_v1.csv` | Historical Raw Dataset | Identical SHA-256 (`100,000 x 56`) |
| `tests/test_v39..v44_matrix.py` | `tests/regression/` | Active Tests | Imports updated to `decoy_backend` |
| `tests/test_backend.py` | `tests/backend/test_backend_core.py` + `tests/integration/test_udp_communication.py` | Active Tests | Split cleanly into unit/model and UDP integration tests |
| `tools/unity_live_verify/V42LiveVerify.cs` | `scripts/unity_live_verify/V42LiveVerify.cs` | Active Utility | Live Unity verification script |
| `tools/validate_v42_pinn_physics.py` | `miscellaneous/legacy/validate_v42_pinn_physics.py` | Superseded Legacy | Replaced by per-model `validation/generate_plots.py` |
| `docs/visualizations/v42/` | `reports/experiments/v42_validation/` | Historical Experiment | Preserved V4.2 benchmark plots & JSON |
| `archive/reference_images/` | `miscellaneous/archived_experiments/reference_images/` | Archived Design Refs | 12 concept PNGs |
| `Miscellaneous/historical_docs/` | `miscellaneous/retained_unused_material/historical_docs/` | Historical Docs | 94 pre-V4.2 notes |
| `docs/V42_*.md`, `docs/V44_*.md` | `docs/<topic>/` & `reports/system_validation/` | Active Docs / Reports | Organized by topic |

---

## 2. Deleted Redundant Files & Evidence

All deleted items below were confirmed exact duplicates or superseded monolithic entry points after migrating and verifying bit-for-bit parity (`max_abs_diff = 0.0`) with `backups/PROJECT_DECOY_PRE_V5_RECONSTRUCTION/` intact:

| Deleted Original Path | Reason | Evidence of Redundancy | Backup Location |
| :--- | :--- | :--- | :--- |
| `sota_auv_generator.py` | Superseded by modular `backend/decoy_backend/physics/` & `simulation/dataset_generator.py` | Golden diff `0.000e+00`; zero imports left after migration | `backups/PROJECT_DECOY_PRE_V5_RECONSTRUCTION/sota_auv_generator.py` |
| `sota_interactive_backend.py` | Superseded by modular `backend/decoy_backend/` | Golden diff `0.000e+00` across Fossen & PINN trajectories | `backups/PROJECT_DECOY_PRE_V5_RECONSTRUCTION/sota_interactive_backend.py` |
| `sota_pinn_nndo_v2.onnx(.data)`, `sota_pinn_nndo.onnx(.data)`, `pinn_scalers.pt` (root + old `models/`) | Exact duplicate ONNX/scaler copies | Identical SHA-256 in `backend/models/pinn_onnx/` | `backups/PROJECT_DECOY_PRE_V5_RECONSTRUCTION/` |
| `sota_auv_dataset.h5`, `sota_auv_dataset.csv` (root), `animesh vaibhav/sota_auv_dataset.csv` | Exact duplicate copies after copy to `datasets/raw/` | Identical SHA-256 in `datasets/raw/` | `backups/PROJECT_DECOY_PRE_V5_RECONSTRUCTION/` |
| `train_pinn_nndo.py`, `train_conditioned_pinn.py`, `train_pinn_kaggle.ipynb` (root) | Migrated to `backend/models/pinn_onnx/training/` | Canonical copies verified in `training/` | `backups/PROJECT_DECOY_PRE_V5_RECONSTRUCTION/` |
| `requirements.txt` (root) | Consolidated into `backend/requirements.txt` & `backend/pyproject.toml` | Canonical dependency list in `backend/` | `backups/PROJECT_DECOY_PRE_V5_RECONSTRUCTION/requirements.txt` |
| `tests/test_*.py` (old root files) | Migrated into `tests/backend/`, `tests/integration/`, `tests/regression/` | Prevent duplicate pytest collection | `backups/PROJECT_DECOY_PRE_V5_RECONSTRUCTION/tests/` |
| `animesh vaibhav/omni_raw_data/` | Empty directory (`0` files) | Verified `0` files in Stage 1 audit | N/A (empty) |
| `__pycache__/`, `.ipynb_checkpoints/` | Disposable Python/Jupyter caches | Re-generated automatically | Excluded cache |
