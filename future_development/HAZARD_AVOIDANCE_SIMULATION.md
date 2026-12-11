# Future Research: Moving-Hazard & Avoidance Simulation (`HAZARD_AVOIDANCE_SIMULATION.md`)

> [!NOTE]
> **Status: Future Research Concept Only (Not Implemented).**
> All work in this area is framed strictly as an **educational simulated moving-hazard avoidance scenario** using virtual kinematic test objects and safe-navigation visualizations.

## 1. Description
Investigate reactive 3D evasive maneuvering and acoustic decoy deployment when virtual moving underwater hazards (e.g., simulated dynamic obstacles or incoming acoustic-tracking test spheres) intersect the vehicle's planned corridor.

## 2. Potential Benefit
- Demonstrates real-time reactive replanning, Velocity-Obstacle / Control Barrier Function (CBF) safety filters, and DRFM acoustic spoofing trade-offs under dynamic time-varying constraints.

## 3. Required Components & Dependencies
- **Virtual Hazard State Generator (Python):** Kinematic constant-velocity / proportional-guidance test objects strictly inside the simulation sandbox.
- **Safety Filter (`control/`):** Control Barrier Function (CBF) quadratic program (`scipy.optimize` or closed-form half-space projection) wrapping `compute_do_mpc_command`.
- **Visualization (`frontend/unity`):** Semi-transparent trajectory cones, closest-point-of-approach (CPA) indicators, and safety-bubble gizmos.

## 4. Technical Challenges & Hardware Implications
- Solving nonlinear MPC with moving-obstacle constraints at `20 Hz` on laptop CPU requires keeping horizon $N \le 10$ or using linearized CBF constraints (`< 2 ms` solve time).
- High-speed evasive turns must respect actuator saturation (`1080 N` surge / `294 N` sway-heave) and seabed/surface bounds.

## 5. Suggested Stages
1. **Stage 1:** Add virtual moving-sphere obstacle tracks + CPA distance telemetry.
2. **Stage 2:** Implement 3D Velocity-Obstacle / CBF safety layer with formal invariant tests.
3. **Stage 3:** Couple DRFM phantom echo offset (`delta_tau`, `delta_f`) with virtual tracker response visualization.
