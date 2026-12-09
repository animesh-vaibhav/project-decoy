# V4.1 Interior Lighting Redesign & Downward Searchlight Surface Fix

**Files**: [AUVVisualRig.cs](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/animesh vaibhav/decoy/Assets/Scripts/AUVVisualRig.cs), [LightweightOcean.shader](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/animesh vaibhav/decoy/Assets/Shaders/LightweightOcean.shader), [SandySeabedCaustics.shader](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/animesh vaibhav/decoy/Assets/Shaders/SandySeabedCaustics.shader)

---

## 1. Internal Lighting Redesign (Diffused Channels Without Point Bulbs)
- Disabled `Cutaway_Fill_Light` visible point hotspot completely and lowered metallic specular glaze on inner avionics frames (`matVesselSilver` smoothness `0.24`).
- Added dual concealed frosted emissive channels (`Interior_LED_Channel_Top` + `Interior_LED_Channel_Keel` + `Interior_LED_Channel_Ring`) and lifted `matDarkFrame` albedo (`(0.16, 0.19, 0.23)`) so LiPo cells, copper caps, green PCB, FPGA, Sony PCM-D50, SubConn connectors, and X-fins read clearly in shallow, abyssal, and inspection scenes (`v41_deep_underwater.png`, `v41_inspection_clean.png`).

## 2. Downward Searchlight Fix (`LightweightOcean.shader` & `SandySeabedCaustics.shader`)
- **Two Root Causes Found**:
  1. `Dorsal_Searchlight` pointed almost flat (`11°` forward) inside nose fairing instead of downward toward the floor/water surface beneath the craft.
  2. Neither `LightweightOcean.shader` nor `SandySeabedCaustics.shader` evaluated URP `GetAdditionalLight(...)` — only `GetMainLight()` was shaded!
- **Fix**: Added `#pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS` and `GetAdditionalLightsCount()` pixel lighting loops to both shaders (verified `m_AdditionalLightsRenderingMode = 1` in both `PC_RPAsset` and `Mobile_RPAsset`), and positioned `Dorsal_Searchlight` beneath the forward skid (`(0, -0.35, 0.70)`, `Euler(82, 0, 0)`, `spotAngle = 42°`, `range = 64 m`), casting a clear conical spotlight patch onto the sandy seabed below (`v41_coastal_searchlight_clean.png`).
