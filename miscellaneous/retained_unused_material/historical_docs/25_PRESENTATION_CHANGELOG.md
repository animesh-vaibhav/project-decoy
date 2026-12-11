# MARINE DIGITAL TWIN V3.3 — PRESENTATION REFINEMENT CHANGELOG

## 1. Executive Summary
V3.3 upgraded the **Marine Digital Twin** from its V3.2 baseline (which relied on an opaque/blocky `349,646`-triangle AI Tripo mesh, `~81 ms/step` Python UKF loop, VBS buoyancy cancellation bug, and a dense un-tabbed single-column HUD) into a **bespoke, multi-part 6-zone CAD-grade working AUV**, a **>20× faster vectorized Python physics & UKF engine**, **GPU Gerstner wave optics**, a **coastal bay showcase**, and a **professional `1280×720` tabbed UI Toolkit dashboard** with live `Painter2D` sparkline graphs.

---

## 2. Quantified Before / After Comparison

| Metric | V3.2 Baseline | V3.3 Upgraded | Improvement |
|---|---|---|---|
| **Python Fossen Step Time** | `80.71 ms/step` | `3.637 ms/step` | **22.2× faster** (within `50 ms` 20 Hz budget) |
| **Python PINN Step Time** | `81.42 ms/step` | `3.851 ms/step` | **21.1× faster** (ONNX v2 `0.2168 ms/call`) |
| **Active Scene Triangles (`SampleScene.unity`)** | `390,070` tris | `218,101` tris (Play Mode) | **−44.1%** (replaced Tripo in active rig) |
| **Play Mode CPU Frame Time (`1280×720`)** | ~16.8 ms (59.4 FPS) | `12.29 ms` (~81 FPS headroom) | Smooth `≥ 30 FPS` on HP EliteBook iGPU |
| **Side Ducted Thrusters** | 2 visual static pods / coupled RPM | **4 individually spinning impellers** (`PF, PA, SF, SA`) + intake glow + busbar | True differential sway + yaw telemetry |
| **UDP Telemetry Packet** | `128` bytes (`32f`) | `148` bytes (`37f`, backward-compatible) | Added `4` individual fan RPMs, `step_ms`, `paused` flag |
| **Automated Backend Tests (`pytest`)** | 15 tests | **16 / 16 passing** (`14` non-UDP + `2` UDP) | Added 4-fan, VBS depth recovery & pause tests |
| **Play Mode Console Errors** | Clean | **0 new errors** | Verified across `SampleScene` & `CoastalShowcase` |

---

## 3. Subsystem Changes & File Inventory

### A. Python 6-DOF Physics, UKF & Backend (`sota_auv_generator.py`, `sota_interactive_backend.py`)
1. **Vectorized 25-Sigma-Point Midpoint UKF**: Replaced Python loop over 25 sigma points with vectorized NumPy matrix batch evaluation (`_nominal_derivatives_batch` + `_predict_ukf_vectorized` using `filterpy.kalman.unscented_transform`), reducing step time from `~81 ms` to `3.64–3.85 ms`.
2. **VBS Depth Controller Recovery Fix**: Updated `compute_do_mpc` to compensate passive restoring force (`compute_restoring_forces(eta, rho, 0.0)`) rather than cancelling active VBS buoyancy, plus integral depth trim (`_depth_err_int`), ensuring clean `z = 64 m → 50 m` recovery without false `envelope_exceeded`.
3. **4 Individual Side Ducted Fan RPMs (`side_fan_rpms`)**: `allocate_actuators` now outputs independent `Port_Fwd`, `Port_Aft`, `Stbd_Fwd`, `Stbd_Aft` fan RPMs combining differential sway + yaw torque across `±0.55 m` lever arms. Fixed `sat_fins` envelope flag so fin saturation checks only trigger at speeds `speed_sq > 1.0`.
4. **Pause/Resume & Latency Telemetry**: Added `"paused"` JSON command handling (freezes `sim_time_s` & plant state while maintaining UDP link, setting `flags` bit `8`) and packs `37f` (`148` bytes) with `side_fan_rpms[0..3]` and `last_step_ms`.

### B. Bespoke 6-Zone Multi-Part 3D AUV Artwork (`AUVMasterworkMeshes.cs`, `AUVVisualRig.cs`)
Directly modeled after the 6-zone engineering schematics while keeping `CapsuleCollider` kinematics untouched and preserving `Assets/Prefabs/Original/AUV_Original.prefab`:
- **Outer Shells & Cutaway Switch**: Double-walled woven carbon-composite Port cutaway (`Hull_Starboard_Shell`) + toggleable `Hull_Port_Cover` (`HULL: CUTAWAY` / `HULL: CLOSED` / `HULL: TRIPO REF`) + **6 machined titanium bulkhead rings** + dorsal antenna mast & strobe.
- **Zone 1 (Bow Acoustic Array)**: Clear `Rho-C` ellipsoidal dome + bulkhead plate + **9 bronze/copper piezoelectric transducers** + twin external hydrophones + bow LED spotlight + compact `DRFM_Sonar_Ring`.
- **Zone 2 (VBS, IMU & DVL)**: Titanium VBS pressure cylinder caps & stainless rods + **live expanding/contracting amber VBS oil bladder** driven by `vbsVolumeM3` + FOG/IMU cube + **ventral 4-beam Janus DVL** casting 4 acoustic rays to seabed.
- **Zone 3 (Power & Avionics)**: **4 cylindrical LiPo battery cells**, retention strap, green multi-layer PCB with IC/FPGA, heatsink, aluminum Sony PCM recorder plate, blinking heartbeat LED, and CAN/power wiring harness.
- **Zone 4 (4 Recessed Side Ducted Fans)**: `Port_Fwd_Duct_Fan`, `Port_Aft_Duct_Fan`, `Stbd_Fwd_Duct_Fan`, `Stbd_Aft_Duct_Fan` — each featuring an airfoil intake shroud, 3 stator struts, dynamic intake glow ring, and **6 skewed hydrofoil impeller blades** driven by individual `fanRpmPF/PA/SF/SA`.
- **Zone 5 & 6 (Main Propulsion & X-Stern Fins)**: Copper-wound main brushless motor, drive shaft, 4 fin servos, **4 swept NACA-0012 X-stern hydrofoils**, **Kort airfoil nozzle shroud**, 4 guide vanes, and **6-blade skewed sculpted bronze propeller**.
- **Generated Persistent Prefabs & Lab Scenes**: Saved persistent meshes/materials/textures under `Assets/Generated/V33_AUV/`, baked `AUV_Masterwork_4SideFans.prefab` & `AUV_Masterwork_Base.prefab`, and updated `Assets/Scenes/VisualLab/VehicleComparison.unity` and `Assets/Scenes/VisualLab/BubbleWakeLab.unity`.

### C. Trajectory Breadcrumbs, Wake Bubbles, Gerstner Ocean Shader & Coastal Bay (`AUV_Telemetry_Client.cs`, `LightweightOcean.shader`, `OceanWaveSurface.cs`)
- **Pooled 3D Breadcrumb Dots & Target Arc**: 56 pooled glowing spheres tracing the stern path plus a quadratic Bezier predicted guidance arc from bow to `Target_Waypoint`, plus rim-lit buoyant swirl cavitation bubbles (`maxParticles = 190`).
- **GPU Gerstner Ocean Shader**: Custom URP HLSL shader `Custom/LightweightOcean` evaluating 4 directional Gerstner waves + capillary ripples, Fresnel sky reflections, Snell's window upward transparency (`Cull Off`), crest/shoreline foam, and water depth absorption synced to Python `wave_height`, `wave_period`, and `wave_direction_deg` with zero CPU mesh rebuilds.
- **New Scene (`Assets/Scenes/CoastalShowcase.unity`)**: Sunlit shallow sandy bay (`4.5 m` depth over `-11 m` sandy seabed with reef boulders and clear turquoise Gerstner ocean surface above), switchable directly from Play Mode HUD.

### D. Tabbed UI Toolkit Dashboard & Smooth Camera (`CameraOrbit.cs`, `AUVDashboard.*`)
- **Smooth Camera Orbit**: Added `SmoothDampAngle`/`SmoothDamp` transitions plus `CutawayClose`, `BowSonar`, and `ResetCamera`.
- **`1280×720` Tabbed HUD**: Top action bar (`PAUSE/RESUME`, `FOSSEN`, `PINN ONNX`, `4 FANS`, `RESET`, `HIDE`), 4 clean left drawer tabs (`GUIDANCE | OCEAN | SONAR | VIEW/RIG`), **Requested vs Actual** NED readout + 4-fan RPM array + backend `ms/step` badge, and **2 live `Painter2D` sparkline charts** (`Depth vs Target`, `Thrust vs NDO Disturbance`).

---

## 4. Verification & Visual Evidence
- **Unit Tests**: `pytest tests/test_backend.py -v` -> **16 passed** (`14` non-UDP + `2` UDP).
- **A/B Captures Verified (`1280×720`, saved in scratch artifact dir)**:
  - `v33_vehicle_comparison.png`: Side-by-side comparison (`AUV_Original_Tripo` vs `AUV_Masterwork_Cutaway` vs `AUV_Masterwork_Closed`).
  - `v33_samplescene_play.png`: Live Play Mode in open ocean `SampleScene.unity` with 6-zone cutaway, DVL beams, 4 side fans, rear prop/shroud, and clean tabbed HUD + sparklines (`218,101` tris, `12.29 ms` CPU frame time, 0 new console errors).
  - `v33_coastal_showcase.png`: Live Play Mode in `CoastalShowcase.unity` shallow sandy bay (`4.50 m` depth).

---

## 5. V3.4 Stage-by-Stage Engineering Upgrades (`v3.4-presentation-refinement`)

Built cleanly atop immutable tag `v3.3-working-baseline` (`8c77afc`):
- **Stage 0 & 1 (CAD Artwork & Materials)**: Added `512×512` brushed composite hull texture + native compressed tangent-space normal map (`_BumpMap`), hollow cupped Zone 1 transducer horns + inner projector dome, yellow-black caution chevrons, Zone 2 pill-shaped titanium VBS pressure vessel with retention saddle + CNC `IMU` + brass gimbaled DVL, Zone 3 two-tone copper/blue cells + Sony `PCM-D50` recorder bezel + `3` SubConn connectors, Zone 4 flush fairing-blended 4 side ducted fans + per-fan micro-bubbles, conical aft tail spinner + `LOD1` distance hull (`[AUVMasterworkMeshes.cs](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/animesh%20vaibhav/decoy/Assets/Scripts/AUVMasterworkMeshes.cs)`, `[AUVVisualRig.cs](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/animesh%20vaibhav/decoy/Assets/Scripts/AUVVisualRig.cs)`).
- **Stage 2 & 3 (Camera, Trail, Bubbles, Ocean)**: Added 8 smooth-damped camera modes (`Orbit`, `Follow`, `Side`, `Top`, `Rear`, `Underwater`, `Cutaway`, `Bow`) + MMB/Shift+RMB pan + Focus/Reset (`CameraOrbit.cs`); added configurable `Engineering / Cinematic / Hidden` trail styles & `12..84` dot pool length (`AUV_Telemetry_Client.cs`); upgraded GPU Gerstner ocean shader with procedural shallow caustic interference & `LOW / MED / HIGH` quality tiers (`LightweightOcean.shader`, `OceanWaveSurface.cs`).
- **Stage 4 & 5 (Backend, PINN, HUD)**: Added `"velocity"` body-speed setpoint mode (`target_vx/vy/vz`), polar ocean currents, `init_z` scene-depth spawn synchronization (`CoastalShowcase` `4.5 m`), and expanded UDP telemetry to `42f` (`168` bytes including angular rates `p,q,r`, `last_onnx_ms`, and PINN residual norm). Added 3rd live `Painter2D` chart (`Pos Err vs UKF Err`), live packet `Hz` + latency pill, environmental presets, and complete control audit table (`[docs/27_CONTROL_AUDIT_TABLE.md](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/docs/27_CONTROL_AUDIT_TABLE.md)`).
- **V3.4 Verified Benchmarks**:
  - Python Backend: `fossen: 3.562 ms/step`, `pinn: 3.958 ms/step` (`onnx_ms=0.665`, `res=0.0443`), **`17 / 17` pytest passing** (`15` non-UDP + `2` UDP).
  - Concurrent Live Play Mode (`SampleScene.unity`, `PINN ONNX`, `1280×720`): `20.2 Hz`, `cpuFrameTimeMs = 16.30 ms`, `gpuFrameTimeMs = 6.27 ms`, `triangles = 302,043`, live tracking converged to `(13.82, -8.06, 41.86)` for `(14, -8, 42)` waypoint.
  - Verified Captures: `v34_stage1_vehicle.png`, `v34_live_samplescene.png`, `v34_live_rear_view.png`, and `v34_live_coastal_fixed.png`.

## 6. Rollback Instructions
1. Immutable baseline commit & tag are preserved at `v3.3-working-baseline` (`8c77afc`), with an additional pre-V3.3 filesystem copy in `backups/v32_baseline/`.
2. Original Tripo AUV prefab remains untouched at `Assets/Prefabs/Original/AUV_Original.prefab` (and toggleable live via `HULL: TRIPO REF`).
3. Every V3.4 development stage sits as a separate clean commit on branch `v3.4-presentation-refinement`.
