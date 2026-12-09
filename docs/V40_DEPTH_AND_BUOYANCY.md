# V4.0 Depth, Surface Flotation & Hydrostatic Buoyancy

**Files**: [sota_auv_generator.py](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/sota_auv_generator.py), [sota_interactive_backend.py](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/sota_interactive_backend.py)

---

## 1. Hydrostatic Restoring & Waterline Immersion
- Neutral saltwater mass/volume calibrated around $\rho = 1025\text{ kg/m}^3$ with VBS bladder capacity `±VBS_MAX_DELTA_VOL` for steady trim compensation.
- Near the water surface (`z < 0.35 m`), submerged buoyancy scales continuously via immersion fraction `sub_frac` so upward vertical thrust cannot levitate the hull out of the ocean like a drone (`min_z >= -0.02 m` enforced dynamically).
- Surface splash roll/pitch damping prevents vertical/angular instability across the air-water boundary.

## 2. Verified Surface Wave Result (`3_SURFACE_FLOAT_WAVES_1_5M`)
- **Before Fix**: Capsized upside down (`max|roll| = 177.6°`, pushed down to `z = 2.28 m`).
- **After V4.0 Fix**: Holds upright (`max|roll| = 3.8°`, `z = 0.30 m`) under `1.5 m` surface waves with sensor noise active.
