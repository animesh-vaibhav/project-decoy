# V3.5 Multi-Scene Persistent Architecture

## Overview
Marine Digital Twin V3.5 extends the multi-scene architecture cleanly using a `DontDestroyOnLoad` session coordinator ([SimulationSessionManager.cs](../animesh%20vaibhav/decoy/Assets/Scripts/SimulationSessionManager.cs)) built by [V33PresentationBuilder.cs](../animesh%20vaibhav/decoy/Assets/Editor/V33PresentationBuilder.cs).

## Persistent Core (`DontDestroyOnLoad`)
When Play Mode starts in any registered operational scene, `SimulationSessionManager` preserves:
- `AUV_Digital_Twin` (`AUVVisualRig`, `AUV_Telemetry_Client`, `AUVManualInputController`, `SimulationSessionManager`)
- `AUV_HUD` (`PanelRenderer`, `AUVDashboardController`, chart ring buffers)
- `Main Camera` (`CameraOrbit`)
- `Target_Waypoint` & `UKF_Marker`

Duplicate copies present inside newly loaded scenes are intercepted by `SimulationSessionManager.IsDuplicateSceneObject()` inside `Awake()` and `OnSceneLoaded()` before binding UDP ports `5005/5006` or registering duplicate `PanelRenderer` callbacks.

## Operational Environments
| Scene Name | Asset Path | Seabed Depth | Default Vehicle Depth | Key Lighting & Shader Features |
| :--- | :--- | :--- | :--- | :--- |
| `SampleScene` | `Assets/Scenes/SampleScene.unity` | `-75 m` | `50.0 m` (`2..70 m`) | Open-ocean Gerstner water + 2-octave Voronoi surface caustics (`LightweightOcean.shader`) |
| `CoastalShowcase` | `Assets/Scenes/CoastalShowcase.unity` | `-11 m` | `4.5 m` (`1.5..10.5 m`) | Sunlit bay, rippled `SandySeabedCaustics.shader`, 6 procedural organic reef boulders |
| `DeepUnderwater` | `Assets/Scenes/DeepUnderwater.unity` | `-120 m` | `68.0 m` (`20..112 m`) | Abyssal basalt outcrops, cold low-ambient lighting, marine snow particle volume |
| `EngineeringInspection` | `Assets/Scenes/EngineeringInspection.unity` | `-4 m` | `2.2 m` (`1.5..6.0 m`) | Studio calibration deck, 3-point cutaway key light, Zone 4 inspection highlight |

*Note: Dedicated standalone showcase scenes (`Assets/Scenes/VisualLab/VehicleComparison.unity` and `Assets/Scenes/VisualLab/BubbleWakeLab.unity`) remain intact for offline visual inspection.*
