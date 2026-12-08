# V3.7 Rendering Verification Status (Live Verified)

## Live Unity Editor (`6000.6.3f1`, `PID 11580`) & Visual Checks

1. **Live Console & Compiler Status:**
   - `unity command console status`: **`consoleErrors: 0`**, **`consoleWarnings: 0`**, **`compilationFailed: false`**.
   - `animesh vaibhav/decoy/Logs/Editor.log`: **Zero shader errors or warnings** on clean Editor boot and scene traversal.
   - `V37RenderingReconstructionTool.AuditAllRenderersAndShaders()`: **`Active Pipeline: UniversalRenderPipelineAsset (PC_RPAsset), QualityLevel: PC, Total Materials: 68, Broken Materials: 0`**.

2. **Live `1280×720` Visual Frame Inspection (`unity command capture game_view`):**
   - **`Assets/Scenes/Diagnostics/URP_Rendering_Diagnostic.unity` (`verify_diag_urp.png`):** Verified Case A (`URP_Lit` sphere, `URP_SimpleLit` cube, `URP_Unlit` cylinder, `URP_Metal` sphere), Case B (`AUV_Original` & `AUV_Masterwork_4SideFans`), and Case C (`Custom/LightweightOcean` + `Custom/SandySeabedCaustics`) render cleanly with zero magenta pixels.
   - **`Assets/Scenes/SampleScene.unity` (`verify_samplescene_edit.png` & `verify_samplescene_play.png`):** Verified live AUV cutaway, metallic ducted fans, X-fins, DVL beams, glowing strobe/SONAR, seabed caustics, and full glassmorphic UI Toolkit HUD in Play Mode with zero errors.
   - **`Assets/Scenes/CoastalShowcase.unity` (`verify_coastal.png`):** Verified turquoise overhead ocean surface, Snell window, animated caustic waves, sandy caustic seabed, and boulders.
   - **`Assets/Scenes/DeepUnderwater.unity` (`verify_deep.png`):** Materialized on disk and verified deep abyssal lighting + vehicle illumination.
   - **`Assets/Scenes/EngineeringInspection.unity` (`verify_inspect.png`):** Materialized on disk and verified dry-dock calibration deck + three-point cutaway fill lighting.
   - **`Assets/Scenes/VisualLab/VehicleComparison.unity` (`verify_compare.png`):** Verified all 3 AUV variants (`Original`, `Masterwork Cutaway`, `Masterwork Closed`) side by side.
