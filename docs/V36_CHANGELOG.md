# V3.6 Changelog (Rendering Recovery & Audit)

- **Shaders (`LightweightOcean.shader`, `SandySeabedCaustics.shader`)**: Upgraded to `#pragma target 3.5`, URP 17 `FRONT_FACE_SEMANTIC`/`IS_FRONT_VFACE`, `SafeNormalize`, `Fog.hlsl` (`ComputeFogFactor` + `MixFog`), stereo/instancing macros, fast dual-octave `2×2` cellular Voronoi caustics, `_GlobalOceanTime` SRP-Batcher-safe seabed uniform, and explicit URP `Fallback` shaders.
- **Ocean Runtime Safeguard (`OceanWaveSurface.cs`)**: Guarded `ApplyOceanMaterial()` against null/unsupported shaders and wired `_GlobalOceanTime`.
- **Scene Builder (`V33PresentationBuilder.cs`)**: Bound URP particle material (`MarineSnowMat.mat` / `Particles/Unlit`) to `Abyssal_Marine_Snow` in `BuildDeepUnderwaterScene()`.
- **UI & Quality Profiles (`AUVDashboard.uss`, `AUVDashboard.uxml`, `AUVDashboardController.cs`)**: Fixed `-unity-text-align` USS rule and wired runtime `LOW` (default) / `MED` / `HIGH` quality profiles directly to `UniversalRenderPipelineAsset`, `OceanWaveSurface`, and `AUVVisualRig`.
- **Forensic Audit & Documentation**: Created full V3.6 audit, shader register, pipeline audit, material audit, scene inventory, cleanup inventory, performance report, bug tracker, final verification, and next steps docs under `docs/V36_*.md`.
