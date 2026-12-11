# Changelog

## V5.0 — Complete Modular Reconstruction, Model Documentation, Provenance & Validation
- **Preservation:** Created Git tag `PROJECT_DECOY_PRE_V5_RECONSTRUCTION` on branch `v5.0-reconstruction` and verified `backups/PROJECT_DECOY_PRE_V5_RECONSTRUCTION/` (`626` files, `365.41 MB` + `git_history.bundle`).
- **Frontend/Backend Separation:** Relocated Unity `6000.6.3f1` project into `frontend/unity/` with C# scripts grouped cleanly under `Assets/Scripts/{Camera,Communication,Controls,Core,Diagnostics,Environment,Vehicle}/` preserving 100% of `.meta` GUIDs.
- **Backend Modularization:** Refactored monolithic `sota_auv_generator.py` and `sota_interactive_backend.py` into `backend/decoy_backend/` (`configuration`, `communication`, `physics`, `control`, `navigation`, `estimation`, `sensors`, `ml_inference`, `simulation`, `main.py`) with `0.000e+00` golden numerical drift against pre-V5 baseline.
- **Models & Scientific Validation:** Dedicated `backend/models/fossen/` and `backend/models/pinn_onnx/` sections with `ABOUT.md`, `PARAMETERS.md`, `manifest.json`, and reproducible per-model `validation/generate_plots.py` suites generating `10` analytical figures, CSV metric tables, and JSON results.
- **Datasets & Provenance:** Centralized raw datasets in `datasets/raw/` with SHA-256 manifest (`datasets/manifests/sota_auv_dataset_manifest.json`) and `DATASET_CATALOG.md`.
- **Testing & Launch:** Centralized `82` tests into `tests/{backend,integration,regression,performance}/` with `tests/fixtures/baseline_golden.json` and portable launchers in `scripts/`.
- **Cleanup & Future Roadmap:** Removed confirmed duplicate files, archived historical artifacts into `miscellaneous/` with `RELOCATION_AND_DELETION_MANIFEST.md`, and separated forward-looking proposals into `future_development/`.

## V4.4 — Shallow Storm Idle Physics, Cross-Scene Biomes & Lighting Recovery
- Calibrated anti-windup NDO (`diag([1.35, 1.35, 1.40, 1.25, 1.25, 1.25])`), Schmitt-trigger weathervaning, universal yaw slew limit, and $C^0$ transit blending.
- Restored deep-sea searchlight, `Abyssal_Glimmer_Dots`, hull exterior fill lighting, and full 3-scene procedural biomes with obstacle colliders (`75/75` tests pass).

## V4.2 — Bounded Patrol/Survey, $C^\infty$ Vertical Control & Glassmorphism UI
- Fixed 20 Hz UDP heartbeat route-anchor dragging, added `SO(3)` high-pitch observer for `+90°` vertical sonar-up, exported conditioned PINN v2 (`sota_pinn_nndo_v2.onnx`), and redesigned UI Toolkit dashboard.

## V3.9–V4.1 — 6-DOF Dynamics, 8-Fan Symmetrical Propulsion & Multi-Scene Architecture
- Upgraded propulsion to 8 symmetrical `45°` ducted side fans + aft propeller, added `SimulationSessionManager` persistent multi-scene coordinator, DVL attachment, and Ghost comparison modes.
