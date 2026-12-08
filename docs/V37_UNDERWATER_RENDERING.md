# V3.7 Underwater, Caustics & Wake Rendering

## Seabed & Caustics (`Assets/Shaders/SandySeabedCaustics.shader`)

- Compiled at `#pragma target 2.0` under `UniversalPipeline` (`LightMode = UniversalForward`), `Opaque`, `Queue = Geometry`, with `Fallback "Universal Render Pipeline/Lit"`.
- Evaluates procedural sand ripples + grain, perturbed surface normal lighting from `GetMainLight()`, loop-free `OrganicSandCaustics` synchronized via `_GlobalOceanTime + _SimTime`, distance-attenuated `_WaterTint` absorption, and URP fog (`MixFog`).

## Dynamic Underwater Depth Probes (`Assets/Scripts/AUVVisualRig.cs`)

- Previously hardcoded seabed elevation `-75f` for 4-beam DVL ray visualization and waypoint plumb lines even in shallower environments (e.g., `CoastalShowcase` at `y = -11m`).
- Added cached `GetSeabedY()` lookup resolving `GameObject.Find("Seabed") ?? GameObject.Find("SandySeabed") ?? GameObject.Find("Seafloor")` (falling back to `-75f`).

## Particle & Trail Rendering Baseline

- Verified existing wake (`Prop_Wake_Particles`, `Prop_Wake_Mist`, `Side_Fan_Bubbles`) and `MarineSnowMat.mat` reference URP `Particles/Unlit` (`guid: 0406db5a14f94604a8c57ccfbc9f3b46`) and sonar/DVL line materials reference URP `Unlit` (`guid: 650dd9526735d5b46b79224bc6e94025`).
- Added clean backup materials under `Assets/Materials/RenderingV37/Effects/` and `Underwater/` for scene reconstruction (`V37RenderingReconstructionTool.cs`).
