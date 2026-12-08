# V3.7 Forensic Root-Cause Report — Rendering Reconstruction

**Project:** Marine Digital Twin (`animesh vaibhav/decoy`)  
**Unity / Pipeline:** `6000.6.3f1` / URP `17.6.0` (`AMD Radeon (TM) 860M Graphics`, DX11)  

## Observed Primary Root Cause (`animesh vaibhav/decoy/Logs/Editor.log`)

Live inspection of `animesh vaibhav/decoy/Logs/Editor.log` (lines `396`, `1047`, `1195`) and `Editor-prev.log` (line `393`) revealed the exact DX11 compiler failure responsible for pink/magenta rendering across all `Universal Render Pipeline/Lit` objects:

```text
Shader error in 'Universal Render Pipeline/Lit': Compilation failed (other error) 'out of memory during compilation
' at line 113 (on dx11)
Compiling Subshader: 0, Pass: ForwardLit, Fragment program with FOG_EXP2 REFLECTION_PROBE_ROTATION _ADDITIONAL_LIGHT_SHADOWS _CLUSTER_LIGHT_LOOP _LIGHT_LAYERS _MAIN_LIGHT_SHADOWS_CASCADE _REFLECTION_PROBE_ATLAS _REFLECTION_PROBE_BLENDING _REFLECTION_PROBE_BOX_PROJECTION _SCREEN_SPACE_OCCLUSION _SHADOWS_SOFT
```

### Why It Failed
1. **`PC_Renderer.asset` + `PC_RPAsset.asset` Keyword Explosion on DX11:** `PC_Renderer.asset` ran **Forward+ (`m_RenderingMode: 2`)** (`_CLUSTER_LIGHT_LOOP`) with **Screen Space Ambient Occlusion** (`_SCREEN_SPACE_OCCLUSION`), alongside `PC_RPAsset.asset` `_ADDITIONAL_LIGHT_SHADOWS`, `_LIGHT_LAYERS`, `_SHADOWS_SOFT`, `_REFLECTION_PROBE_ATLAS`, `_REFLECTION_PROBE_BLENDING`, and `_REFLECTION_PROBE_BOX_PROJECTION`. Simultaneously, Windows host Virtual Commit Charge was nearly exhausted (`0.61 GB / 37.88 GB` free) while 4 `UnityShaderCompiler.exe` workers ran in parallel, causing DX11 `D3DCompile` to fail with OOM on `Universal Render Pipeline/Lit` — falling back to magenta across all `Lit` materials.
   - **V3.7 Fix:** Switched `Assets/Settings/PC_Renderer.asset` to **Forward (`m_RenderingMode: 0`)** with `ScreenSpaceAmbientOcclusion` disabled (`m_Active: 0`), disabled `_ADDITIONAL_LIGHT_SHADOWS`, `_LIGHT_LAYERS`, `_LIGHT_COOKIES`, `_SOFT_SHADOWS`, and `_REFLECTION_PROBE_ATLAS/BLENDING/BOX_PROJECTION` in `Assets/Settings/PC_RPAsset.asset`, and explicitly bound `PC_RPAsset.asset` to `ProjectSettings/GraphicsSettings.asset` (`m_CustomRenderPipeline`).

## Secondary Architecture & Stability Fixes

2. **Custom Shader SM Target & Loop Simplification (`LightweightOcean.shader`, `SandySeabedCaustics.shader`):** Downgraded both shaders to `#pragma target 2.0`, replaced nested `[unroll]` Voronoi loops with loop-free analytical caustics (`OrganicOceanCaustics`, `OrganicSandCaustics`), removed `FRONT_FACE_SEMANTIC` in favor of `_WorldSpaceCameraPos.y < IN.positionWS.y`, and switched to `#pragma multi_compile_fog` with URP fallbacks.
3. **Runtime Material & URP Asset Isolation (`AUVVisualRig.cs`, `OceanWaveSurface.cs`, `AUVDashboardController.cs`):** Replaced `sharedMaterial` emission mutations with `MaterialPropertyBlock`, added serialized `oceanSurfaceMaterial`/`fallbackOceanMaterial` + `OnDestroy()` cleanup, defaulted `gridResolution = 32`, and restored URP asset parameters on Play Mode exit.
4. **Editor AssetDatabase Serialization Crash (`V33PresentationBuilder.cs`):** Fixed a Unity `6000.6.3f1` crash during `AssetDatabase.DeleteAsset()` (`ProjectBrowserColumnOneTreeViewDataSource` / `Internal_CallProjectHasChanged`) by replacing `DeleteAsset`+`CreateAsset` with `CreateOrUpdateAsset<T>` inside `AssetDatabase.StartAssetEditing()`/`StopAssetEditing()`.

## Live Verified Result

- After restarting Unity `6000.6.3f1` (`PID 11580`): **`0` Shader errors**, **`0` Console errors**, **`0` Console warnings**.
- Live `1280×720` Game View captures visually verified with zero pink/magenta surfaces across `SampleScene` (including Play Mode HUD), `URP_Rendering_Diagnostic`, `CoastalShowcase`, `DeepUnderwater`, `EngineeringInspection`, and `VehicleComparison`.
- Full `pytest tests/test_backend.py -v` passed **`18/18` (`14.89s`)** including localhost UDP tests.
