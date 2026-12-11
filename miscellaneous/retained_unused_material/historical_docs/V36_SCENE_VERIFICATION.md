# V3.6 Scene Verification Inventory

## Scenes Present on Disk (Audited via YAML Scene Scanner)
| Scene | Asset Path | MeshRenderers | ParticleRenderers | Lights | Cameras | Missing Scripts | Status |
| :--- | :--- | :---: | :---: | :---: | :---: | :---: | :--- |
| **Open Ocean** | `Assets/Scenes/SampleScene.unity` | `176` | `7` | `4` | `1` | `0` | On disk (`12:57 PM`); `SimulationSessionManager` / `AUVManualInputController` ready to attach on Build All; live Play Mode GPU screenshot pending Unity Editor launch. |
| **Shallow Sea** | `Assets/Scenes/CoastalShowcase.unity` | `183` | `7` | `4` | `1` | `0` | On disk (`12:57 PM`); shader repairs apply automatically on next reimport; `SandySeabedCaustics` + organic reef rebuild triggered by `V33PresentationBuilder`. |
| **Bubble Wake Lab** | `Assets/Scenes/VisualLab/BubbleWakeLab.unity` | Prefab root | Prefab children | `1` | `1` | `0` | On disk (`12:57 PM`); uses `AUV_Masterwork_4SideFans.prefab`. |
| **Vehicle Comparison** | `Assets/Scenes/VisualLab/VehicleComparison.unity` | Prefab roots | Prefab children | `1` | `1` | `0` | On disk (`12:57 PM`); compares `AUV_Original.prefab` + cutaway + closed `AUV_Masterwork_4SideFans.prefab`. |

## Scenes Implemented in Builder (Awaiting Editor `V3.3 Build All Presentation Assets`)
- **`Assets/Scenes/DeepUnderwater.unity`**: Implemented in `V33PresentationBuilder.BuildDeepUnderwaterScene()` (`-120 m` abyssal seabed, basalt outcrops, `Abyssal_Marine_Snow` with `MarineSnowMat.mat`, low cold lighting). **Not yet materialized on disk** because `V33PresentationBuilder.BuildAllV33Assets()` has not yet been executed in Unity Editor.
- **`Assets/Scenes/EngineeringInspection.unity`**: Implemented in `V33PresentationBuilder.BuildEngineeringInspectionScene()` (`-4 m` dry-dock calibration deck, 3-point cutaway fill light). **Not yet materialized on disk** until Editor build runs.
