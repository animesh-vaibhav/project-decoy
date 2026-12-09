# V3.6 Forensic Rendering Audit

## Executive Summary
- **Reported Symptom**: Rendering failed to load properly and turned pink/magenta when entering Play Mode ("when simulated").
- **Active Rendering Pipeline**: Universal Render Pipeline (`com.unity.render-pipelines.universal` `17.6.0`, Unity `6000.6.3f1`).
- **Scope Classification**: Water surface shader (`Custom/LightweightOcean`) & shallow seabed shader (`Custom/SandySeabedCaustics`) + unmaterialized DeepUnderwater particle system (`Abyssal_Marine_Snow`). All `57` `.mat` assets in `Assets/` and all scene/prefab meshes/textures resolved to valid GUIDs (`0` missing textures, `0` Built-in `Default-Material`/`Default-Particle` leaks).

## Confirmed Root Causes
1. **Runtime Pink Ocean Surface Overwrite ([OceanWaveSurface.cs](../animesh%20vaibhav/decoy/Assets/Scripts/OceanWaveSurface.cs) + [LightweightOcean.shader](../animesh%20vaibhav/decoy/Assets/Shaders/LightweightOcean.shader))**:
   - In Edit Mode, `SampleScene.unity` rendered `Ocean` using `Assets/Environment/OceanSurfaceMat.mat` (`Universal Render Pipeline/Lit`, valid).
   - On entering Play Mode, `OceanWaveSurface.Start()` replaced the material with `new Material(Shader.Find("Custom/LightweightOcean"))` without checking `shader.isSupported`.
   - After Stage 4 edits, `LightweightOcean.shader` used `#pragma target 3.0` while evaluating unrolled `3×3` Voronoi cellular loops twice per pixel (`18` Voronoi cell evaluations + `36` `sin` calls), raw `half facing : VFACE` instead of URP 17 `FRONT_FACE_TYPE` / `FRONT_FACE_SEMANTIC` + `IS_FRONT_VFACE`, unguarded `normalize(mainLight.direction)` (risking NaN glow under HDR Bloom), and had no `Fallback` shader.
2. **Seabed Caustics SRP Batcher & Target Issues ([SandySeabedCaustics.shader](../animesh%20vaibhav/decoy/Assets/Shaders/SandySeabedCaustics.shader))**:
   - Used `#pragma target 3.0` with `[unroll]` 3×3 Voronoi loops, unguarded `normalize(mainLight.direction)`, `_SimTime` inside `UnityPerMaterial` (shadowing `Shader.SetGlobalFloat("_SimTime", ...)` under URP SRP Batcher), and lacked a `Fallback`.
3. **Unmaterialized DeepUnderwater Particle System ([V33PresentationBuilder.cs](../animesh%20vaibhav/decoy/Assets/Editor/V33PresentationBuilder.cs))**:
   - `BuildDeepUnderwaterScene()` added a `ParticleSystem` (`Abyssal_Marine_Snow`) without assigning a URP Particles material, which defaults to Built-in `Default-Particle` (pink quads in URP).

## Verification Status Tagging
- **Confirmed**: Root causes via file/shader/GUID/Git diff inspection against `v3.4-current-presentation` & `0d6317c`.
- **Fixed**: Shaders, `OceanWaveSurface.cs`, `V33PresentationBuilder.cs`, `AUVDashboard.uss`, `AUVDashboardController.cs`.
- **Partially Verified**: C# compilation (`0` errors via Unity `6000.6.3f1` Roslyn `csc.dll`), material/GUID integrity (`57` `.mat` files, `0` broken), UI/JSON contracts.
- **Not Tested**: Live Unity Editor Game View visual verification, live Play Mode screenshots, and Unity Profiler GPU frame timing (`unity.exe` CLI and loopback localhost ports blocked in execution sandbox).
