# 23 — Presentation & System Audit (V3.3 Stage 0–1)

> **Audit Mode**: Read-only inspection of current workspace, Unity `SampleScene.unity`, `sota_interactive_backend.py`, ONNX models, and reference schematics. No production scene edits were made during this audit.

---

## 0. Stage 0 Baseline Measurements & Preservation State

### Repository & Rollback State
- **Git**: Not initialized (`git status` -> `fatal: not a git repository`).
- **Verified Recoverable Backup Created**: `backups/v32_baseline/` (`22` Python/doc/model files, `160` Unity `Assets/Packages/ProjectSettings` files, `27.39 MB`), verified present (`SampleScene.unity`, `sota_interactive_backend.py`, `sota_pinn_nndo.onnx`).
- **Large Files (> 50 MiB GitHub threshold)**:
  - `animesh vaibhav/sota_auv_dataset.csv`: **143.79 MB** (> 100 MB GitHub hard block)
  - `sota_auv_dataset.csv`: **57.60 MB** (> 50 MB GitHub warning)
  - `sota_auv_dataset.h5`: **53.41 MB** (> 50 MB GitHub warning)

### Measured Baseline Performance (`1280 x 720`, Play Mode + Live Python PID `30168`)
- **Unity Frame Rate**: `59.4 FPS` (`dtMs = 16.8 ms`), `allocMB = 1056 MB`, `reservedMB = 2306 MB`, `renderers = 60`, `tris = 390,070` (`349,646` from monolithic Tripo FBX).
- **Console Status**: `0` errors, `0` warnings since cursor `26`, `compilationFailed = false`.
- **Python Backend Step Time**: `80.71 ms/step` (`fossen`) / `81.42 ms/step` (`pinn`) under active system load (`21.80 / 22.79 ms/step` idle) — **exceeds 50 ms (20 Hz) budget under laptop load due to 25-sigma-point Python UKF loop**.
- **ONNX v2 Inference**: `0.2168 ms/call` (`CPUExecutionProvider`), Python traced memory peak `0.20 MB`.
- **Live Defect Observed in `v33_baseline.png`**: At `t = 1040.4 s`, `Target Depth = 50.0 m`, vehicle sat at `z = 64.07 m` with `VBS = +5.00 L` and `Load = 103%` (`ENVELOPE: EXCEEDED`) because `compute_do_mpc` added `+g_vec` (`-(W-B)`) which cancelled the VBS bladder buoyancy instead of letting VBS assist heave, while `alloc["saturation"]` falsely triggered on low-speed fin `q_dyn` or heave!

---

## 1. Detailed Audit (Items A–L)

- **A. What currently looks good**: Restored 6-zone Tripo cutaway AUV (`AUVVisualRig`) shows genuine internal PCB, battery, VBS, and motor structure; dark tactical UI Toolkit HUD (`AUVDashboard`) is crisp and non-overlapping at top/right; `OceanWaveSurface` and `Bathymetric_Seabed` provide spatial reference.
- **B. What looks unfinished**: Bottom of `control-drawer` clips the last button row (`MODEL`, `DVL`, `UKF`, `SMOOTH`) below a thick grey scrollbar; `DVL` beams look like thick neon rods; `DRFM_Sonar_Ring` is a plain wireframe ring; no `Pause/Resume` control or live telemetry sparkline graphs; `Ocean_Surface` is unseen in underwater views (`y = 0` vs `z = 50 m`).
- **C. What looks excessively simple**: Rear bubble/wake system (`Prop_Wake_Particles`) emits sparse uniform dots (`rateOverTime` low at low RPM, straight cone, no turbulence/buoyant rise); `Basalt_Formation_*` are plain stretched spheres; `Acoustic_Transponder_*` are plain yellow cylinders; `VehicleComparison.unity` uses bare default primitive plane/lighting.
- **D. Missing compared with original vehicle & references**: Clear outer pressure-hull cowling/frame transitions, recessed side-fan intake grilles (`5wzuid`, `k4sgxh`), nose transducer lens highlights inside `RhoC_Acoustic_Dome`, and subtle surface fasteners/trim rings.
- **E. Materials requiring improvement**: `Basalt_Formation_*` and `Acoustic_Transponder_*` lack surface detail/normal variation; `DVL` beams need soft additive gradient fade rather than flat solid opaque tubes; `Ocean_Surface` lacks Fresnel/specular sun glints, scrolling normal ripples, and shallow/shoreline foam options.
- **F. Lighting adjustments needed**: Cutaway shadow contrast (`Cutaway_Fill_Light`) is localized on port side while starboard/top hull can feel slightly harsh under `Directional Light` `intensity=2.0`; subtle sky/ambient trilight balance + lightweight reflection probe will give cleaner metallic/composite highlights without over-brightening.
- **G. Animations needing refinement**: Rear bubble wake needs multi-size turbulent buoyant plume tied to `aft_rpm` + `nu_r`; `CameraOrbit` preset switching (`LerpAngle`) is slightly abrupt (`4f`/`5f` un-damped linear lerp) and lacks smooth `SmoothDamp` / reset transition; HUD lacks smooth drawer/tab fade and live sparkline history.
- **H. Does the water environment feel lifeless?**: Partially — abyssal seabed has nice grid lines, but sparse `Marine_Snow`, static boulders, and no visible shallow-water/surface sunlight interaction make mid-water shots feel static; an optional **Coastal / Shallow-Water Presentation Scene** (`z = 2..15 m` over sunlit sandy seabed with scrolling wave normals, Fresnel, sun glints, and shore foam) will showcase waves and sunlight directly.
- **I. Does the dashboard look professional?**: Good foundation (UI Toolkit dark glass), but needs grouped/tabbed drawer organization (eliminating scroll clipping at `1280×720`), `Pause/Resume` + `Start`, **Requested vs. Actual** dual telemetry columns, lightweight `Painter2D` live sparkline graphs (depth/error, thrust, NDO disturbance), backend latency readout, and concise tooltips.
- **J. Does every dashboard control actually work?**: Audited across `AUVDashboard.uxml` -> `AUVDashboardController.cs` -> `AUV_Telemetry_Client.cs` -> `sota_interactive_backend.py`:
  - **Working**: `Target X/Y/Z`, `Current u_c/v_c`, `Wave H_s/T_w/Dir`, `Ext. Force X/Y`, `Temp`, `Salinity`, `DRFM Freq/Range/Speed`, `FOSSEN`/`PINN ONNX`, `SIDE FANS`, `RESET`, `CHASE/PORT/TOP/ORBIT`, `MODEL` variant, `DVL`, `UKF`, `RAW/SMOOTH`.
  - **Missing / Buggy**: No `Pause/Resume` control; `VBS` fights `compute_do_mpc` `+g_vec` as observed in `v33_baseline.png`; `1280×720` crops the bottom variant buttons inside `control-drawer`.
- **K. Negligible-performance-impact improvements**: Tabbed/collapsible HUD + `Painter2D` sparklines (~`0.2 ms`), `CameraOrbit` `SmoothDamp`, thin transparent DVL beams, custom lightweight shader/material wave normals + Fresnel, UKF `_ukf_fx` optimization (actually **improves** Python CPU by ~3–5x!).
- **L. Performance/regression-risk improvements**: High-poly hull subdivision (`349k` tris already high — do NOT duplicate heavy Tripo meshes in active scene), real-time planar reflections or shadow-casting point lights (avoid on Radeon iGPU), heavy post-processing DOF/MotionBlur (avoid), large particle counts > 500 (avoid).

---

## 2. Ranked Improvement Plan

| Priority | Improvement | Visual Benefit | Eng. Benefit | Perf Impact | Reversibility |
|---|---|---|---|---|---|
| **P0** | Fix `compute_do_mpc` VBS/+`g_vec` cancellation & UKF `_ukf_fx` speed (`< 20 ms/step`) | Eliminates false `ENVELOPE EXCEEDED` & `64m` sink | High (fixes depth hold & 20 Hz real-time margin) | **+3x Python speedup** | High (isolated backend diff) |
| **P1** | Tabbed `1280×720`-clean UI Toolkit HUD + `Pause/Resume` + `Painter2D` graphs + Req/Actual + Latency | Major professionalism jump | High (100% control audit & zero clipping) | Negligible (`< 0.3 ms`) | High (`Assets/UI/`) |
| **P2** | Realistic multi-size turbulent rear bubbles + velocity/current-driven wake (prototype scene first) | High underwater liveliness | Medium (driven by `aft_rpm` & `nu_r`) | Low (`< 250` unlit particles) | High (`Prop_Wake_Particles`) |
| **P3** | Vehicle detail & material polish (recessed side-fan cowlings, nose transducer array accents, balanced PBR) | High close-up credibility | Medium (reuses Tripo + modular parts) | Negligible | High (separate prefabs) |
| **P4** | Lightweight Ocean Liveliness (Gerstner/normal-scroll shader w/ Fresnel & sun glints) + Optional Coastal Shallow-Water Scene | High environmental richness | Medium (synced to Python wave params) | Low (single shader, no planar refl.) | High (separate scene + shader) |
| **P5** | Lighting & Camera/Animation polish (`SmoothDamp` presets, reflection probe, subtle directional rim) | Clean premium feel | Low–Medium | Negligible | High |
| **P6** | GitHub publication-readiness prep (`.gitignore`, LFS/external dataset manifest, no secrets/paths) | High repo hygiene | High | None | N/A |
