# V3.5 INDEPENDENT IMPROVEMENT RESEARCH

All upgrades target zero paid dependencies and sustained `≥ 30 FPS` at `1280×720` (`20 Hz` backend + CPU ONNX) on the **HP EliteBook 6 G1a (`32 GB` RAM, integrated AMD Radeon graphics)**.

---

## 1. Ocean Surface, Voronoi Caustics & Sun Glints
- **Problem**: V3.4's `EvaluateCausticWeb()` produced grid-like diamond artifacts from low-frequency sine/cosine interference (`v34_live_coastal_fixed.png`), and the water surface lacked realistic high-frequency sun micro-glints and wave-crest depth transition.
- **Researched Free Alternatives**:
  - *Unity HDRP Water System*: Rejected (requires HDRP migration; too heavy for integrated Radeon GPU).
  - *MIT `aniruddhahar/URP-WaterShaders` & `FuadJfrv/Gerstner-Water-Unity`*: Uses 4-wave Gerstner displacement + dual-layer procedural cellular/Voronoi caustics + Fresnel reflection + directional Specular glints.
- **License & Compatibility**: Custom clean HLSL implementation following MIT Gerstner & Voronoi math (`Custom/LightweightOcean.shader`), native to URP `17.6.0` with zero Depth/Opaque render-pass copies at `LOW`/`MED` quality.
- **Expected Performance Impact**: Zero CPU mesh loops; `< 1.5 ms` fragment/vertex budget at `1280×720`.
- **Final Decision**: **ADOPT** — replace sine caustic grid with two-layer scrolled Voronoi cellular caustics, natural Beer-Lambert depth absorption, dual-scale sun glitter normals, and Snell's-window underwater optics.

---

## 2. URP Batching & Multi-Scene GPU Stability
- **Problem**: `PC_RPAsset.asset` enabled `m_GPUResidentDrawerMode: 1` (`BatchRendererGroup`), which triggered `<null> MaterialID` errors (`seq 64–65`) during runtime scene switches alongside `2048px` 4-cascade soft shadows.
- **Researched Free Solution**: Unity URP **SRP Batcher** (`m_UseSRPBatcher: 1` with `m_GPUResidentDrawerMode: 0`) paired with quality-tiered shadow resolutions (`512` Low / `1024` Med / `2048` High).
- **Performance Impact**: Eliminates `BatchRendererGroup` runtime exceptions, trims VRAM, and cuts frame time on integrated Radeon GPUs.
- **Final Decision**: **ADOPT**.

---

## 3. Persistent Multi-Scene Architecture (`4` Environments)
- **Problem**: Reloading scenes via `SceneManager.LoadScene()` tore down `AUV_Telemetry_Client` and `AUVDashboardController`, dropping UDP `5006`, wiping graph history, and resetting UI state.
- **Proposed Solution**: A shared `DontDestroyOnLoad` `SimulationSessionManager` + `AUV_Digital_Twin` + `AUV_HUD` architecture that preserves the running UDP bridge, Python backend state, active guidance/orientation/manual mode, recording buffer, and sparkline charts seamlessly while swapping lighting/ocean/seabed configurations across **Open Ocean**, **Shallow Sea**, **Deep Underwater**, and **Engineering Inspection**.
- **Final Decision**: **ADOPT**.

---

## 4. Unity Input System Keyboard & Optional Gamepad Support
- **Researched Best Practice**: Unity `com.unity.inputsystem` `1.20.0` (`Keyboard.current`, `Gamepad.current`, `InputSystem.onDeviceChange`) allows zero-dependency hot-plug gamepad detection and optional 6-axis surge/sway/heave/roll/pitch/yaw commands routed strictly through Python `AUVSimulationBackend` (no direct Unity teleportation).
- **Final Decision**: **ADOPT** — auto-detect gamepads safely, display control mappings in HUD, keep UI fully usable without a controller.

---

## 5. Vehicle Geometry & Cutaway Craftsmanship
- **Problem**: Side fans sat both aft of CG without hull-blended tunnels; interior modules (`ESC`, `IMU`, `Guide_Vanes`) used boxy primitives; coastal seabed had smooth grey spheres.
- **Final Decision**: **ADOPT** procedural CAD-grade sub-meshes (`AUVMasterworkMeshes.cs`) — beveled chassis housings, hull-blended 4 symmetric X-canted side fan nacelles (`±0.34..0.44 m` around CG), chamfered PCB/Sony PCM/VBS saddle + procedural normal-mapped seabed rocks & rippled sand (`CoastalShowcase.unity`) — keeping `AUV_Original.prefab` preserved intact.

---

## 6. Value-Add Features (`Part 12`: Record/Replay, Presentation Mode, Component Callouts)
- **Telemetry Record & Replay (`Part 12 D`)**: Lightweight in-memory circular + exportable snapshot ring (`<= 2000` samples @ `20 Hz` ≈ `250 KB` RAM) letting presenters record a disturbance run and replay it deterministically without restarting Python.
- **Presentation vs Engineering Mode (`Part 12 E/F`)**: Single-click toggle (`F1` / HUD button) collapsing side panels into a minimal clean HUD badge strip (`depth, speed, mode, trail`) while preserving simulation & controls.
- **Inspection Labels (`Part 12 A`)**: Toggleable component callout markers (`Rho-C Array`, `VBS & IMU`, `DVL`, `LiPo & PCM-D50`, `4× Side Ducts`, `Main Prop & X-Fins`) active cleanly in `Engineering Inspection` / `Cutaway` view.
