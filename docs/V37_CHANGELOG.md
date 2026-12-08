# V3.7 Changelog

## Shaders
- **`Assets/Shaders/LightweightOcean.shader`:** Rebuilt for `#pragma target 2.0` URP 17 (`UniversalForward`), loop-free `OrganicOceanCaustics`, world-space underwater camera check (`_WorldSpaceCameraPos.y < IN.positionWS.y`), `#pragma multi_compile_fog`, and `Fallback "Universal Render Pipeline/Unlit"`.
- **`Assets/Shaders/SandySeabedCaustics.shader`:** Rebuilt for `#pragma target 2.0` URP 17 (`UniversalForward`), loop-free `OrganicSandCaustics`, `#pragma multi_compile_fog`, and `Fallback "Universal Render Pipeline/Lit"`.

## Runtime C# Scripts
- **`Assets/Scripts/AUVVisualRig.cs`:** Replaced `sharedMaterial.SetColor("_EmissionColor", ...)` mutations in `Update()` (`Dorsal_Strobe`, `PCB_Status_LED`, `Intake_Glow_Ring` pods) with a reusable `MaterialPropertyBlock` (`SetRendererEmission()`); replaced hardcoded `-75f` DVL/plumb seabed elevation with cached `GetSeabedY()`.
- **`Assets/Scripts/OceanWaveSurface.cs`:** Defaulted `gridResolution = 32`; added serialized `oceanSurfaceMaterial` and `fallbackOceanMaterial`; cloned runtime material instances cleanly with `OnDestroy()` cleanup for owned `Material` and `Mesh`.
- **`Assets/UI/AUVDashboardController.cs`:** Cached initial `UniversalRenderPipelineAsset` settings in `Awake()` and restored them in `OnDestroy()`.

## Editor Tools, Materials & Scenes
- **`Assets/Materials/RenderingV37/{Core,Ocean,Environment,Effects,Underwater}/*.mat`:** Created 11 standardized URP 17 materials with deterministic `.meta` GUIDs.
- **`Assets/Scenes/Diagnostics/URP_Rendering_Diagnostic.unity`:** Created standalone URP diagnostic scene covering URP primitive shaders, Original vs Masterwork AUV comparison, and Ocean + Seabed shaders.
- **`Assets/Editor/V37RenderingReconstructionTool.cs`:** Added `MarineDigitalTwin/V3.7 Reconstruct Rendering & Diagnostics` and `MarineDigitalTwin/V3.7 Audit All Renderers & Shaders`.
- **`Assets/Editor/V33PresentationBuilder.cs`:** Updated `UpgradeSampleSceneLightingAndAuv()` and `BuildCoastalShowcaseScene()` to default `gridResolution = 32` and bind `oceanSurfaceMaterial` + `fallbackOceanMaterial`.

## Documentation
- Added `docs/V37_*.md` audit, architecture, hardware, performance, test, and verification reports.
