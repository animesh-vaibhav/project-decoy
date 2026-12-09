# V4.0 Intelligent Guidance Architecture

**Files**: [sota_interactive_backend.py](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/sota_interactive_backend.py), [AUVDashboardController.cs](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/animesh%20vaibhav/decoy/Assets/UI/AUVDashboardController.cs)

---

## 1. Adaptive Integral Line-of-Sight (ILOS) + Smooth Path Transitions
- **Transit vs Hover Thresholds**: Small deviations (`< 0.95 m`) enter precision station-keeping (`CAPTURE` / `HOLD`) where symmetric 8-fan lateral/vertical thrusters adjust position cleanly without unnecessary heading spins.
- **Large Deviations (`>= 0.95 m`)**: Computes along-track / cross-track geometry (`alpha_k`, `y_e`), adaptive lookahead distance `delta = clip(0.85 * dist_xy, 2.5, 5.5)`, integral bias `_los_y_int` against cross-currents, and desired ILOS heading `psi_los`.
- **Weathervaning Under High Cross-Current**: If steady cross-force exceeds `40%` of lateral fan authority (`lat_cap = 160 N`), headings align cleanly toward the resultant drift-compensation vector (`weathervaning_active`).

---

## 2. Continuous Patrol & Survey Cornering
Previously, `patrol` and `survey` legs jumped discretely on a fixed sphere switch (`2.2 m`), creating roll spikes (`13.0–13.2°`). V4.0 introduces smooth segment-anticipation switching with bounded turn rate and coordinated surge deceleration, keeping Patrol and Survey tracks smooth (`< 15°` roll under `0.6 m` waves) without falsifying the visible trail (`useRawPose = true`).
