# Marine Digital Twin V4.2 — Unity Scenes, Environments, Lighting & Apple Glassmorphic UI

> **Unity Engine:** `6000.6.3f1 (45d8eee7de74)`  
> **Rendering Pipeline:** Universal Render Pipeline (`com.unity.render-pipelines.universal` `17.6.0`), lightweight Radeon 860M LOW profile default (`1280x720`, `55–78 FPS` verified in live Play Mode)

---

## 1. Scene Architecture & Persistent Singleton Lifecycle

Managed across scene loads by [SimulationSessionManager.cs](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/animesh%20vaibhav/decoy/Assets/Scripts/SimulationSessionManager.cs):

- A single persistent simulation rig (`AUV_Digital_Twin`, `Main Camera` + `CameraOrbit`, `UIDocument` HUD) persists via `DontDestroyOnLoad`, while duplicate scene-local copies in secondary scenes are cleanly deactivated and destroyed via `IsDuplicateSceneObject()` so only ONE UDP client (`5005/5006/5007`) exists across scene transitions.
- When `SwitchEnvironmentScene()` loads a scene, `ApplySceneEnvironmentSettings()` synchronizes seabed bounds (`SetSceneBoundaries`), nominal depth (`SyncDepthForSceneSwitch`), lighting, `AmbientMode.Trilight`, fog density, seabed colliders (`MeshCollider`), and procedural biome dressing (`EnvironmentLifeBuilder`).

### Active Environments

| Scene | Depth Range | Default Cruise | Environment & Biome Composition |
| :--- | :--- | :--- | :--- |
| **`SampleScene`** (Open Ocean) | `0.55 – 73.5 m` (seabed `75 m`) | `50.0 m` | `V42_NormalSea_Biome`: Gerstner surface shader, open-water twilight scatter (`fogDensity = 0.0095`), ~`72` procedural boulders, benthic tufts, and shell clusters. |
| **`CoastalShowcase`** (Shallow Reef) | `0.55 – 9.75 m` (seabed `11 m`) | `4.5 m` | `V42_Coastal_Biome`: Sunlit turquoise reef (`fogDensity = 0.012`), animated seafloor caustics (`SandySeabedCaustics.shader`), landmark reef outcrops matching backend `COASTAL_ROCKS`, multi-frond swaying kelp/seagrass, branching/dome corals, fluted shells, and pebble beds. |
| **`DeepUnderwater`** (Abyssal Vents) | `0.55 – 118.5 m` (seabed `120 m`) | `110.0 m` | `V42_Deep_Biome`: Deep marine trilight + `0.65` abyssal scatter light (`fogDensity = 0.0105`), `8` hydrothermal chimney clusters with teal bioluminescent rims, and `42` abyssal tube/basalt outcrops cleanly lit by the downward exploration searchlight (`10 m` altitude). |
| **`EngineeringInspection`** (Daytime Bay) | `0.5 – 3.8 m` (seabed `4 m`) | `2.2 m` | `V41_Inspection_Daytime_Backdrop`: Calm bay surface (`Y = -4.05 m`), distant coastal hill silhouettes, full cutaway interior visibility, **zero** underwater bubbles, and hidden DVL lasers/waypoint orbs (`SetInspectionIsolation(true)`). |

---

## 2. Procedural Biome & Shader Engineering (`EnvironmentLifeBuilder.cs`)

Located at [EnvironmentLifeBuilder.cs](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/animesh%20vaibhav/decoy/Assets/Scripts/EnvironmentLifeBuilder.cs):

- **GPU-Instanced Low-Poly Meshes:** Every procedural asset enables GPU instancing (`enableInstancing = true`) with shared per-material instances (`1` draw call per biomesh group).
- **Multi-Frond Swaying Kelp & Seagrass:** `BuildKelpTuftMesh()` generates separated front and back triangle faces with inverted normals (rather than opposite-facing triangles sharing vertex IDs) so normals never cancel to `(0, 0, 0)`.
- **Smooth Scallop Shells (`BuildScallopShellMesh` + `SanitizeNormals`):** Single curved upper shell valve with `SanitizeNormals()` guaranteeing unit-length non-zero normals everywhere — permanently preventing FP16 `NaN` BRDF singularities from triggering post-process HDR Bloom blowouts.
- **URP Shader & Bloom Hardening:**
  - `SandySeabedCaustics.shader` and `LightweightOcean.shader` sum additional point/spot lights through a soft saturation shoulder (`totalAdditional / (1.0 + totalAdditional)`), keeping seabed illumination warm and crisp without clipping to pure white.
  - `SampleSceneProfile.asset` enforces `Bloom.clamp = 8.0`, `threshold = 1.35`, `intensity = 0.16`, `highQualityFiltering = 0`.

---

## 3. Vehicle Rig & Interior / Exploration Lighting (`AUVVisualRig.cs`)

- **9-Unit Symmetrical Propulsion Geometry:** Animated aft propeller (`MAX_AFT_RPM = 2500`) inside Kort nozzle, four NACA X-stern fins (`±25°`), and **8 circumferential side ducted fans** (`4` lower + `4` upper at `45°/135°/225°/315°`, fore `+0.42 m` and aft `-0.42 m`), with propulsion-scaled wake bubbles suppressed automatically during `Inspection` mode.
- **Eliminated Point-Light Glare & Restored Searchlight:**
  - `dorsalStrobe` point light is disabled (`dorsalStrobe.enabled = false`) and `interiorFillLight = null`; internal bay legibility comes cleanly from frosted concealed LED strips and indirect metallic specular highlights.
  - Downward `Dorsal_Searchlight` (`38.0 * scale` intensity, `76 m` range, `46°` spot angle) and `Ventral_Seabed_Light` (`12.0 * scale`, `82°`) project crisp illumination cones onto both shallow coastal sand and abyssal basalt at `10 m` altitude.

---

## 4. Apple-Inspired Spatial Dark Frosted Glassmorphism UI (`Assets/UI/`)

Reconstructed across [AUVDashboard.uss](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/animesh%20vaibhav/decoy/Assets/UI/AUVDashboard.uss), [AUVDashboard.uxml](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/animesh%20vaibhav/decoy/Assets/UI/AUVDashboard.uxml), [AUVDashboardController.cs](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/animesh%20vaibhav/decoy/Assets/UI/AUVDashboardController.cs), and [V38DiagnosticHUD.cs](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/animesh%20vaibhav/decoy/Assets/Scripts/V38DiagnosticHUD.cs):

- **Color Palette:** Neutral dark obsidian glass surfaces (`rgba(20, 22, 26, 0.72)`), subtle hairline inner highlights (`rgba(255, 255, 255, 0.14)`), translucent glass capsule buttons (`rgba(255, 255, 255, 0.08)`), muted semantic accents (**Pearl `#F5F5F7`**, **Sage `#5AD49A`**, **Slate `#64A8FF`**, **Rose `#E66A78`** — zero saturated cyan/orange gradients).
- **Three Compact Non-Occluding Panels:**
  1. **Top Status Bar:** Live UDP lock indicator (`UDP 5005/5006 LOCKED`), mission state pill (`PATH_FOLLOWING / APPROACH / HOLD`), loop timing (`20 Hz | ~8 ms`), `PAUSE`, `FOSSEN / PINN ONNX`, `THRUST`, `REC / REPLAY`, `MODE: ENG / SHOW`, `F1: PRES`, `RESET` (clears active Patrol/Survey cleanly to `waypoint`), `HIDE`.
  2. **Left Control Drawer (`GUIDANCE | OCEAN | SONAR | VIEW/RIG`):** Bidirectional Slider ↔ FloatField entry, `WAYPOINT / PATROL LOOP / SURVEY GRID`, `8-FAN / 4-FAN`, `SONAR-UP VERT`, polar/Cartesian current & wave controls, and scene switcher (`Open Ocean / Shallow Sea / Deep Abyss / Inspect Lab`).
  3. **Right Telemetry Card (`398 px` width):** Requested vs. Actual position, velocity, RPY, aft RPM + individual `Fans (4H | 4V)`, NDO disturbance, DVL altitude, PINN latency/residual, and 3 smooth `Painter2D` sparklines.
- **Toggleable Diagnostic HUD (`F2`):** Live runtime readout of packet TX/RX counters, mission state, torques, ONNX residual, and active Unity transform sync.
