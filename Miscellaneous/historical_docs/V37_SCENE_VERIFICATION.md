# V3.7 Scene Verification & Diagnostic Scene Report

## Scene Inventory on Disk (`Assets/Scenes/`)

| Scene Path | MeshRenderers | Built-in `Default-*` Refs | Missing Scripts | Status |
|---|---|---|---|---|
| `Assets/Scenes/Diagnostics/URP_Rendering_Diagnostic.unity` | New (Cases A/B/C) | `0` | `0` | **Created in V3.7** (Cases A URP primitives, B `AUV_Original` vs `AUV_Masterwork_4SideFans`, C `OceanWaveSurface` + `Seabed`) |
| `Assets/Scenes/SampleScene.unity` | `176` | `0` | `0` | Audited on disk (updated wiring in `V33PresentationBuilder.cs`) |
| `Assets/Scenes/CoastalShowcase.unity` | `183` | `0` | `0` | Audited on disk (updated wiring in `V33PresentationBuilder.cs`) |
| `Assets/Scenes/VisualLab/VehicleComparison.unity` | Present | `0` | `0` | Audited on disk |
| `Assets/Scenes/VisualLab/BubbleWakeLab.unity` | Present | `0` | `0` | Audited on disk |
| `Assets/Scenes/DeepUnderwater.unity` | — | — | — | Defined in `V33PresentationBuilder.cs`; materialized when `MarineDigitalTwin/V3.7 Reconstruct Rendering & Diagnostics` runs in Unity Editor |
| `Assets/Scenes/EngineeringInspection.unity` | — | — | — | Defined in `V33PresentationBuilder.cs`; materialized when `MarineDigitalTwin/V3.7 Reconstruct Rendering & Diagnostics` runs in Unity Editor |

## Automated Scene & Editor Builders

- **`Assets/Editor/V37RenderingReconstructionTool.cs`:**
  - `MarineDigitalTwin/V3.7 Reconstruct Rendering & Diagnostics`: Ensures `PC_RPAsset` active, invokes `V33PresentationBuilder.BuildAllV33Assets()`, wires diagnostic ocean materials, audits all materials/shaders, and opens `URP_Rendering_Diagnostic.unity`.
  - `MarineDigitalTwin/V3.7 Audit All Renderers & Shaders`: Validates every `t:Material` shader and custom/URP shader `isSupported` status live in Unity Editor.
