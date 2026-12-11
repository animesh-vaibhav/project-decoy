# Fossen 6-DOF Hydrodynamic Model (`backend/models/fossen/`)

## 1. Purpose
This model implements the full nonlinear 6-degree-of-freedom (6-DOF) rigid-body and hydrodynamic equations of motion for Project Decoy's autonomous underwater decoy vehicle, following Thor I. Fossen's marine craft formulation (*Handbook of Marine Craft Hydrodynamics and Motion Control*).

## 2. Why It Is Used
- Serves as the **authoritative physical plant** driving the 20 Hz closed-loop digital twin (`AUVSimulationBackend.step`).
- Provides the analytical reference wrench $\boldsymbol{\tau}_{\text{fossen}}$ for the DO-MPC controller, UKF sigma-point propagation, Nonlinear Disturbance Observer (NDO), and synthetic dataset synthesis.
- Guarantees physically consistent inertia, Coriolis energy conservation ($\boldsymbol{\nu}^\top \mathbf{C}(\boldsymbol{\nu})\boldsymbol{\nu} = 0$), hydrodynamic drag, metacentric righting stability, and variable buoyancy behavior even when neural inference is disabled.

## 3. The Six Degrees of Freedom
| Axis | Name | Body Linear/Angular Velocity | Inertial Position / Euler Attitude | Generalized Force / Moment |
| :--- | :--- | :--- | :--- | :--- |
| 1 | **Surge** | $u$ (m/s) | $x$ / North (m) | $X$ (N) |
| 2 | **Sway** | $v$ (m/s) | $y$ / East (m) | $Y$ (N) |
| 3 | **Heave** | $w$ (m/s) | $z$ / Down depth (m) | $Z$ (N) |
| 4 | **Roll** | $p$ (rad/s) | $\phi$ (rad) | $K$ (N·m) |
| 5 | **Pitch** | $q$ (rad/s) | $\theta$ (rad) | $M$ (N·m) |
| 6 | **Yaw** | $r$ (rad/s) | $\psi$ (rad) | $N$ (N·m) |

## 4. State Representation
The 12-DOF continuous state vector is $\mathbf{x} = [\boldsymbol{\eta}^\top, \boldsymbol{\nu}^\top]^\top \in \mathbb{R}^{12}$:
- $\boldsymbol{\eta} = [x, y, z, \phi, \theta, \psi]^\top$ in North-East-Down (NED) earth-fixed coordinates.
- $\boldsymbol{\nu} = [u, v, w, p, q, r]^\top$ in the body-fixed frame.
- During closed-loop simulation (`AUVSimulationBackend`), attitude kinematics are integrated with a unit quaternion $\mathbf{q}_{bn} = [w, x, y, z]^\top \in SO(3)$ to eliminate gimbal lock at $\theta = \pm 90^\circ$ (`vertical_sonar_mode`).

## 5. Input Variables
- **Actuator wrench / commands:** Desired 6-DOF wrench $\boldsymbol{\tau}_{\text{des}} \in \mathbb{R}^6$ mapped to `[aft_rpm, lat_thrust, fin1..4]` + 8 symmetrical side ducted fans (`B_EIGHT_THRUSTERS`), or raw 6-channel actuator vector `control`.
- **VBS bladder volume:** $\Delta V_{\text{vbs}} \in [-0.005, +0.005]\text{ m}^3$.
- **Environmental column & forcing:** Temperature $T$ (°C), salinity $S$ (PSU), derived density $\rho(T, S, z)$ (kg/m³), dynamic viscosity $\mu(T, S)$ (Pa·s), ocean current $\mathbf{v}_c \in \mathbb{R}^3$ (NED m/s), Airy wave parameters $(H, T_{\text{wave}}, \theta_{\text{wave}})$, and external disturbance wrench $\boldsymbol{\tau}_{\text{dist}} \in \mathbb{R}^6$.

## 6. Output Variables
- Derivative vector $\dot{\mathbf{x}} = [\dot{\boldsymbol{\eta}}^\top, \dot{\boldsymbol{\nu}}^\top]^\top$ (or $(\dot{\mathbf{p}}, \dot{\mathbf{q}}_{bn}, \dot{\boldsymbol{\nu}})$ in quaternion mode).
- Updated state $\mathbf{x}_{k+1}$ after fixed-step RK4 integration ($\Delta t = 0.05\text{ s}$).
- Component wrenches: $\mathbf{M}(\rho)$, $\mathbf{C}(\boldsymbol{\nu}, \boldsymbol{\nu}_r, \rho)$, $-\mathbf{D}(\boldsymbol{\nu}_r, \rho, \mu)\boldsymbol{\nu}_r$, $\mathbf{g}(\boldsymbol{\eta})$, $\boldsymbol{\tau}_{\text{act}}$, and $\boldsymbol{\tau}_{\text{wave}}$.

## 7. Physical Units
All internal backend calculations strictly use **SI units**: meters (`m`), seconds (`s`), kilograms (`kg`), radians (`rad`), Newtons (`N`), Newton-meters (`N·m`), Pascal-seconds (`Pa·s`), degrees Celsius (`°C`), and Practical Salinity Units (`PSU`).

## 8. Coordinate Conventions
- **World Frame (NED):** $+X$ North, $+Y$ East, $+Z$ Down (positive underwater depth).
- **Body Frame (FRD):** $+X$ Forward (bow), $+Y$ Starboard, $+Z$ Down (keel).
- **Euler Sequence:** Intrinsic $Z$-$Y$-$X$ ($\psi \rightarrow \theta \rightarrow \phi$).
- **Unity Mapping (Frontend):** $\mathbf{p}_{\text{Unity}} = [E, -D, N] = [y_{\text{NED}}, -z_{\text{NED}}, x_{\text{NED}}]$.

## 9. Governing Equations
1. **Kinematics:**
   $$\dot{\boldsymbol{\eta}} = \mathbf{J}(\boldsymbol{\eta})\boldsymbol{\nu}, \qquad \dot{\mathbf{q}}_{bn} = \frac{1}{2}\mathbf{q}_{bn} \otimes [0, p, q, r]^\top$$
2. **Rigid-Body + Hydrodynamic Kinetics:**
   $$\mathbf{M}(\rho)\dot{\boldsymbol{\nu}} + \mathbf{C}_{\text{RB}}(\boldsymbol{\nu})\boldsymbol{\nu} + \mathbf{C}_{\text{A}}(\boldsymbol{\nu}_r, \rho)\boldsymbol{\nu}_r + \mathbf{D}(\boldsymbol{\nu}_r, \rho, \mu)\boldsymbol{\nu}_r + \mathbf{g}(\boldsymbol{\eta}) = \boldsymbol{\tau}_{\text{act}} + \boldsymbol{\tau}_{\text{dist}} + \boldsymbol{\tau}_{\text{wave}}$$
3. **Total Mass Matrix:**
   $$\mathbf{M}(\rho) = \mathbf{M}_{\text{RB}} + \frac{\rho}{\rho_0}\mathbf{M}_A, \quad \mathbf{M}_{\text{RB}} = \begin{bmatrix} m\mathbf{I}_3 & -m\mathbf{S}(\mathbf{r}_g) \\ m\mathbf{S}(\mathbf{r}_g) & \mathbf{I}_b \end{bmatrix}, \quad \mathbf{r}_g = [0, 0, Z_G]^\top$$
4. **Skew-Symmetric Coriolis:** Constructed directly from generalized linear/angular momentum $(\mathbf{p}, \boldsymbol{\pi})$ so $\boldsymbol{\nu}^\top \mathbf{C}(\boldsymbol{\nu})\boldsymbol{\nu} \equiv 0$.
5. **Damping + Tail Weathervane Stabilization:**
   $$\mathbf{f}_{\text{damp}}(\boldsymbol{\nu}_r) = -\left(\frac{\mu}{\mu_0}\mathbf{D}_{\text{lin}} + \frac{\rho}{\rho_0}\mathbf{D}_{\text{quad}}|\boldsymbol{\nu}_r|\right)\boldsymbol{\nu}_r + \mathbf{f}_{\text{fin-weathervane}}(u_r, v_r, w_r, p_r, q_r, r_r)$$
6. **Hydrostatic Restoring Force:** Weight $W = mg$ at $\mathbf{r}_g = [0, 0, Z_G]$ vs. buoyancy $B = \rho g (V_0 + \Delta V_{\text{vbs}})$ at $\mathbf{r}_b = [0, 0, Z_B]$.

## 10. Main Assumptions
- Rigid cylindrical hull ($L = 2.5\text{ m}$, $D = 0.32\text{ m}$) with port-starboard symmetry ($I_{xy}=I_{xz}=I_{yz}=0$) and diagonal added mass.
- Deep-water linear Airy wave kinematics exponentially attenuated by $e^{-kz}$ and scaled by waterline submergence fraction at the free surface.
- Quasi-steady thruster and fin hydrodynamic models with exponential crossflow decay for the tunnel thruster and side fans.
- Rigid seabed contact modeled as normal velocity arrest + sliding horizontal friction (`0.65`) + attitude damping (`0.90`/`0.75`) at $z_{\text{contact}} = D_{\text{seabed}}(N, E) - 0.17\text{ m}$.

## 11. Parameter Definitions
See [PARAMETERS.md](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/backend/models/fossen/PARAMETERS.md) for the complete parameter inventory.

## 12. Numerical Integration
- Fixed step $\Delta t = 0.05\text{ s}$ ($20\text{ Hz}$).
- Classical 4th-order Runge-Kutta (`rk4_step` for offline Euler dataset generation; quaternion-Euler RK4 in `AUVSimulationBackend.step`) with unit-quaternion renormalization after every step.

## 13. Connection to the Backend
- Single implementation lives in [fossen_dynamics.py](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/backend/decoy_backend/physics/fossen_dynamics.py), [propulsion.py](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/backend/decoy_backend/physics/propulsion.py), and [math_utils.py](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/backend/decoy_backend/physics/math_utils.py).
- Consumed by `AUVSimulationBackend`, `UKFStateEstimator` (25-sigma-point vectorized midpoint predictor), `NonlinearDisturbanceObserver`, `DoMpcController`, and `dataset_generator.py`.

## 14. How to Run Tests & Validation
```powershell
pytest tests/ -v
python backend/models/fossen/validation/generate_plots.py
```

## 15. Limitations
- Unmodeled vortex shedding, cavitation, and multibody tether dynamics.
- Open-loop `rk4_step` clamps Euler pitch at $\pm 85^\circ$ (whereas closed-loop `AUVSimulationBackend` uses quaternions through $\pm 90^\circ$).
- Seabed obstacle collision avoidance relies on analytical circular landmark coordinates (`COASTAL_ROCKS`, `NORMAL_ROCKS`, `DEEP_ROCKS`) rather than dynamic 3D mesh raycasting.

## 16. Validation Results (`2026-12-11`, [fossen_validation_results.json](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/backend/models/fossen/validation/results/fossen_validation_results.json))

| Metric | Measured Value | Notes |
| :--- | :--- | :--- |
| **Accuracy / Precision / Recall / F1** | `N/A` | Continuous physical dynamical model, not a discrete classifier |
| **Closed-Loop Terminal Error** | `0.2125 m` | Target `[14, -10, 40] m` under current + waves + `[18, -12] N` disturbance |
| **Settling Time (`<= 0.75 m`)** | `11.6 s` | Transit + capture + hold |
| **Climb Step Overshoot (`50 -> 14 m`)** | `0.0 m` | $C^\infty$ smooth vertical capture (`terminal err = 0.4414 m` at `30 s`) |
| **Calm Equilibrium Residual** | `3e-6 m` pos, `0.0 m/s` vel | `200`-step calm hover |
| **Coriolis Energy Conservation** | $\le 9.24 \times 10^{-13}\text{ W}$ | `200` random 6-DOF states |
| **RK4 `0.05 s` vs `0.005 s` Pos MAE / RMSE** | `1.05e-7 m` / `1.83e-7 m` | `10 s` open-loop trajectory |
| **Shallow Storm `5x5` Grid Mean / Max Error** | `0.2566 m` / `0.4863 m` | `11 m` seabed, current `0..1.35 m/s` × wave `0..3.2 m`, max roll `12.15°` |
| **Seabed `4x5` Min Clearance** | `1.2365 m` | Zero grounding across `5.5..75 m` seabeds |
| **LHS `N=20` Stress Mean / Max Error** | `0.2506 m` / `0.2681 m` | Joint `T, S, current, wave, seabed` extremes |

Reproducible figures (`fig01..fig08`) are stored in `validation/figures/`:
- `fig01_fossen_3d_trajectory_and_states.png` — 3D path, NED position, body velocities, and Euler angles
- `fig02_fossen_forces_moments_and_disturbances.png` — Commanded wrenches, NDO tracking, and body rates
- `fig03_fossen_step_response_and_sonar_up.png` — Vertical climb step, `+90°` `SO(3)` zenith pitch, Coriolis work
- `fig04_fossen_parameter_interactions_and_sweeps.png` — Shallow storm heatmap, seabed clearance, LHS scatter, drag vs temperature
- `fig05_fossen_integrator_and_residuals.png` — RK4 `0.05 s`/`0.025 s` vs `0.005 s` deviation and error box plots
- `fig06_fossen_tracking_and_stability.png` — Desired vs actual patrol tracking, closed-loop residuals, error distributions, phase stability
- `fig07_fossen_current_wave_and_damping.png` — Calm/current/wave/storm comparison & linear/quadratic drag decomposition
- `fig08_fossen_correlation_and_interactions.png` — LHS correlation matrix, salinity×temperature buoyancy contour, error box plots

- Figures: `fig01_fossen_3d_trajectory_and_states.png` through `fig05_fossen_integrator_and_residuals.png` in [validation/figures/](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/backend/models/fossen/validation/figures/fig01_fossen_3d_trajectory_and_states.png).
