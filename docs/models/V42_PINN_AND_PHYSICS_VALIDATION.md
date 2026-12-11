# V4.2 Stage 3 — PINN, Fossen Physics & Parameter-Interaction Validation

**Validation Tool**: `tools/validate_v42_pinn_physics.py`  
**Metrics Artifact**: `docs/visualizations/v42/validation_metrics.json`  
**Figures Directory**: `docs/visualizations/v42/fig01..fig05`

---

## 1. System Parameter Inventory

- **12-DOF State Vector (`state_x`)**: NED Position `[x, y, z]` (m), Euler `[phi, theta, psi]` (rad; synchronized with unit quaternion `q_bn = [w, x, y, z]`), Body Velocity `[u, v, w]` (m/s), Body Rates `[p, q, r]` (rad/s).
- **Rigid Body & Hydrodynamics (`sota_auv_generator.py`)**: `MASS_DRY = 165.0 kg`, `VOLUME_BASE = 0.161 m^3`, `Z_G = 0.025 m`, `Z_B = -0.015 m`, `I = [0.85, 9.20, 9.20] kg*m^2`, Added Mass `[12, 85, 85, 0.15, 6.5, 6.5]`, `D_LIN = [12, 35, 35, 0.4, 4.5, 4.5]`, `D_QUAD = [28, 130, 130, 1.2, 18, 18]`.
- **Propulsion & VBS**: `MAX_AFT_RPM = 2500.0` (`~1031 N`), `8` side ducted fans at `4x90°x2` symmetry (`SIDE_FAN_PER_UNIT_MAX = 52.0 N @ 2100 RPM`, `294.2 N` Sway/Heave, `cond(B9) = 2.38`, `rank = 6`), `VBS_MAX_DELTA_VOL = 0.005 m^3`, `VBS_PUMP_RATE = 0.0005 m^3/s`, `MAX_FIN_ANGLE = 25 deg`.
- **Environment & Observer (`env_params[5]`)**: `[T (0..35 C), S (28..42 PSU), rho (kg/m^3), sound_c (m/s), vbs_vol (m^3)]`, Current `[vx, vy]`, Airy Waves `(H, T, dir)`, UKF (`dt=0.05 s`, `Q_std` calibrated to `[12mm, 12mm, 5mm, ..., 15mm/s, 15mm/s, 4mm/s]`), NDO (`L = diag(...)`), Bathymetry (`flat`, `sloping`, `uneven`, coastal reef bounds `+-26 m`).

---

## 2. Dataset & ML Model Audit (`sota_auv_dataset.h5`, N = 250,000 Rows)

Evaluated `sota_pinn_nndo.onnx` (v1) and `sota_pinn_nndo_v2.onnx` (v2) across `2,000` held-out strided dataset samples against analytical Fossen `C(nu)nu + D(nu)nu`:

| Metric | PINN v1 (`sota_pinn_nndo.onnx`) | PINN v2 (`sota_pinn_nndo_v2.onnx`) | Engineering Interpretation |
|---|---:|---:|---|
| Surge Force $R^2$ | `0.99984` | `0.99982` | Near-exact surge inertia/drag parity |
| Surge / Sway / Heave / Roll RMSE | `2.96 / 4.97 / 2.59 N / 3.21 Nm` | **`3.16 / 3.49 / 1.51 N / 2.06 Nm`** | v2 reduces Sway (-30%), Heave (-42%), Roll (-36%) error |
| Skew-Symmetry $|\nu^T C(\nu)\nu|$ | `0.2512 W` | **`7.32e-15 W`** | v2 strictly energy-conserving to IEEE float64 zero |
| Dissipativity $\nu^T D(\nu)\nu < 0$ | `0` violations | `0` violations | Strictly passive damping in both models |
| Yaw Torque $R^2$ vs Full Fossen | `-0.2035` (`104.26 Nm`) | `-0.2033` (`104.25 Nm`) | Dataset/NN outputs omit off-diagonal fin weathervane `95*u*v` (`tau_diag_ref` baseline isolates & preserves analytical tail weathervane!) |
| Mean ONNX Inference Time (CPU) | `0.103 ms` | `0.155 ms` | Well under `50 ms` `20 Hz` loop budget |

---

## 3. Closed-Loop Parameter-Interaction Campaign

1. **Shallow-Sea Storm Grid (`5 x 5` Current `[0..1.35 m/s]` x Wave `[0..3.2 m]` at `11.0 m` depth)**:
   - Mean end position error across all `25` shallow storm combinations: **`0.267 m`** (max **`1.369 m`** at `H=3.2 m`, max roll **`22.26° < 30°`**, zero capsize or seabed scraping).
2. **Depth x Vertical Target Matrix (`4 x 5 = 20` combinations, Seabed `5.5..75 m` x Target `2..80 m`)**:
   - Minimum seabed clearance across every requested depth: **`1.240 m > 0`** (even requesting `80 m` in `5.5 m` seabed clamps smoothly without bottom contact).
3. **Latin Hypercube Sampling (`N = 20` joint variations across `T=[2..32 C], S=[29..41 PSU], Current=[0..1.25 m/s], Wave=[0..2.8 m], Seabed=[12..95 m]`, alternating Fossen/PINN)**:
   - Max position error: **`0.205 m`**, Mean position error: **`0.185 m`**.
4. **CPU End-to-End Step Timing (`N = 250`, Ryzen AI 7 350)**:
   - `Fossen + UKF/NDO`: mean **`4.172 ms`**, p95 **`5.888 ms`**
   - `PINN v2 + UKF/NDO`: mean **`4.608 ms`**, p95 **`6.408 ms`** (`12.8%` of `50 ms` `20 Hz` real-time deadline).

---

## 4. Analytical Figures Catalogue (`docs/visualizations/v42/`)
- `fig01_dataset_and_correlations.png`: Velocity, CTD density, and disturbance histograms plus 10x10 Pearson correlation matrix over `10,000` strided dataset samples.
- `fig02_pinn_v1_v2_parity_and_residuals.png`: Surge & Yaw parity scatter, error histogram, and speed-residual scatter comparing ONNX v1 vs v2 against analytical Fossen.
- `fig03_parameter_interaction_heatmaps.png`: Shallow Current x Wave error heatmap, Seabed x Target clearance matrix, and LHS `N=20` multi-parameter error scatter.
- `fig04_step_responses_and_ablations.png`: Restored V4.2 $C^\infty$ climb `50->14 m`, Vertical Sonar-Up `+90°` Fossen vs PINN lockstep trace, and bounded obstacle-aware Patrol route under 20 Hz UDP echo.
- `fig05_ood_and_cpu_performance.png`: Pitch OOD sweep `[0°..90°]` showing V4.2 OOD gating and Fossen vs PINN step-latency distributions vs the `50 ms` budget.
