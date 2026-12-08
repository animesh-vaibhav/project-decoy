# V3.7 Material Library & Rig Reconstruction Report

## Audit of All `.mat` Assets (`Assets/`)

- **Total `.mat` scanned (`audit_materials.py`):** `68` (57 pre-existing + 11 created under `Assets/Materials/RenderingV37/`).
- **Broken shader GUIDs:** `0` (`Broken mats: []`).
- **Broken texture GUIDs (`forensic_audit_v36.py`):** `0` (`Broken texture refs in .mat: []`).

## V3.7 Standardized URP Material Library (`Assets/Materials/RenderingV37/`)

Created 11 clean URP 17 materials with deterministic `.meta` GUIDs:

| Category | Asset Path | Shader |
|---|---|---|
| Core | `Assets/Materials/RenderingV37/Core/URP_Hull_Default.mat` | `Universal Render Pipeline/Lit` |
| Core | `Assets/Materials/RenderingV37/Core/URP_Machinery_Metal.mat` | `Universal Render Pipeline/Lit` |
| Core | `Assets/Materials/RenderingV37/Core/URP_SimpleLit_Test.mat` | `Universal Render Pipeline/Simple Lit` |
| Core | `Assets/Materials/RenderingV37/Core/URP_Unlit_Emissive.mat` | `Universal Render Pipeline/Unlit` |
| Ocean | `Assets/Materials/RenderingV37/Ocean/Ocean_V37_Lightweight.mat` | `Custom/LightweightOcean` |
| Ocean | `Assets/Materials/RenderingV37/Ocean/Ocean_URP_TransparentFallback.mat` | `Universal Render Pipeline/Unlit` (Transparent) |
| Environment | `Assets/Materials/RenderingV37/Environment/Seabed_V37_SandCaustics.mat` | `Custom/SandySeabedCaustics` |
| Environment | `Assets/Materials/RenderingV37/Environment/Seabed_URP_Fallback.mat` | `Universal Render Pipeline/Lit` |
| Effects | `Assets/Materials/RenderingV37/Effects/Particles_V37_Bubbles.mat` | `Universal Render Pipeline/Particles/Unlit` (Transparent) |
| Effects | `Assets/Materials/RenderingV37/Effects/Trail_V37_Trajectory.mat` | `Universal Render Pipeline/Unlit` |
| Underwater | `Assets/Materials/RenderingV37/Underwater/Underwater_FogDome_URP.mat` | `Universal Render Pipeline/Unlit` |

## Runtime Emission & Cleanup Fixes (`Assets/Scripts/AUVVisualRig.cs`)

- Replaced direct `.SetColor("_EmissionColor", ...)` mutations on `sharedMaterial` (`Dorsal_Strobe`, `PCB_Status_LED`, and 4 `Intake_Glow_Ring` pods) with a reusable `MaterialPropertyBlock` via `SetRendererEmission()`.
- Original AUV reference asset `Assets/Prefabs/Original/AUV_Original.prefab` remains untouched.
