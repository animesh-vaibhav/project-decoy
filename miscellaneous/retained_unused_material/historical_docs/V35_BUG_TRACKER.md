# V3.5 Bug Tracker & Resolution Log

## Resolved in V3.5
1. **BRG `<null> MaterialID` Console Errors (`PC_RPAsset.asset`)**:
   - *Cause*: `m_GPUResidentDrawerMode: 1` conflicted with procedural runtime mesh/material batching.
   - *Fix*: Disabled GPU Resident Drawer (`m_GPUResidentDrawerMode: 0`), reduced shadow map to `1024px` 2-cascade, and persisted assets in `V33PresentationBuilder`.
2. **Roll-Sway Cross-Talk Under Cross-Currents**:
   - *Cause*: Canted side-fan prototype geometry (`16°/25°`) induced ~`10.7°` unwanted roll under strong cross-current recovery.
   - *Fix*: Reverted to symmetric horizontal (`0°` cant) side ducted fans at `x = ±0.42 m`, `y = ±0.305 m` in both `sota_auv_generator.py` and `AUVVisualRig.cs`.
3. **Manual Surge Mode Pitch/Yaw Runaway (Munk Moment Instability)**:
   - *Cause*: Zeroing `g_passive[3:6]` without rotational Munk-moment (`C_A * nu_r`) cancellation let bare-hull hydrodynamic instability drive `-81°` pitch and yaw spin above `u = 1.8 m/s`.
   - *Fix*: Added rotational Coriolis compensation (`+c_fossen[3:6]`) and uncommanded axis SAS damping inside `"manual"` mode of `sota_interactive_backend.py`; verified straight surge acceleration > `1.35 m/s` in `test_attitude_and_manual_six_axis_modes`.
4. **Linear Attitude Deadband Near Level**:
   - *Cause*: Quadratic error scaling `tanh(e) * |e|` slowed small attitude corrections near `0°`.
   - *Fix*: Changed angular error shaping in `"attitude"` mode to `tanh(err_body[3:6] * 2.0)` (45° tracking verified within ±3°).
5. **Scene Switch Rig Duplication & Port Conflicts**:
   - *Fix*: Added `SimulationSessionManager` (`DontDestroyOnLoad`) with `Awake()` pre-start duplicate destruction inside `AUV_Telemetry_Client` and `AUVDashboardController`.
6. **Seabed Caustics `_SimTime` SRP Batcher Shadowing (`SandySeabedCaustics.shader`)**:
   - *Cause*: Declaring `_SimTime` inside `CBUFFER_START(UnityPerMaterial)` prevented `Shader.SetGlobalFloat("_SimTime", Time.time)` from animating per-material seabed shaders under URP SRP Batcher.
   - *Fix*: Switched `OceanWaveSurface.cs` global broadcast to `_GlobalOceanTime` and declared `float _GlobalOceanTime;` outside `UnityPerMaterial` in `SandySeabedCaustics.shader`.
7. **Pink Ocean / Rendering Failure When Simulated (`LightweightOcean.shader`, `SandySeabedCaustics.shader`, `OceanWaveSurface.cs`)**:
   - *Cause*: Both custom URP shaders targeted `#pragma target 3.0` while evaluating unrolled `3x3` Voronoi loops (called twice in `LightweightOcean.shader`), used raw `half facing : VFACE` instead of URP `FRONT_FACE_TYPE facing : FRONT_FACE_SEMANTIC` / `IS_FRONT_VFACE`, lacked `SafeNormalize` around `mainLight.direction` (risking NaN HDR Bloom glow), omitted `Fallback`, and `OceanWaveSurface.Start()` replaced `OceanSurfaceMat` with `new Material(shader)` without checking `shader.isSupported`.
   - *Fix*: Upgraded both shaders to `#pragma target 3.5`, URP `FRONT_FACE_SEMANTIC` + `IS_FRONT_VFACE`, `SafeNormalize`, URP `Fog.hlsl` (`MixFog`), fast dual-octave `2x2` cellular Voronoi caustics, and explicit URP `Fallback` shaders; guarded `OceanWaveSurface.ApplyOceanMaterial()` with `shader == null || !shader.isSupported`.
8. **DeepUnderwater Particle Material & USS Alignment (`V33PresentationBuilder.cs`, `AUVDashboard.uss`)**:
   - *Fix*: Assigned `MarineSnowMat.mat` / `Universal Render Pipeline/Particles/Unlit` on `Abyssal_Marine_Snow` to prevent built-in pink particle squares, and corrected `-unity-text-align: middle-right;` in `AUVDashboard.uss`.

## Verification Status Across Environments
- **Verified**:
  - `pytest tests/test_backend.py -v -k "not udp"`: **16 passed, 2 deselected** in `18.82s`.
  - Unity 6000.6.3f1 Roslyn C# compilation (`csc.dll` 4.10.0) across all `Assembly-CSharp` and `Assembly-CSharp-Editor` sources (including `SimulationSessionManager.cs` & `AUVManualInputController.cs`): **Exit 0, 0 errors**.
  - UI Toolkit UXML/USS/C# (`147` `Q<>` IDs) & JSON contract (`32` keys) cross-checks: **0 missing**.
  - End-to-end 4-mode `fossen` & `pinn` simulation loop (`position` + polar current + `attitude` + `manual`): **PASS**.
- **Pending External Verification (Outside Windows Sandbox)**:
  - Unity Editor scene regeneration (`MarineDigitalTwin/V3.3 Build All Presentation Assets`), GPU shader visual check, and live Play Mode run against `sota_interactive_backend.py` (`Temp/UnityLockfile` indicates an active desktop Editor instance).
  - Localhost UDP socket tests (`test_udp_drain_preserves_reset_event`, `test_udp_drain_and_latch`: deselected / blocked from loopback receive inside network-isolated sandbox).
  - `git commit` of V3.5 changes (`.git/index.lock` writes restricted inside sandbox).
