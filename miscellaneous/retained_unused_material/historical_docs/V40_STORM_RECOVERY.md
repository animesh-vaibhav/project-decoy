# V4.0 Storm Escalation & Recovery Analysis

**Files**: [sota_interactive_backend.py](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/sota_interactive_backend.py), [tests/test_v40_matrix.py](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/tests/test_v40_matrix.py)

---

## 1. Operating Envelope & Recovery Behavior
- **Deep Storm (`50 m`, `H = 3.0 m`, `curr = [-1.05, +0.70] m/s`, `benchmark_ml_v40.py`)**:
  - `Fossen + NDO/UKF`: `0.16 m` tail error, `max|rpy| = 0.8°`, `step = 5.43 ms`.
  - `Fossen + NDO/PINN`: `0.16 m` tail error, `max|rpy| = 0.6°`, `step = 5.87 ms`.
- **Shallow Storm (`4.5 m`, `H = 3.0 m`, `curr = [-1.05, +0.70] m/s`)**:
  - Upright throughout storm (`max|roll| = 18.6°` vs `82.4°` pre-fix capsize).
- **Storm-to-Calm Recovery (`test_v40_storm_escalation_and_recovery`)**:
  - Within `200` steps (`10 s`) after reducing storm back to calm (`0.2 m` swell), settles within `< 0.35 m` of origin and `< 4.0°` pitch/roll without overshoot or circling.
- **Transparency**: When environmental force saturates lateral actuators (`sat >= 0.99`), `envelope_exceeded` flag triggers `EXCEEDED` pill warning on HUD instead of masking actuator saturation.
