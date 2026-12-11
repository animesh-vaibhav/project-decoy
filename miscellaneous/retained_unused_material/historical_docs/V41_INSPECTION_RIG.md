# V4.1 Inspection Rig Mode — Above-Water Daytime Environment

**Files**: [SimulationSessionManager.cs](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/animesh vaibhav/decoy/Assets/Scripts/SimulationSessionManager.cs), [AUVVisualRig.cs](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/animesh vaibhav/decoy/Assets/Scripts/AUVVisualRig.cs)

---

## Architecture & Strict Underwater Isolation
- When `EngineeringInspection` loads, `EnsureInspectionDaytimeBackdrop()` builds `V41_Inspection_Daytime_Backdrop` directly inside the active non-persistent `EngineeringInspection` scene (NOT `DontDestroyOnLoad`), including:
  - Soft daytime sky ambient & clear color (`(0.56, 0.76, 0.90)`).
  - Sunlit calm surface bay water (`Inspection_Calm_Bay_Water`) and static low-poly distant coastline hill silhouettes (`Distant_Coast_Hill_*`).
  - Calibrated natural key lighting (`intensity = 0.85` + diffused interior LED channels).
- **Isolation Guaranteed**:
  - Underwater scenes unload `V41_Inspection_Daytime_Backdrop` automatically on `SceneManager.LoadScene(...)`, so underwater cameras never see daytime skies or coastline ridges.
  - Python `inspection_mode = True` (`0.0 RPM`, zero disturbances) and `AUVVisualRig.inspectionModeIsolated = true` keep bubbles, DVL rays, sonar pulse rings, and underwater spot cones off (`v41_inspection_clean.png`, `FPS = 64`).
