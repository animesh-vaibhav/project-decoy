# V3.7 Ocean Rendering Architecture & Verification

## Overview

Ocean surface rendering pairs `Assets/Scripts/OceanWaveSurface.cs` with `Assets/Shaders/LightweightOcean.shader` and serialized URP fallback material support (`Assets/Materials/RenderingV37/Ocean/Ocean_URP_TransparentFallback.mat`).

## `LightweightOcean.shader` (SM 2.0 / URP 17)

- **Gerstner Vertex Displacement:** 4 directional Gerstner wave octaves (`EvaluateGerstnerWave`) driven by `_WaveHeight`, `_WavePeriod`, `_WaveDirRad`, and `_SimTime`, computing analytical world-space surface normals (`cross(tz, tx)`).
- **Optical Shading:** Dual-scale capillary micro-ripples, Fresnel sky reflection (`_FresnelPower`), broad + glint Blinn-Phong specular (`_Smoothness`), column depth absorption (`_ShallowColor` to `_DeepColor` relative to `_SeabedY`), loop-free `OrganicOceanCaustics`, crest/shore foam (`_FoamColor`), underwater view transition (`_WorldSpaceCameraPos.y < IN.positionWS.y`), and URP fog (`MixFog`).
- **Transparency & Fallback:** `Blend SrcAlpha OneMinusSrcAlpha`, `ZWrite Off`, `Cull Off`, `Fallback "Universal Render Pipeline/Unlit"`.

## `OceanWaveSurface.cs` Runtime Stability Improvements

- **Default Grid Resolution:** Set `gridResolution = 32` (`LOW` quality tier default = `32×32`) to eliminate double mesh regeneration at startup on iGPU targets.
- **Safe Serialized Material Slots:** Added `public Material oceanSurfaceMaterial;` and `public Material fallbackOceanMaterial;`. Clones a runtime material instance (`ownsMaterialInstance`) rather than modifying disk `.mat` assets or blindly overwriting custom shader assignments.
- **Explicit Memory Lifecycle:** `OnDestroy()` explicitly calls `Destroy(...)` on owned runtime `Material` and `Mesh` instances.
- **Global Time Sync:** Publishes `_GlobalOceanTime` each frame so `Custom/SandySeabedCaustics` remains synchronized with wave motion.
