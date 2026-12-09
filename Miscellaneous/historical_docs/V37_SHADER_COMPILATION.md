# V3.7 Shader Compilation & Compatibility Audit

**Unity Version:** `6000.6.3f1`  
**Installed URP Stack (`Packages/packages-lock.json`):**
- `com.unity.render-pipelines.universal`: `17.6.0`
- `com.unity.render-pipelines.core`: `17.6.0`
- `com.unity.shadergraph`: `17.6.0`

## Custom Shaders in Project

| Shader | Asset Path | GUID | V3.7 Target / Status |
|---|---|---|---|
| `Custom/LightweightOcean` | `Assets/Shaders/LightweightOcean.shader` | `202dd51a4eeada449802c692abed7a71` | `#pragma target 2.0`, loop-free caustics, `UniversalForward` |
| `Custom/SandySeabedCaustics` | `Assets/Shaders/SandySeabedCaustics.shader` | `b554a0b47cc03f5409f5c94e207ace7f` | `#pragma target 2.0`, loop-free caustics, `UniversalForward` |

No `.shadergraph` or `.shadersubgraph` files exist in `Assets/` (`Found *.shadergraph: []`).

## V3.7 Compiler & URP 17 Alignment Changes

- **Downgraded SM Requirement (`#pragma target 2.0`):** Aligned both custom shaders with URP 17's own `SimpleLit.shader` and `Unlit.shader` (`#pragma target 2.0`), eliminating SM 3.0/3.5 feature rejections on DX11 feature-level-constrained or integrated GPU backends.
- **Eliminated `FRONT_FACE_SEMANTIC` / `VFACE`:** Replaced `FRONT_FACE_TYPE facing : FRONT_FACE_SEMANTIC` and `IS_FRONT_VFACE(...)` with world-space camera elevation comparison (`_WorldSpaceCameraPos.y < IN.positionWS.y`), avoiding SM 2.0 / cross-API `SV_IsFrontFace` issues.
- **Eliminated Unrolled Voronoi Loops:** Replaced `[unroll]` 2×2 nested cellular loops (`VoronoiCaustic2x2`, `SandVoronoi2x2`) with loop-free analytical `OrganicOceanCaustics` and `OrganicSandCaustics`, reducing ALU instruction count and register pressure.
- **Standard URP Include & Fog Directives:** Switched from `#include_with_pragmas .../Fog.hlsl` before `Core.hlsl` to standard `#pragma multi_compile_fog` with `Core.hlsl` + `Lighting.hlsl`, `CBUFFER_START(UnityPerMaterial)`, and SRP fallbacks (`Universal Render Pipeline/Unlit` and `Universal Render Pipeline/Lit`).

## Verified URP 17 Built-in Shader GUIDs Referenced by `.mat` Assets

- `Universal Render Pipeline/Lit`: `933532a4fcc9baf4fa0491de14d08ed7`
- `Universal Render Pipeline/Simple Lit`: `8d2bb70cbf9db8d4da26e15b26e74248`
- `Universal Render Pipeline/Unlit`: `650dd9526735d5b46b79224bc6e94025`
- `Universal Render Pipeline/Particles/Unlit`: `0406db5a14f94604a8c57ccfbc9f3b46`

> **Limitation:** Live DX11/Unity Editor shader compiler logs (`%LOCALAPPDATA%\Unity\Editor\Editor.log`) and live `Shader.isSupported` queries could not run in this sandbox (`unity.exe` / `Editor.log` Access Denied). Run `MarineDigitalTwin/V3.7 Audit All Renderers & Shaders` inside the Unity Editor to confirm live GPU compilation.
