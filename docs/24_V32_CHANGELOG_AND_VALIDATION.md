# 24 — V3.2 Changelog, Performance & Final Validation

## 1. Key Changes in V3.2
- **Original Vehicle Restoration & Reference Reconstruction**:
  - Documented all 12 reference images and original Tripo FBX audit in [22_VEHICLE_REFERENCE_AUDIT.md](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/docs/22_VEHICLE_REFERENCE_AUDIT.md).
  - Restored `tripo_convert_21af0ac5-6492-4268-8e22-a1067bda597a.fbx` as the hero 6-zone cutaway core, re-oriented horizontally (`localRot = (-90, -90, 0)`, centerline aligned) with packed 2048px linear `auv_metallic_smoothness.png` PBR map (`Assets/Materials/AUV_Original_PBR.mat`) and cutaway fill light.
  - Reconstructed translucent `RhoC_Acoustic_Dome`, external hydrophone pods, articulated 4x swept `XStern_Fins`, shrouded 6-blade bronze `Main_Propeller` + 4 cross guide vanes, 4-beam `DVL_4Beam_Emitter`, hollow `DRFM_Sonar_Ring`, and configurable Port/Starboard `Side_Duct_Fans`.
  - Saved reversible prefabs (`Assets/Prefabs/Original/AUV_Original.prefab`, `Assets/Prefabs/Enhanced/AUV_Enhanced_Base.prefab`, `Assets/Prefabs/Enhanced/AUV_Enhanced_SideFans.prefab`) and comparison scene (`Assets/Scenes/VisualLab/VehicleComparison.unity`).
- **Propulsion, Waves & Environmental Recovery**:
  - Added Airy linear surface-wave orbital velocities & depth-attenuated wave forces (`compute_wave_velocity_and_forces`) synchronized with `OceanWaveSurface.cs`.
  - Added physical actuator allocation (`allocate_actuators`), rate-limited VBS bladder dynamics, optional side-ducted-fan thrust (`+140 N`), cascaded weathervane guidance (`weathervaning_active`), and operating-envelope saturation reporting (`envelope_exceeded`).
  - Documented physics, propulsion, recovery, and sonar-vs-radar scope in [23_PHYSICS_PROPULSION_RECOVERY_AUDIT.md](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/docs/23_PHYSICS_PROPULSION_RECOVERY_AUDIT.md).
- **Dashboard & UDP Telemetry**:
  - Extended telemetry to `32` floats (`128` bytes) with fin deflections, side fan RPM, VBS volume, actuator saturation %, and envelope flags; updated `AUVDashboard.uxml` / `AUVDashboardController.cs` with wave sliders, `SIDE FANS: ON/OFF`, `MODEL: ENHANCED/ORIGINAL/SIMPLE`, `DVL: ON/OFF`, and EM radar status.

## 2. Performance Measurements (HP EliteBook Target)
- **Python Backend Step Time** (`sota_interactive_backend.py`, single-thread OpenBLAS):
  - `fossen`: `21.80 ms/step` (`45.9 Hz` max vs `20 Hz` / `50 ms` target)
  - `pinn`: `22.79 ms/step` (`43.9 Hz` max vs `20 Hz` / `50 ms` target)
- **Unity Simulation** (`6000.6.3f1`, `SampleScene.unity`):
  - Measured `~60.6 FPS` in Play Mode with `70` active renderers, `2048px` linear metallic-smoothness map, and `36x36` dynamic wave surface mesh.
