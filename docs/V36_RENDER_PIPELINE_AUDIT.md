# V3.6 Render Pipeline Audit

## Active Configuration
- **Unity Version**: `6000.6.3f1`
- **Active Render Pipeline**: Universal Render Pipeline (URP)
- **Installed Packages (`Packages/packages-lock.json`)**:
  - `com.unity.render-pipelines.universal`: `17.6.0`
  - `com.unity.render-pipelines.core`: `17.6.0`
  - `com.unity.render-pipelines.universal-config`: `17.6.0`
  - `com.unity.shadergraph`: `17.6.0`
  - `com.unity.inputsystem`: `1.20.0`
  - `com.unity.pipeline`: `1.0.1`
  - HDRP (`com.unity.render-pipelines.high-definition`): **Not installed** (coherent single-URP setup preserved).

## Graphics & Quality Settings
- **`ProjectSettings/GraphicsSettings.asset`**:
  - `m_CustomRenderPipeline`: `{fileID: 0}` (delegates cleanly per-quality-tier via `QualitySettings.asset`).
  - `m_RenderPipelineGlobalSettingsMap`: `{UniversalRenderPipeline: Assets/Settings/UniversalRenderPipelineGlobalSettings.asset}` (with `m_FallbackErrorShader: e6e9a19c...`).
- **`ProjectSettings/QualitySettings.asset`** (`m_CurrentQuality: 1`, Standalone default = `PC`):
  - **Level 0 (`Mobile`)**: `Mobile_RPAsset.asset` (`Mobile_Renderer.asset`, `Forward` `m_RenderingMode: 0`, `m_RenderScale: 0.8`, `1` shadow cascade, `0` SSAO, `excludedTargetPlatforms: [Standalone]`).
  - **Level 1 (`PC`)**: `PC_RPAsset.asset` (`PC_Renderer.asset`, `Forward+` `m_RenderingMode: 2`, `1024px` main & additional light shadows, `2` cascades, `m_ShadowDistance: 45`, `m_SoftShadowQuality: 2` Medium, `m_UseSRPBatcher: 1`, `m_GPUResidentDrawerMode: 0`, `ScreenSpaceAmbientOcclusion` enabled).

## Runtime Quality Tiers (`AUVDashboardController.ApplyQualityTier`)
- **`LOW` (Default for AMD Radeon 860M / HP EliteBook 6 G1a)**: `renderScale = 0.85f`, `shadowDistance = 30f`, `shadowCascadeCount = 2`, `msaaSampleCount = 1`, `OceanWaveSurface` `32×32` grid, `bubbleIntensityScale = 0.65f`.
- **`MED`**: `renderScale = 1.0f`, `shadowDistance = 45f`, `shadowCascadeCount = 2`, `msaaSampleCount = 1`, `56×56` ocean grid, `bubbleIntensityScale = 1.0f`.
- **`HIGH`**: `renderScale = 1.0f`, `shadowDistance = 60f`, `shadowCascadeCount = 4`, `msaaSampleCount = 2`, `76×76` ocean grid, `bubbleIntensityScale = 1.45f`.
