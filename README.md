# Marine Digital Twin V4.4 (Project Decoy)

Real-time cyber-physical marine engineering digital twin coupling an authoritative `20 Hz` **Fossen 6-DOF + Adaptive ILOS + UKF + NDO + ONNX PINN** Python backend with a **Unity `6000.6.3f1` (`URP 17.6.0`)** 3D visualization, GPU Gerstner ocean shader, full three-biome procedural marine environments, and an Apple-inspired dark frosted glassmorphism engineering dashboard (`1280x720`).

---

## Quick Start

```powershell
# 1. Install dependencies
pip install -r requirements.txt

# 2. Run the full verification suite (75+ tests covering physics, storm idle, and all 3 biomes)
pytest tests/ -v

# 3. Start the 20 Hz backend (Fossen or PINN ONNX v2)
python -u sota_interactive_backend.py --controller pinn
```

Open `animesh vaibhav/decoy` in **Unity `6000.6.3f1`**, load `Assets/Scenes/SampleScene.unity`, and press **Play** (`UDP 5005/5006 LOCKED` turns green in the top bar).

---

## Key V4.2–V4.4 Capabilities

- **Smooth Shallow-Storm Idle Stability:** Calibrated anti-windup NDO, low-pass Schmitt-trigger weathervaning, always rate-limited heading, and $C^0$ continuous transit blending eliminate `10 Hz` NDO ping-pong and one-sided recovery braking walls across any wave/current direction.
- **Populated Multi-Biome Underwater Worlds (`CoastalShowcase`, `SampleScene`, `DeepUnderwater`):**
  - **Shallow Ocean (`11 m`):** Sunlit reef outcrops with obstacle colliders, swaying kelp/broad sea plants/seagrass, branching/dome/fan corals, scallop & spiral shells, and caustics.
  - **Normal Ocean (`75 m`):** Intermediate-depth kelp stands, gorgonian sea fans, mesophotic corals, rock ridges with obstacle colliders, and pelagic glimmer dust.
  - **Deep Ocean (`120 m`):** Hydrothermal chimney spires with obstacle colliders, glowing mineral vents, lophelia corals, sea pens, restored volumetric downward searchlight cone, hull exterior fill light, and **floating blue glimmer dots** (`Abyssal_Glimmer_Dots`).
- **Obstacle-Aware Patrol & Survey Across All 3 Scenes:** Depth-aware obstacle planning routes safely around `COASTAL_ROCKS`, `NORMAL_ROCKS`, and `DEEP_ROCKS` while terminating `Survey` cleanly in `HOLD`.
- **9-Unit Symmetrical Propulsion + Singularity-Free Vertical Sonar-Up (`+90°`):** Aft axial prop + `8` symmetrical `45°` side thrusters + `SO(3)` quaternion high-pitch observer.
- **Conditioned ONNX PINN (`sota_pinn_nndo_v2.onnx`):** Cholesky-SPD mass, exact skew-symmetric Coriolis (`7.3e-15 W`), strictly dissipative damping (`< 0.2 ms`).

---

## Active Documentation Suite (`docs/`)

| Document | Focus |
| :--- | :--- |
| [V4.4 Final Audit Report](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/docs/V44_FINAL_AUDIT_REPORT.md) | Cross-scene matrix & V4.4 verification sign-off |
| [V4.4 Storm Idle Root Cause & Fix](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/docs/V44_STORM_IDLE_FIX_AND_ROOT_CAUSE.md) | Shallow storm stopping diagnosis, symmetric tests & metrics |
| [V4.4 Project Structure & Dependencies](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/docs/V44_PROJECT_STRUCTURE_AND_DEPENDENCIES.md) | Repository map, dependency matrix, archive & `Miscellaneous/` registry |
| [System Architecture & Overview](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/docs/V42_SYSTEM_ARCHITECTURE_AND_OVERVIEW.md) | Closed-loop pipeline and hardware envelope |
| [Physics, Control, Propulsion & Navigation](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/docs/V42_PHYSICS_CONTROL_AND_NAVIGATION_GUIDE.md) | Fossen 6-DOF equations, UKF/NDO, DO-MPC, ILOS & 9-unit propulsion |
| [ML, PINN, Datasets & Experiments](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/docs/V42_ML_PINN_DATASETS_AND_EXPERIMENTS.md) | `250k` HDF5 dataset, `v1` vs `v2` ONNX benchmark, parameter sweeps |
| [Unity Scenes, Environments, UI & Lighting](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/docs/V42_UNITY_SCENES_UI_AND_LIGHTING.md) | 4 scenes, procedural biomes, Bloom/shader fix & UI Toolkit |
| [UDP Protocols, Parameters & Conventions](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/docs/V42_PROTOCOLS_PARAMETERS_AND_CONVENTIONS.md) | NED↔Unity transforms & UDP `5005`/`5006`/`5007` schemas |
| [Setup, Execution & Troubleshooting](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/docs/V42_SETUP_EXECUTION_AND_TROUBLESHOOTING.md) | Local execution & integrated graphics troubleshooting |
