# Project Decoy — Master Engineering & Research Roadmap

## Status Taxonomy
- **Implemented:** Active and verified in Project Decoy V5.0.
- **Partially implemented:** Core plumbing exists, full capability requires future expansion.
- **Planned:** Clear engineering design ready, not yet implemented.
- **Research required:** Mathematical modeling or algorithm prototyping required before coding.
- **Limited by hardware:** Constrained on target laptop (`AMD Ryzen AI 7 350`, `AMD Radeon 860M` iGPU, `32 GB RAM`, Windows).
- **Not currently feasible:** Impractical on local integrated GPU or outside safe simulation scope.

## Capability Status Matrix

| Capability | Status | Notes & References |
| :--- | :--- | :--- |
| Fossen 6-DOF + quaternion RK4 + 9-unit propulsion | **Implemented** | Active in `backend/decoy_backend/physics/` (`75+` passing tests) |
| UKF + anti-windup NDO + Adaptive ILOS + DO-MPC | **Implemented** | Active in `backend/decoy_backend/estimation/`, `navigation/`, `control/` |
| Conditioned PINN v2 ONNX (`sota_pinn_nndo_v2.onnx`) | **Implemented** | Active `< 0.2 ms` inference with SPD/skew/dissipative guarantees |
| Multi-biome scenes, searchlights, glimmers, glassmorphic UI | **Implemented** | Active in `frontend/unity/Assets/` (`SampleScene`, `CoastalShowcase`, `DeepUnderwater`, `EngineeringInspection`) |
| Static seabed rock obstacle detour planning | **Implemented** | Analytical circle landmarks (`COASTAL_ROCKS`, `NORMAL_ROCKS`, `DEEP_ROCKS`) |
| Yaw fin-coupling Munk physics inside PINN training dataset | **Partially implemented** | Runtime uses residual isolation (`tau_diag_ref`); dataset re-synthesis planned |
| Telemetry replay & deterministic scenario recording | **Planned** | See [RESEARCH_IDEAS.md](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/future_development/RESEARCH_IDEAS.md) |
| Dynamic 3D mesh collision & sonar occlusion | **Planned / Research required** | See [INTERACTIVE_OBSTACLES.md](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/future_development/INTERACTIVE_OBSTACLES.md) |
| Educational moving-hazard avoidance simulation | **Research required** | See [HAZARD_AVOIDANCE_SIMULATION.md](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/future_development/HAZARD_AVOIDANCE_SIMULATION.md) |
| Cooperative multi-agent decoy mesh network | **Planned / Research required** | See [MULTI_AGENT_SYSTEM.md](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/future_development/MULTI_AGENT_SYSTEM.md) |
| Full volumetric ray-marched ocean & real-time CFD | **Limited by hardware / Not currently feasible** | Exceeds Radeon 860M integrated GPU memory & frame budget at `60 FPS` |
