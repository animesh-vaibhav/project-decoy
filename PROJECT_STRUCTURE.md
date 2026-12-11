# Project Decoy V5.0 — Project Structure

| Path | Purpose |
| :--- | :--- |
| `README.md` | Root engineering overview, quickstart, and verification commands |
| `PROJECT_STRUCTURE.md` | This directory map |
| `CHANGELOG.md` | Version history from V3.3 through V5.0 modular reconstruction |
| `pytest.ini` | Configures `testpaths = tests` and `pythonpath = backend` |
| `.gitignore` | Excludes Unity `Library/`, `Temp/`, `Logs/`, large datasets (`*.h5`, `*.csv`), caches, and `backups/` |
| `frontend/unity/` | Complete Unity `6000.6.3f1` (`URP 17.6.0`) project (`Assets/`, `Packages/`, `ProjectSettings/`) |
| `frontend/unity/Assets/Scripts/` | Organized into `Camera/`, `Communication/`, `Controls/`, `Core/`, `Diagnostics/`, `Environment/`, `Vehicle/` |
| `frontend/unity/Assets/UI/` | Glassmorphic UI Toolkit (`AUVDashboard.uxml`, `AUVDashboard.uss`, `AUVDashboardController.cs`) |
| `frontend/unity/Assets/Scenes/` | `SampleScene.unity`, `CoastalShowcase.unity`, `DeepUnderwater.unity`, `EngineeringInspection.unity`, plus `Diagnostics/` & `VisualLab/` |
| `backend/pyproject.toml` & `requirements.txt` | Python package definition and runtime/test dependencies |
| `backend/decoy_backend/` | Modular Python package (`configuration/`, `communication/`, `physics/`, `control/`, `navigation/`, `estimation/`, `sensors/`, `ml_inference/`, `simulation/`, `main.py`) |
| `backend/models/fossen/` | Fossen 6-DOF documentation (`ABOUT.md`, `PARAMETERS.md`), implementation reference, and `validation/` suite |
| `backend/models/pinn_onnx/` | Active `sota_pinn_nndo_v2.onnx(.data)`, `v1_baseline/`, `manifest.json`, `training/`, `inference/`, and `validation/` suite |
| `datasets/raw/` | Immutable synthetic datasets (`sota_auv_dataset.h5`, `sota_auv_dataset.csv`, `sota_auv_dataset_100k_v1.csv`) |
| `datasets/manifests/` | JSON provenance and SHA-256 integrity manifest |
| `tests/` | `backend/`, `integration/`, `regression/`, `performance/`, `fixtures/baseline_golden.json`, `conftest.py` |
| `docs/` | Consolidated technical documentation (`ARCHITECTURE.md`, `MODEL_CATALOG.md`, `TESTING_GUIDE.md`, `INSTALLATION_GUIDE.md`, `TROUBLESHOOTING.md`, and topic subfolders) |
| `reports/` | `system_validation/`, `performance/`, and `experiments/` |
| `future_development/` | Roadmap and research proposals (`ROADMAP.md`, `VISUAL_REALISM.md`, `INTERACTIVE_OBSTACLES.md`, `HAZARD_AVOIDANCE_SIMULATION.md`, `MULTI_AGENT_SYSTEM.md`, `RESEARCH_IDEAS.md`) |
| `scripts/` | Portable batch/PowerShell launchers (`run_backend.bat`, `run_backend.ps1`, `run_tests.bat`, `run_validation.bat`) & `unity_live_verify/V42LiveVerify.cs` |
| `miscellaneous/` | `legacy/`, `archived_experiments/`, `retained_unused_material/`, and `RELOCATION_AND_DELETION_MANIFEST.md` |
| `backups/` | Gitignored local safety snapshots (`PROJECT_DECOY_PRE_V5_RECONSTRUCTION/`, `PROJECT_DECOY_PRE_CLEANUP_PRESERVED/`, `v32_baseline/`) |
