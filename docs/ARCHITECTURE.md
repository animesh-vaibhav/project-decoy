# Project Decoy V5.0 — System Architecture (`docs/ARCHITECTURE.md`)

## 1. Two-System Separation
Project Decoy separates cyber-physical simulation responsibilities across two independent runtimes communicating over localhost UDP:

1. **Backend (`backend/decoy_backend/`):** Authoritative `20 Hz` (`dt = 0.05 s`) Python simulation executing Fossen 6-DOF quaternion-RK4 dynamics, 9-unit propulsion allocation, 12-DOF UKF + `SO(3)` high-pitch estimation, anti-windup NDO, Adaptive ILOS navigation, DO-MPC control, DRFM acoustic spoofing, and CPU ONNX PINN inference.
2. **Frontend (`frontend/unity/`):** Unity `6000.6.3f1` (`URP 17.6.0`) 3D simulation client rendering the 6-zone cutaway AUV, Gerstner ocean surface, three procedural underwater biomes, lighting/glimmer effects, engineering overlay vectors, and frosted glassmorphic UI Toolkit dashboard at `60+ FPS`.

## 2. Closed-Loop 20 Hz Execution Flow
```text
Unity UI / Pilot Input (JSON -> UDP 5005)
   │
   ▼
drain_latest_ui_packets()  ──>  AUVSimulationBackend.apply_ui_payload()
   │                            (preserves discrete reset_sim & init_z events)
   ▼
AUVSimulationBackend.step()
   ├── 1. Sample 12-DOF noisy measurements (sensors/acoustic_drfm.py)
   ├── 2. Estimate state via 25-sigma UKF or SO(3) high-pitch observer (estimation/ukf_observer.py)
   ├── 3. Update anti-windup NDO tau_d_hat (estimation/disturbance_observer.py)
   ├── 4. Plan waypoints/detours & compute DO-MPC + optional PINN residual (navigation/, control/, ml_inference/)
   ├── 5. Allocate wrench across aft prop, tunnel thruster, 8 side fans & 4 X-fins (physics/propulsion.py)
   ├── 6. Integrate 6-DOF quaternion-Euler RK4 plant + Airy waves + CTD properties (physics/fossen_dynamics.py)
   └── 7. Enforce terrain-aware seabed contact & free-surface waterline flags
   │
   ├──> UDP 5006: 42 floats (168 bytes) primary telemetry  ──> AUV_Telemetry_Client.cs
   └──> UDP 5007: 14 floats (56 bytes) extended guidance    ──> 60 Hz Unity interpolation & visual rig
```

## 3. Coordinate Transformation (NED ↔ Unity)
- **Python Backend (NED):** $+X$ North, $+Y$ East, $+Z$ Down (positive depth underwater).
- **Unity Frontend (Left-Handed Y-Up):** $+X$ East, $+Y$ Up, $+Z$ North.
- **Position Mapping:** $\mathbf{p}_{\text{Unity}} = [y_{\text{NED}}, -z_{\text{NED}}, x_{\text{NED}}]$.
- Detailed protocol field offsets and bitmask flags are documented in [V42_PROTOCOLS_PARAMETERS_AND_CONVENTIONS.md](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/docs/communication/V42_PROTOCOLS_PARAMETERS_AND_CONVENTIONS.md).
