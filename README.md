# Marine Digital Twin V4.2 (Project Decoy)

Real-time cyber-physical marine engineering digital twin coupling an authoritative `20 Hz` **Fossen 6-DOF + Adaptive ILOS + UKF + NDO + ONNX PINN** Python backend with a **Unity `6000.6.3f1` (`URP 17.6.0`)** 3D visualization, GPU Gerstner ocean shader, procedural multi-biome marine environments, and an Apple-inspired dark frosted glassmorphism engineering dashboard (`1280x720`).

---

## Quick Start

```powershell
# 1. Install dependencies
pip install -r requirements.txt

# 2. Run the full 64-test verification suite
pytest tests/ -v

# 3. Start the 20 Hz backend (Fossen or PINN ONNX v2)
python -u sota_interactive_backend.py --controller pinn
```

Then open `animesh vaibhav/decoy` in **Unity `6000.6.3f1`**, open `Assets/Scenes/SampleScene.unity`, and press **Play** (`UDP 5005/5006 LOCKED` turns green in the top bar).

---

## Key V4.2 Capabilities

- **9-Unit Symmetrical Propulsion + X-Stern Fins + VBS:** Rear axial ducted propeller (`2500 RPM`), `8` symmetrical `45°`-cant side thrusters (`4` lower + `4` upper bays), variable buoyancy bladder, and control fins.
- **Singularity-Free Vertical Sonar-Up Mode:** Smooth `+90°` pitch maneuvering guarded by quaternion `SO(3)` dynamics and observer switching above `±55°` (zero gimbal-lock torque spikes).
- **Bounded Obstacle-Aware Patrol & Survey:** Route anchor locked once on mode switch; automatically skirts reef obstacles and closes loops within `[-26, +26] m` (`Survey` terminates cleanly in `HOLD`).
- **Conditioned ONNX PINN (`sota_pinn_nndo_v2.onnx`):** Cholesky-SPD mass, exact skew-symmetric Coriolis (`7.3e-15 W` error), and strictly dissipative damping running in `< 0.2 ms` per inference.
- **Procedural GPU-Instanced Underwater Biomes:** Shallow coral reef & seagrass/kelp (`CoastalShowcase`), twilight open sea (`SampleScene`), bioluminescent hydrothermal vents (`DeepUnderwater`), and daytime cutaway inspection bay (`EngineeringInspection`).
- **Apple Spatial Dark Frosted Glassmorphism Dashboard:** Non-occluding `1280x720` HUD (`GUIDANCE | OCEAN | SONAR | VIEW/RIG`), 3 `Painter2D` sparklines, Requested vs. Actual readouts, `F1` Presentation Mode, and `F2` Diagnostic HUD.

---

## Complete Documentation Suite (`docs/`)

| Document | Focus |
| :--- | :--- |
| [System Architecture & Overview](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/docs/V42_SYSTEM_ARCHITECTURE_AND_OVERVIEW.md) | Closed-loop pipeline, directory layout, hardware profile |
| [Physics, Control, Propulsion & Navigation](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/docs/V42_PHYSICS_CONTROL_AND_NAVIGATION_GUIDE.md) | Fossen 6-DOF equations, UKF/NDO, DO-MPC, ILOS, vertical C-infinity control |
| [ML, PINN, Datasets & Experiments](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/docs/V42_ML_PINN_DATASETS_AND_EXPERIMENTS.md) | `250k` HDF5 dataset, `v1` vs `v2` ONNX benchmark, parameter sweeps |
| [PINN & Physics Validation Report](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/docs/V42_PINN_AND_PHYSICS_VALIDATION.md) | Detailed statistical results & `fig01`–`fig05` visualizations |
| [Unity Scenes, Environments, UI & Lighting](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/docs/V42_UNITY_SCENES_UI_AND_LIGHTING.md) | 4 scenes, procedural biome meshes, Bloom/shader fix, UI Toolkit design |
| [UDP Protocols, Parameters & Conventions](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/docs/V42_PROTOCOLS_PARAMETERS_AND_CONVENTIONS.md) | NED↔Unity axes, `5005` JSON + `5006` `42f` + `5007` `14f` schemas |
| [Setup, Execution & Troubleshooting](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/docs/V42_SETUP_EXECUTION_AND_TROUBLESHOOTING.md) | Quickstart, tests, common fixes for integrated graphics laptops |
| [V4.2 Forensic Root-Cause Audit](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/docs/V42_FORENSIC_AUDIT.md) | Baseline reproduction of Patrol runaway, vertical jump, and `±90°` flip |
