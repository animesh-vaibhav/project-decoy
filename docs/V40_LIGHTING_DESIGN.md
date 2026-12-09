# V4.0 Vehicle Lighting, Concealed Interior Strip & Exploration Beams

**Files**: [AUVVisualRig.cs](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/animesh%20vaibhav/decoy/Assets/Scripts/AUVVisualRig.cs), [AUVDashboard.uxml](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/animesh%20vaibhav/decoy/Assets/UI/AUVDashboard.uxml), [AUVDashboardController.cs](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/animesh%20vaibhav/decoy/Assets/UI/AUVDashboardController.cs)

---

## 1. Fixes Applied
- **Removed Flashing Point Strobe & Bare Mirror Glare**:
  - Replaced oscillating dorsal strobe (`0.4 -> 2.4` intensity flash) and bright green PCB flash with calm steady optical emission (`dorsalStrobe.intensity = 0.06f * scale`, calm frosted emissive dome).
  - Relocated `Cutaway_Fill_Light` into a recessed upper-lip position (`(-0.04, 0.22, 0.0)`, `intensity = 0.24f`, `range = 1.45f`) and reduced interior frame/recorder smoothness (`0.36f`), eliminating the bright specular disc reflection spotted in initial `CoastalShowcase` captures.
- **Concealed Diffused Interior Channels**:
  - Added `Interior_LED_Channel_Top` linear strip and `Interior_LED_Channel_Ring` recessed ring inside `Outer_Hull_Structure` with subtle diffused cyan illumination (`0.24, 0.52, 0.66`).
- **Exploration Floodlights & Dashboard Presets**:
  - Twin bow spotlights (`Bow_Headlight_Port`, `Bow_Headlight_Stbd`, `intensity = 10.5f`), broad ventral seabed floodlight (`Ventral_Seabed_Light`, `spotAngle = 82°`), and long-range toggleable dorsal searchlight (`Dorsal_Searchlight`, `intensity = 15.0f`, `range = 42.0 m`).
  - Added Dashboard `VIEW/RIG` lighting toggles (`BOW SPOT`, `INTERIOR`, `UNDERSIDE`, `SEARCH`), intensity slider (`0.2..2.0x`), and presets (`STEALTH`, `EXPLORE`, `INSPECT`).
- **Inspection Isolation**: Automatically switches off underwater exploration cones and DVL/sonar markers when `INSPECT LAB` is active.
