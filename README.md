# Project Decoy V5.0

Project Decoy is a real-time 6-degree-of-freedom (6-DOF) autonomous underwater decoy digital twin. It couples an authoritative `20 Hz` Python physics, estimation, guidance, and neural-surrogate backend (`backend/decoy_backend`) over localhost UDP with a Unity `6000.6.3f1` (`URP 17.6.0`) 3D visualization and interactive engineering dashboard (`frontend/unity`).

---

## 1. What Project Decoy Demonstrates
- **Authoritative 6-DOF Marine Vehicle Dynamics:** Full Fossen rigid-body and hydrodynamic equations (added mass, linear/quadratic drag, metacentric righting moments, CTD seawater properties, Airy surface waves, and 9-unit symmetrical propulsion).
- **Estimation & Disturbance Rejection:** Vectorized 12-DOF Unscented Kalman Filter (`UKFStateEstimator`), singularity-free `SO(3)` quaternion observer for vertical (`+90°`) sonar-up maneuvers, and calibrated anti-windup Nonlinear Disturbance Observer (`NonlinearDisturbanceObserver`).
- **Physics-Informed Neural Surrogate (PINN ONNX):** Cholesky-SPD mass matrix, exact skew-symmetric Coriolis matrix ($\boldsymbol{\nu}^\top \mathbf{C}\boldsymbol{\nu} \approx 7.36 \times 10^{-15}\text{ W}$), strictly positive damping, and `±35°` out-of-distribution (OOD) gating running at `~0.17 ms` per step on CPU.
- **Multi-Biome 3D Visualization:** Four Unity scenes (`SampleScene`, `CoastalShowcase`, `DeepUnderwater`, `EngineeringInspection`) with procedural reefs/vents/kelp/corals, obstacle colliders, deep-sea searchlight, abyssal blue glimmers, and an Apple-inspired frosted dark glassmorphism UI Toolkit dashboard.

---

## 2. System Architecture & Communication
- **Backend (`backend/decoy_backend/`):** Executes the `20 Hz` (`dt = 0.05 s`) simulation loop (`main.py`), listens for Unity JSON commands on **UDP `5005`**, transmits 42-float (`168-byte`) primary telemetry on **UDP `5006`**, and transmits 14-float (`56-byte`) extended guidance/vertical-fan telemetry on **UDP `5007`**.
- **Frontend (`frontend/unity/`):** Receives UDP packets on a background thread (`AUV_Telemetry_Client.cs`), interpolates NED state into Unity `[East, -Down, North]` coordinates at `60+ FPS`, renders the 6-zone CAD cutaway vehicle (`AUVVisualRig.cs`), and sends pilot/environment UI changes back to Python.

See [docs/ARCHITECTURE.md](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/docs/ARCHITECTURE.md) and [PROJECT_STRUCTURE.md](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/PROJECT_STRUCTURE.md) for the complete module map and packet schemas.

---

## 3. Models & Datasets
- **Fossen 6-DOF Model (`backend/models/fossen/`):** Analytical plant and control reference ([ABOUT.md](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/backend/models/fossen/ABOUT.md), [PARAMETERS.md](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/backend/models/fossen/PARAMETERS.md)).
- **Conditioned PINN ONNX v2 (`backend/models/pinn_onnx/`):** `ConditionedFossenPINN` (`30,170` trainable parameters, opset `18`, `sota_pinn_nndo_v2.onnx`) + preserved v1 baseline (`v1_baseline/sota_pinn_nndo.onnx`) ([ABOUT.md](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/backend/models/pinn_onnx/ABOUT.md), [manifest.json](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/backend/models/pinn_onnx/manifest.json)).
- **Datasets (`datasets/`):** In-house synthetic 6-DOF RK4 trajectories (`datasets/raw/sota_auv_dataset.h5`, `250,000 × 56`, plus CSV mirror and `100k` v1 history) ([DATASET_CATALOG.md](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/datasets/DATASET_CATALOG.md)).

---

## 4. Installation & Dependencies
- **Hardware Envelope Tested:** Windows 11, `AMD Ryzen AI 7 350`, `AMD Radeon 860M` iGPU, `32 GB RAM`.
- **Python (`3.10+`, tested on `3.12.10`):**
  ```powershell
  pip install -r backend/requirements.txt
  ```
- **Unity:** Unity `6000.6.3f1` (`URP 17.6.0`). See [docs/INSTALLATION_GUIDE.md](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/docs/INSTALLATION_GUIDE.md).

---

## 5. Quick Start (Launch & Shutdown)
1. **Start the Python backend** (from any directory):
   ```bat
   scripts\run_backend.bat pinn
   ```
   *(Pass `fossen` instead of `pinn` to run purely analytical Fossen control.)*
2. **Open Unity:** Launch Unity `6000.6.3f1` on `frontend/unity`, open `Assets/Scenes/SampleScene.unity`, and press **Play**.
3. **Verify connection:** Confirm the top-left dashboard status pill turns green (`UDP 5005/5006 LOCKED`).
4. **Shut down:** Exit Play Mode in Unity, then press `Ctrl+C` in the backend terminal.

---

## 6. Testing & Reproducing Model Evaluations
- **Run all automated backend, integration, regression, and performance tests:**
  ```bat
  scripts\run_tests.bat
  ```
- **Reproduce all Fossen & PINN ONNX validation metrics, CSV tables, and plots:**
  ```bat
  scripts\run_validation.bat
  ```
  Outputs are written directly to `backend/models/fossen/validation/` and `backend/models/pinn_onnx/validation/`. See [docs/TESTING_GUIDE.md](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/docs/TESTING_GUIDE.md).

---

## 7. Known Limitations & Future Development
- **PINN Yaw/Pitch Dataset Gap:** The `sota_auv_dataset.h5` training targets omit the closed-loop aft-fin cross-coupling (`95 * u_fwd * v`). Runtime `PinnOnnxRuntime` compensates via `tau_diag_ref` residual isolation and `±35°` OOD pitch gating.
- **Analytical Obstacle Avoidance:** Current obstacle avoidance uses pre-registered circular seabed landmarks rather than dynamic 3D mesh raycasting.
- **Future Roadmap (`future_development/`):** Visual realism upgrades, interactive 3D obstacles, educational simulated moving-hazard avoidance, and cooperative multi-agent mesh networking are documented separately in [future_development/ROADMAP.md](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/future_development/ROADMAP.md) (not yet implemented).

---

## 8. Top-Level Directory Map
```text
project decoy/
├── README.md                  # Master project overview & quickstart
├── PROJECT_STRUCTURE.md       # Complete directory & module inventory
├── CHANGELOG.md               # V3.x -> V4.x -> V5.0 release history
├── frontend/unity/            # Unity 6000.6.3f1 URP frontend
├── backend/                   # Modular decoy_backend package + fossen & pinn_onnx models
├── datasets/                  # Immutable raw datasets, processed area & provenance manifests
├── tests/                     # Centralized backend, integration, regression & performance tests
├── docs/                      # Architecture, catalog, installation, testing & troubleshooting guides
├── reports/                   # System validation, performance & experiment reports
├── future_development/        # Separate forward-looking roadmap & research proposals
├── scripts/                   # Portable Windows launch, test, validation & live-verify scripts
└── miscellaneous/             # Archived schematics, legacy scripts, historical docs & manifest
```
