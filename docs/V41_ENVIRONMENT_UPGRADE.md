# V4.1 Underwater Environments & Propulsion Bubble Effects

**Files**: [SimulationSessionManager.cs](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/animesh%20vaibhav/decoy/Assets/Scripts/SimulationSessionManager.cs), [AUVVisualRig.cs](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/animesh vaibhav/decoy/Assets/Scripts/AUVVisualRig.cs)

---

## 1. Distinct Lightweight Scene Enrichments
- **Shallow Sea (`CoastalShowcase`)**: `EnsureCoastalEnvironmentLife()` adds GPU-friendly low-poly `SeaPlant_*` kelp capsules, `CoralCluster_*` mounds, and `Clamshell_*` seabed scatter alongside caustics and `Coastal_Reef_Rocks` (`70 FPS` observed in `v41_coastal_ghost_dvl_searchlight.png`).
- **Normal / Open Ocean (`SampleScene`)**: Lifted ambient/fog balance slightly (`ambientSky = (0.28, 0.54, 0.68)`, `fogDensity = 0.0095`) plus `EnsureNormalSeaLife()` pelagic floor boulders (`Pelagic=True`, `64 FPS` observed).
- **Deep Abyss (`DeepUnderwater`)**: `EnsureDeepEnvironmentLife()` populates abyssal volcanic chimneys (`Abyssal_Vent_*`) with subtle cyan bio-luminescent rims alongside drifting marine snow (`57 FPS` observed in `v41_deep_underwater.png`).

## 2. Propulsion-Dependent Realistic Bubbles (`AUVVisualRig.cs`)
- Aft wake (`wakePs`, `fineMistPs`) and all 8 circumferential side ducts (`sideBubblePs[4]`, `vertBubblePs[4]`) scale nonlinearly with normalized `|RPM / maxRPM|^1.35` on both emission rate and initial jet speed (`startSpeed`), dropping cleanly to `0` at neutral idle and staying completely disabled in `EngineeringInspection`.
