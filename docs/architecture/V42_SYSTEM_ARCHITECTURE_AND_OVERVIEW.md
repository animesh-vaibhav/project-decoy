# Marine Digital Twin V4.2 — System Architecture & Project Overview

> **Target Platform:** HP EliteBook 6 G1a (`AMD Ryzen AI 7 350`, `AMD Radeon 860M` iGPU, `32 GB RAM`, Windows)  
> **Simulation Stack:** Python `20 Hz` 6-DOF Cyber-Physical Backend + Unity `6000.6.3f1` (`URP 17.6.0`) Interactive 3D Digital Twin  
> **Design Targets:** `1280x720`, ~`30–60 FPS` live client, `<= 5 ms` backend step latency, 100% free & local-first execution

---

## 1. High-Level Purpose

**Project Decoy (Marine Digital Twin V4.2)** is a closed-loop cyber-physical engineering simulator for an Autonomous Underwater Vehicle (AUV) equipped with acoustic DRFM decoy capability, a 9-unit hybrid propulsion system (one aft ducted propeller + eight `45°`-cant side thrusters arranged across four symmetric bays), a Variable Buoyancy System (VBS), and X-stern control fins.

It joins two processes over local UDP (`127.0.0.1`):

1. **Authoritative Python Physics, State Estimation & AI Backend (`sota_interactive_backend.py`)**
   - Integrates **Fossen 6-DOF hydrodynamic equations** via 4th-order Runge-Kutta (`RK4`) at `20 Hz` (`dt = 0.05 s`).
   - Runs a **25-sigma-point vectorized Unscented Kalman Filter (UKF)** with high-pitch `SO(3)` singularity protection past `±55°`.
   - Estimates unknown environmental/unmodeled wrenches with a **Nonlinear Disturbance Observer (NDO)**.
   - Executes **Dynamic-Output MPC (DO-MPC)** paired with **Adaptive Integral Line-of-Sight (ILOS)** guidance, bounded obstacle-aware **Patrol/Survey** routing, and optional **ONNX Physics-Informed Neural Network (`sota_pinn_nndo_v2.onnx`)** residual prediction.
2. **Real-Time Unity 3D Visualization & Glassmorphic Engineering HUD (`animesh vaibhav/decoy/`)**
   - Renders the multi-part CAD-grade AUV (`AUVVisualRig.cs` + `AUVMasterworkMeshes.cs`) alongside the preserved reference hull (`AUV_Original.prefab`).
   - Populates procedural GPU-instanced underwater biomes (`EnvironmentLifeBuilder.cs`) across coastal, open-ocean, deep-abyssal, and daytime inspection environments (`SimulationSessionManager.cs`).
   - Provides an Apple-inspired frosted dark glassmorphism UI Toolkit dashboard (`AUVDashboard.uxml`, `AUVDashboard.uss`, `AUVDashboardController.cs`) and a live diagnostic overlay (`V38DiagnosticHUD.cs`).

---

## 2. Closed-Loop Runtime Data Flow

```text
+-------------------------------------------------------------------+
|                        UNITY 3D FRONTEND                          |
|  AUVDashboardController / AUVManualInputController / SceneMgr     |
|        | (20 Hz UDP JSON + dirty-flag immediate push)             |
|        v                                                          |
|  UDP Port 5005 (38 standard JSON keys + optional init_z)          |
+-------------------------------------------------------------------+
         |
         v
+-------------------------------------------------------------------+
|                   PYTHON CYBER-PHYSICAL BACKEND                   |
|  drain_latest_ui_packets() -> apply_ui_payload()                  |
|    -> Adaptive ILOS / Bounded Patrol & Survey Planner             |
|    -> DO-MPC + NDO + UKF (Fossen Analytical or ONNX PINN v2)      |
|    -> 9-Unit Control Allocator (tau -> Aft RPM, 8 Fans, Fins, VBS)|
|    -> 6-DOF Quaternion RK4 Plant + Seabed / Surface Boundaries    |
|        |                           |                              |
|        v                           v                              |
|  UDP Port 5006               UDP Port 5007                        |
|  42 floats (168 bytes)       14 floats (56 bytes)                 |
|  Pose, vel, NDO, UKF, flags  Vert fans, ILOS metrics, active WP   |
+-------------------------------------------------------------------+
         |                           |
         +-------------+-------------+
                       v
+-------------------------------------------------------------------+
|                   UNITY STATE & RENDER PIPELINE                   |
|  AUV_Telemetry_Client (NED -> Unity Y-up, 60 Hz interpolation)    |
|    -> AUVVisualRig (spin aft prop/8 side fans, fins, bubbles)     |
|    -> OceanWaveSurface (Gerstner surface waves + underwater fog)  |
|    -> AUVDashboardController (3 Painter2D graphs, Sonar, HUD)     |
+-------------------------------------------------------------------+
```

---

## 3. Repository Structure

| Path | Role |
| :--- | :--- |
| `sota_auv_generator.py` | Shared Fossen 6-DOF constants, hydrodynamic operators (`M, C, D, g`), seawater CTD formulas, 8-thruster matrix `B_8`, quaternion math, and HDF5/CSV dataset generator. |
| `sota_interactive_backend.py` | Authoritative `20 Hz` UDP server (`AUVSimulationBackend`), UKF/NDO/DO-MPC, Adaptive ILOS guidance, bounded Patrol/Survey & reef avoidance, and `RK4` quaternion integrator. |
| `train_pinn_nndo.py` | Baseline PINN + NNDO training pipeline (`sota_pinn_nndo.onnx`). |
| `train_conditioned_pinn.py` | Physically conditioned Cholesky-SPD / skew-symmetric / dissipative PINN trainer (`sota_pinn_nndo_v2.onnx`). |
| `train_pinn_kaggle.ipynb` | GPU training notebook for multi-epoch cloud training of the conditioned PINN. |
| `sota_pinn_nndo.onnx` / `sota_pinn_nndo_v2.onnx` | Exported ONNX inference graphs (with external weight `.data` files) used by `onnxruntime`. |
| `sota_auv_dataset.h5` / `sota_auv_dataset.csv` | `250,000`-row, `56`-column physics dataset covering 6-DOF dynamics, actuators, and ocean state. |
| `pinn_scalers.pt` | Saved PyTorch normalization statistics associated with baseline training. |
| `animesh vaibhav/decoy/` | Unity `6000.6.3f1` URP `17.6.0` project root (`Assets/`, `Packages/`, `ProjectSettings/`). |
| `tools/validate_v42_pinn_physics.py` | Reproducible validation harness generating `fig01`–`fig05` and `validation_metrics.json`. |
| `tools/unity_live_verify/V42LiveVerify.cs` | Unity `script run` verification harness for live multi-scene automation. |
| `tests/` | Automated `pytest` suite (`64` tests across `test_backend.py`, `test_v39`–`test_v42`). |
| `docs/` | Versioned forensic audits, validation reports, V4.2 guides, visualizations, and archive manifest. |
| `archive/reference_images/` | Preserved design concept and prototype reference images. |

---

## 4. Related V4.2 Documentation Index

- **Physics, Control & Navigation:** [V42_PHYSICS_CONTROL_AND_NAVIGATION_GUIDE.md](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/docs/V42_PHYSICS_CONTROL_AND_NAVIGATION_GUIDE.md)
- **ML, PINN, Datasets & Experiments:** [V42_ML_PINN_DATASETS_AND_EXPERIMENTS.md](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/docs/V42_ML_PINN_DATASETS_AND_EXPERIMENTS.md)
- **Quantitative PINN & Physics Validation:** [V42_PINN_AND_PHYSICS_VALIDATION.md](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/docs/V42_PINN_AND_PHYSICS_VALIDATION.md)
- **Unity Scenes, Environments, UI & Lighting:** [V42_UNITY_SCENES_UI_AND_LIGHTING.md](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/docs/V42_UNITY_SCENES_UI_AND_LIGHTING.md)
- **UDP Protocols, Parameters & Frame Conventions:** [V42_PROTOCOLS_PARAMETERS_AND_CONVENTIONS.md](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/docs/V42_PROTOCOLS_PARAMETERS_AND_CONVENTIONS.md)
- **Setup, Execution & Troubleshooting:** [V42_SETUP_EXECUTION_AND_TROUBLESHOOTING.md](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/docs/V42_SETUP_EXECUTION_AND_TROUBLESHOOTING.md)
- **Forensic Root-Cause Report (V4.2):** [V42_FORENSIC_AUDIT.md](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/docs/V42_FORENSIC_AUDIT.md)
