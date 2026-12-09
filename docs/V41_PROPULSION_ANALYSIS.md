# V4.1 Mass, Propulsion & Thruster Authority Analysis

**File**: [sota_auv_generator.py](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/sota_auv_generator.py)

---

## Physical Parameters Audit
| Parameter | Baseline (V4.0) | Upgraded (V4.1) | Engineering Justification |
| :--- | :---: | :---: | :--- |
| **Dry Mass (`MASS_DRY`)** | `165.0 kg` | **`165.0 kg` (Unchanged)** | Hydrostatic balance (`VOLUME_BASE = 0.161 m^3`, `Z_G = 0.025 m`, `Z_B = -0.015 m`) and inertia `(0.85, 9.20, 9.20)` are physically consistent; mass was NOT inflated. |
| **Main Aft Motor RPM** | `2200 RPM` (`~798 N`) | **`2500 RPM` (`~1031 N`)** | Modest `+13.6%` RPM / `+29%` thrust headroom enables headway against `1.4 m/s` storm cross-currents & vertical depth thrust without breaching structural limits. |
| **Side Fan Unit Thrust** | `35 N` (`140 N` sway) | **`52 N @ 2100 RPM`** (`294 N` sway/heave) | Paired with 4×90° tangential shrouds, eliminates `35 N` shallow-storm lateral saturation while lowering `cond(B9)` from `4.55` to `2.38`. |
| **Degraded `4fan` Fallback** | Supported | Supported (`rank = 4`) | Legacy 4-fan mode remains functional and selectable via `CFG: 4-FAN` UI toggle. |
