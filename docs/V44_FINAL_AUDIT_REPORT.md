# Project Decoy V4.4 — Final Verification, Cross-Scene Audit & Delivery Report

**Development Branch:** `v4.4-physics-biome-lighting-recovery`  
**Preserved Pre-Cleanup Checkpoint:** Git tag `PROJECT_DECOY_PRE_CLEANUP_PRESERVED` (`090a8f2`) & filesystem mirror `backups/PROJECT_DECOY_PRE_CLEANUP_PRESERVED/` (`605` files, `65.54 MB`)  
**Unity Engine:** `6000.6.3f1 (45d8eee7de74)` / URP `17.6.0`  
**Target Laptop:** HP EliteBook 6 G1a (`AMD Ryzen AI 7 350`, `AMD Radeon 860M`, `32 GB RAM`, Windows)

---

## 1. Preservation & Non-Destructive Restructuring Verification

- **`PROJECT_DECOY_PRE_CLEANUP_PRESERVED` verified** prior to any V4.4 edits or moves.
- Dependency scan (`rg`) across Python, Unity C#, `.unity` scenes, `.prefab`, `.mat`, and `tests/` confirmed zero code references before moving:
  - `94` historical pre-V4.2 working reports (`01_`–`27_`, `V35_`–`V41_`) -> `Miscellaneous/historical_docs/` via `git mv`.
  - `12` root concept schematics -> `archive/reference_images/` (completed & verified intact).
  - Live Unity verification script -> `tools/unity_live_verify/V42LiveVerify.cs`.
- All active runtime modules, datasets (`250,000`-row `sota_auv_dataset.*`), ONNX models (`sota_pinn_nndo.onnx`, `sota_pinn_nndo_v2.onnx`), `models/`, `backups/`, and Unity `Assets/**` + `.meta` GUIDs remain intact. See [V44_PROJECT_STRUCTURE_AND_DEPENDENCIES.md](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/docs/V44_PROJECT_STRUCTURE_AND_DEPENDENCIES.md).

---

## 2. Shallow-Ocean Storm Idle Stopping Fix (Summary)

Reproduced and eliminated the three root causes in [sota_interactive_backend.py](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/sota_interactive_backend.py) (detailed in [V44_STORM_IDLE_FIX_AND_ROOT_CAUSE.md](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/docs/V44_STORM_IDLE_FIX_AND_ROOT_CAUSE.md)):

1. Calibrated anti-windup NDO (`diag([1.35, 1.35, 1.40, 1.25, 1.25, 1.25])`, back-calculation anti-windup, `10 Hz` Nyquist suppression) stopped `±90 N` alternating spikes.
2. Filtered Schmitt-trigger weathervaning + universal yaw slew-limiting (`±32–34 deg/s`) ended `13–31` chatter flips and `120°` single-frame heading snaps.
3. $C^0$ continuous transit blending (`[1.25, 2.50] m`), slewed `_u_cruise_filt`, and ILOS overshoot turnaround fix (`along_overshoot > 0.35`) eliminated the `-579 N` abrupt recovery wall and survey overshoot runaway.

- **Measured Jerk Reduction:** Coastal storm preset `22.2 -> 7.8 m/s^3` (`0` flips); Pre-move storm settle `110.7 -> 12.3 m/s^3` (`-88.9%`); Symmetric Right `+90°` vs Left `-90°` peak jerk identically `11.5 m/s^3` (`5` flips each).

---

## 3. Cross-Scene Lighting, Searchlight, Glimmers & Biome Matrix

Verified directly in live Unity `6000.6.3f1` Play Mode (`1280x720`) AND automated `pytest` (`test_v44_matrix.py`):

| Test Category | Shallow Ocean (`CoastalShowcase`, `11 m`) | Normal Ocean (`SampleScene`, `75 m`) | Deep Ocean (`DeepUnderwater`, `120 m`) |
| :--- | :--- | :--- | :--- |
| **Seabed Population** | **Verified** (`biome=285`, `±32 m`, 9 organic clusters + golden fill) | **Verified** (`biome=198`, `±36 m`, 6 pelagic groves + floor fill) | **Verified** (`biome=176`, `±36 m`, 8 chimney vents + spires/talus) |
| **Corals, Shells & Rocks** | Branching, dome & fan corals, scallops, conches, limestone boulders | Gorgonian sea fans, mesophotic dome/branch corals, conches, scallops, ridges | Lophelia branching corals, sponge domes, deep shells/pebbles, basalt talus |
| **Plant Geometry & Mats** | Multi-blade swaying kelp, broad-leaf sea plants, seagrass (`SanitizeNormals`) | Tall temperate kelp stands & broad olive sea plants | Bioluminescent teal sea pens & tubeworm clusters |
| **Searchlight** | **Verified ON** (`68->165` intensity scaled cleanly w/ soft shader shoulder, volumetric cone) | **Verified ON** (downward volumetric cone & seabed spot at cruise depth) | **Restored & Verified ON** (volumetric beam & seabed illumination at `110 m` / `10 m` alt) |
| **Blue Glimmer Dots** | N/A (daylight coastal clarity) | `Normal_Pelagic_Glimmers` (`140` particles around `-62 m`) | **Restored & Verified** (`Abyssal_Glimmer_Dots` `-110 m` + `Abyssal_Glimmer_Canopy` `-88 m`) |
| **Hull Illumination** | **Verified** (`Hull_Exterior_FillLight` `Spot` + balanced `Trilight` ambient) | **Verified** (sculpted carbon weave, titanium rings & side ducts) | **Verified** (crisp illuminated hull & cutaway interior with dark deep ocean bg) |
| **Environmental Lighting** | Turquoise caustics, clamped HDR Bloom (`8.0`), zero white blobs | Mesophotic trilight ambient & low fog scatter | Atmospheric deep navy (`0.016, 0.068, 0.135`), zero washed-out brightening |
| **Patrol** | **Verified Live & Pytest** (`wp=0/6`, `51–58 FPS`, bounded `[-26, +26] m`) | **Verified Live & Pytest** (`wp=0/4`, `67 FPS`, bounded) | **Verified Pytest** (bounded patrol loop at `110 m`) |
| **Survey** | **Verified Pytest** (finite `path_completed` hold, `< 26.5 m` under `20 Hz` heartbeat) | **Verified Pytest** (bounded coverage & completion) | **Verified Pytest** (bounded coverage at `110 m` depth) |
| **Obstacle Navigation** | **5 Reef Colliders** (`SphereCollider`) synced w/ `COASTAL_ROCKS` + entry-leg detour | **4 Shelf Colliders** synced w/ `NORMAL_ROCKS` (`obsCol=4`) | **5 Spire Colliders** synced w/ `DEEP_ROCKS` (`obsCol=5`) |
| **Idle Stability** | **Verified Pytest** (calm `jerk < 0.05`; steady current settles `< 0.65 m`) | **Verified Pytest** (position hold & attitude decoupling) | **Verified Live & Pytest** (`pos=(0.00,-0.02,110.00 m)`, `Err=0.02 m`) |
| **Storm Response** | **Verified Pytest** (`fossen` & `pinn` smooth, `wv_flips <= 2`, symmetric `±90°`) | Covered via wave/current storm matrix | Covered via high-current disturbance suite |
| **Seabed Collision** | `MeshCollider` terrain + Python `z_contact` clamp (`0.17 m`) | `MeshCollider` + terrain clearance `[1.25 m]` | `MeshCollider` + `120 m` seabed clamp |
| **Camera / FPS** | `51–58 FPS` (`1280x720`, `0` console errors) | `60–67 FPS` (`1280x720`, `0` console errors) | `58–67 FPS` (`1280x720`, `0` console errors) |

### Visual Verification Artifacts
- [v44_deep_glimmer_searchlight.png](file:///C:/Users/KIIT/.gemini/antigravity-cli/brain/736f5819-2d42-4bf9-ae15-3f257740e0e0/v44_deep_glimmer_searchlight.png)
- [v44_normal_biome_patrol.png](file:///C:/Users/KIIT/.gemini/antigravity-cli/brain/736f5819-2d42-4bf9-ae15-3f257740e0e0/v44_normal_biome_patrol.png)
- [v44_coastal_biome_patrol.png](file:///C:/Users/KIIT/.gemini/antigravity-cli/brain/736f5819-2d42-4bf9-ae15-3f257740e0e0/v44_coastal_biome_patrol.png)

---

## 4. Final Automated Verification Results (Run After Final Edit)

- **`pytest tests/ -v`** (`test_backend.py`, `test_v39_matrix.py`, `test_v40_matrix.py`, `test_v41_matrix.py`, `test_v42_matrix.py`, `test_v44_matrix.py`):
  **`75 passed in 153.01s (0:02:33)`** — `0` failed, `0` skipped.
- **Unity `script recompile_status` & `console status`:**
  `status: completed`, `failed: false`, `errors: []`, `compilationFailed: false`, `consoleErrors: 0`.
