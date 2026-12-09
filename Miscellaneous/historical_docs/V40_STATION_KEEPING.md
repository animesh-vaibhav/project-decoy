# V4.0 Shallow vs Deep-Water Station Keeping

**Files**: [sota_interactive_backend.py](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/sota_interactive_backend.py), [sota_auv_generator.py](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/sota_auv_generator.py)

---

## 1. Deep-Water Station Keeping (`50 m` SampleScene)
- Orbital wave particle velocity decays exponentially with depth ($e^{-k z}$), leaving steady currents as primary load (`NDO` estimates steady drift within `~0.19 m`).
- Calm default hover (`reproduce_v40_baseline.py` & `CoastalShowcase` live run): `0.04–0.20 m` steady error (`mission_state = HOLD`).

## 2. Shallow Coastal Station Keeping (`11 m` Seabed, `z = 4.5 m` Target)
- Pre-fix baseline suffered `75.0°` wave roll (`6_SHALLOW_WAYPOINT_NOISY`) and `82.4°` storm capsize (`5_STORM_SHALLOW_COASTAL_11M`) due to the `m_roll` lever bug (`LENGTH = 2.5 m`).
- Post-fix shallow coastal performance (`4.5 m` depth, `1.4 m` wave + current, `6_SHALLOW_WAYPOINT`):
  - Settled `err = 0.08 m`, `max|roll| = 4.5°`.
- Shallow coastal severe storm (`11 m` seabed, `3.0 m` wave, `-1.05 / +0.70 m/s` current): stays upright (`max|roll| = 18.6°`), avoids seabed tunneling (`>= 11.0 - 0.17 m`), and recovers upon storm abatement.
