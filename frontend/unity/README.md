# Project Decoy Unity Frontend (`frontend/unity/`)

**Engine:** Unity `6000.6.3f1` (`URP 17.6.0`)

## Scenes (`Assets/Scenes/`)
| Scene | Depth Envelope | Role |
| :--- | :--- | :--- |
| `SampleScene.unity` | `75 m` (Normal Sea) | Default open-ocean scene with pelagic biome, `4` shelf rock colliders, and `Normal_Pelagic_Glimmers` |
| `CoastalShowcase.unity` | `11 m` (Shallow Reef) | Sunlit coastal reef with caustics, `5` reef rock colliders, swaying kelp, corals, and shells |
| `DeepUnderwater.unity` | `120 m` (Deep Ocean) | Abyssal hydrothermal vents, `5` spire colliders, volumetric downward searchlight, and `Abyssal_Glimmer_Dots` |
| `EngineeringInspection.unity` | Above-water dry rig | Isolated inspection deck with 6-zone interactive camera callouts and zero underwater dynamics |

## Script Organization (`Assets/Scripts/`, `Assets/UI/`, `Assets/Editor/`)
| Folder | Scripts | Responsibility |
| :--- | :--- | :--- |
| `Assets/Scripts/Core/` | `SimulationSessionManager.cs` | Persistent multi-scene coordinator, deduplication, 3D vector overlays, scene lighting |
| `Assets/Scripts/Communication/` | `AUV_Telemetry_Client.cs` | Thread-safe UDP client (`5005`/`5006`/`5007`), NED↔Unity transform, 60 Hz interpolation |
| `Assets/Scripts/Vehicle/` | `AUVVisualRig.cs`, `AUVMasterworkMeshes.cs` | 6-zone CAD AUV rig, 8 side fans, rear prop, searchlights, hull fill light, bubbles, DVL |
| `Assets/Scripts/Controls/` | `AUVManualInputController.cs` | 6-DOF keyboard & virtual joystick pilot input handler |
| `Assets/Scripts/Environment/` | `EnvironmentLifeBuilder.cs`, `OceanWaveSurface.cs` | Procedural multi-biome seabed life, Gerstner ocean surface, URP quality tiers |
| `Assets/Scripts/Camera/` | `CameraOrbit.cs` | Smooth follow, orbit, and cutaway inspection camera |
| `Assets/Scripts/Diagnostics/` | `V38DiagnosticHUD.cs` | Live `F2` engineering diagnostic overlay |
| `Assets/UI/` | `AUVDashboardController.cs`, `AUVDashboard.uxml`, `AUVDashboard.uss` | Apple-inspired frosted dark glassmorphism UI Toolkit dashboard |
| `Assets/Editor/` | `V33PresentationBuilder.cs`, `V37RenderingReconstructionTool.cs` | Editor scene/prefab/URP asset builders |

## Running in Unity
1. Open `frontend/unity` in Unity `6000.6.3f1`.
2. Open `Assets/Scenes/SampleScene.unity`.
3. Start the Python backend (`scripts/run_backend.bat`) and press **Play**.
4. Confirm `UDP 5005/5006 LOCKED` turns green in the top bar.
