# V3.6 Material Repair Report

## Full Assets Material Inventory (`57` `.mat` files)
- **Scanned**: All `57` `.mat` files across `Assets/Materials/`, `Assets/Environment/`, `Assets/AUV_Model/`, `Assets/FloorMat.mat`, and `Assets/Generated/V33_AUV/Materials/`.
- **Shader Resolution**: `57/57` valid (`0` broken shader GUIDs, `0` Built-in Standard/Error shader leaks).
  - `URP/Lit` (`guid: 933532a4fcc9baf4fa0491de14d08ed7`): All hull, cutaway electronics, titanium bulkheads, copper windings, amber bladder (`_Surface = 1`), glass Rho-C dome, Tripo PBR, seafloor rock/grid mats.
  - `URP/Particles/Unlit` (`guid: 0406db5a14f94604a8c57ccfbc9f3b46`): Wake bubbles, fine mist, 4 side-fan bubble streams, marine snow.
  - `Custom/LightweightOcean` (`guid: 202dd51a4eeada449802c692abed7a71`): `CoastalOceanSurface.mat` & runtime Play Mode ocean material.
- **Texture Reference Audit**: `0` missing texture GUIDs (`auv_metallic_smoothness.png`, `turboprop_engine_3d_model_final_normal.PNG`, `HullNormal_1.png`, `SeabedGridTex.asset`, `MarineSnowTex.asset`, `Texture_0..7.asset` all resolve cleanly).
- **Dynamic Runtime Fixes**:
  - `OceanWaveSurface.ApplyOceanMaterial()` now checks `shader == null || !shader.isSupported` before instantiating a runtime ocean material, preserving `OceanSurfaceMat.mat` or falling back cleanly if unsupported.
  - `V33PresentationBuilder.BuildDeepUnderwaterScene()` now binds `MarineSnowMat.mat` (or `URP/Particles/Unlit`) to `Abyssal_Marine_Snow`.
