# V3.7 URP Pipeline Configuration Audit

## Pipeline & Quality Settings (`ProjectSettings/`)

- **`ProjectSettings/GraphicsSettings.asset`:**
  - `m_CustomRenderPipeline`: explicitly assigned to `Assets/Settings/PC_RPAsset.asset` (`guid: 4b83569d67af61e458304325a23e5dfd`) so no quality tier can fall back to Built-in.
- **`ProjectSettings/QualitySettings.asset`:**
  - `m_CurrentQuality`: `1` (`PC`).
  - **Level 0 (`Mobile`):** `Assets/Settings/Mobile_RPAsset.asset` (`excludedTargetPlatforms: [Standalone]`).
  - **Level 1 (`PC`):** `Assets/Settings/PC_RPAsset.asset`.

## V3.7 Renderer & RP Asset Changes (DX11 OOM Fix)

- **`Assets/Settings/PC_Renderer.asset`:**
  - Switched `m_RenderingMode: 2` (`Forward+`) -> **`m_RenderingMode: 0` (`Forward`)** (eliminates `_CLUSTER_LIGHT_LOOP` DX11 shader megakernel).
  - Set `ScreenSpaceAmbientOcclusion` **`m_Active: 0`** (eliminates `_SCREEN_SPACE_OCCLUSION`).
- **`Assets/Settings/PC_RPAsset.asset`:**
  - Disabled heavy variant keywords not needed for underwater single-sun rendering: `m_AdditionalLightShadowsSupported: 0`, `m_SupportsLightLayers: 0`, `m_SupportsLightCookies: 0`, `m_SoftShadowsSupported: 0` (`m_SoftShadowQuality: 0`), `m_ReflectionProbeBlending: 0`, `m_ReflectionProbeBoxProjection: 0`, `m_ReflectionProbeAtlas: 0`, `m_PrefilteringModeForwardPlus: 0`, `m_PrefilteringModeScreenSpaceOcclusion: 0`, keeping `m_GPUResidentDrawerMode: 0`.
  - Preserved main directional light shadows (`1024`, `45m`, `2` cascades), SRP Batcher, and `AUV_Reflection_Probe` specular highlights.

## Live Unity Editor Verification

- `V37RenderingReconstructionTool.AuditAllRenderersAndShaders()` output:  
  `[V3.7 Audit] Active Pipeline: UniversalRenderPipelineAsset (PC_RPAsset), QualityLevel: PC, Total Materials: 68, Broken Materials: 0`
- Startup & runtime Unity Console: **`0` errors, `0` warnings**.
