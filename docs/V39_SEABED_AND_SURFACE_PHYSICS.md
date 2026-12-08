# V3.9 Physical Water-Surface Flotation & Solid Seabed Collision Physics

**Branch**: `v3.9-dynamics-stability`  
**Implementation**: `sota_interactive_backend.py::_waterline_submerged_fraction`, `step`, `apply_ui_payload`

---

## 1. Free-Surface Partial-Submergence Buoyancy (`z <= 0.16 m`)
- **Physical Model**: For cylindrical hull radius `HULL_RADIUS_M = 0.16 m`, displaced buoyancy scales linearly with submerged volume fraction `sub_frac = clip((z + 0.16) / 0.32, 0.0, 1.0)`.
- **Hydrodynamic Attenuation Above Waterline**: Surface wave excitation, hydrodynamic drag (`>= 0.08`), and thruster force `tau_eff` (`>= 0.05`) attenuate when the vehicle emerges above water, plus splash vertical heave damping `-320 * (1 - sub_frac) * w`.
- **Observed Result (`L_SURFACE_FLOAT_Z_0`, `manual_heave = -1.0`)**: Vehicle surfaces smoothly and settles floating cleanly at **`z = +0.131 m`** (`max|pitch| = 0.03°`, zero unphysical aerial excursion).

---

## 2. Solid Seabed Normal-Reaction & Sliding Friction (`seabed_depth_m`)
- **Scene Depth Synchronization**: Unity `SimulationSessionManager` transmits each environment's actual seabed depth via `seabed_depth_m` in JSON UDP packets:
  - `CoastalShowcase`: `11.0 m` (seabed contact at `10.83 m`)
  - `SampleScene`: `75.0 m` (contact at `74.83 m`)
  - `DeepUnderwater`: `120.0 m` (contact at `119.83 m`)
  - `EngineeringInspection`: `4.0 m` (dry-dock calibration deck)
- **Contact Solver**: When `current_x[2] >= seabed_depth_m - 0.17 m` (`SEABED_CLEARANCE_M = 0.17 m`):
  1. Clamps depth hard to `z_contact` (`seabed_contact = True`, telemetry flag bit `16`).
  2. Transforms velocity to NED, clamps downward vertical velocity (`v_ned[2] = min(v_ned[2], 0.0)` -> `0.0`), applies skeg sliding friction (`v_ned[0:2] *= 0.65`), and gently levels roll/pitch and rates (`roll, pitch *= 0.90`, `p, q *= 0.75`).
- **Observed Result (`M_SEABED_COLLISION_11M`, target `z = 16.0 m` in `11.0 m` coastal depth)**: Vehicle descends to **`z = 10.830 m`**, settles upright (`rpy = [0, 0, 0]`), and does not penetrate or bounce through the seabed.
