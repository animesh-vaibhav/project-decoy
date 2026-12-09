# V4.1 Final Verification Checklist

**Branch**: `v4.1-architecture-navigation-visual-upgrade`  
**Unity Target**: `6000.6.3f1` / `URP 17.6.0` (AMD Ryzen AI 7 350 / Radeon 860M / 32 GB RAM)  
**Test Command**: `pytest tests/test_backend.py tests/test_v39_matrix.py tests/test_v40_matrix.py tests/test_v41_matrix.py -v`  
**Verified Result**: **56 passed, 0 failed, 0 skipped (94.07 s)**

## Verification Matrix Across Directives

| # | Directive Area | Verification Evidence | Status |
|---|---|---|---|
| 1 | Git Preservation & Reversibility | Branched cleanly from V4.0 (`f4756b5`) with staged commits `293651d`, `ebd88fe`, `81ae658`, final commit | **Verified** |
| 2 | Shallow-Sea Bathymetry & Reef Navigation | `test_v41_shallow_navigation_terrain_and_reef_clearance[terrain_cfg0..3]` (`0` seabed hits across `4.8m/11m`, sloping `-0.14`, uneven terrains + reef push) | **Verified** |
| 3 | Storm Recovery & Transit/Hold Separation | `test_v41_shallow_storm_recovery_and_current_reversal[fossen, pinn]` + `test_v40_shallow_coastal_and_surface_wave_stability` | **Verified** |
| 4 | Dry Mass Preservation & Propulsion Authority | `MASS_DRY == 165.0 kg` preserved; `MAX_AFT_RPM = 2500.0`, `SIDE_FAN_PER_UNIT_MAX = 52.0 N` (`294.2 N` sway/heave) | **Verified** |
| 5 | Symmetrical 8 Side Thrusters + Aft Prop | `4x90°x2` at `[+-0.42, +-0.215, +-0.215]`, zero centroid bias, `rank(B9)=6`, `cond(B9)=2.38`, Unity pod parity | **Verified** |
| 6 | Propulsion-Dependent Bubble Stream | Rate/speed scaled by `|RPM/max|^1.35`, suppressed at idle & in `EngineeringInspection` | **Verified** |
| 7 | Optional Vertical Sonar-Up (`+90°`) Mode | Singularity-free quaternion kinematics (`q_bn`), `R_bn[2,0] < -0.96`, `0.14–0.30 m` HOLD + dashboard `SONAR-UP VERT` button + live screenshot `v41_vertical_sonar_up.png` | **Verified** |
| 8 | Diffused Internal LED Lighting Redesign | Removed bare interior point light; installed `Interior_LED_Channel_Top/Keel/Ring` + interior readability verified in `v41_inspection_clean.png` | **Verified** |
| 9 | Downward Searchlight Surface/Seabed Spot | Repositioned downward cone `(0, -0.35, 0.70)`, added URP `_ADDITIONAL_LIGHTS` pixel loops to Ocean & Caustic Seabed shaders (`v41_coastal_searchlight_clean.png`) | **Verified** |
| 10 | Distinct Underwater Environments | Coastal reefs/kelp/fish (`70 FPS`), Normal pelagic, Deep abyssal vents (`57 FPS`) | **Verified** |
| 11 | Original Solid + Working Ghost Swap | Original Tripo reference renders solid; operational rig switches to cached translucent `operationalGhostMat` (`v41_coastal_ghost_dvl_searchlight.png`) | **Verified** |
| 12 | Rigid Root DVL Attachment | `DVL_4Beam_Emitter` parented to `AUV_Digital_Twin` root across all hull & ghost modes (`DvlAttached=True`) | **Verified** |
| 13 | 60 Hz Smooth Interpolated Pose & Vectors | Timestamp-bounded `20 Hz -> 60 Hz` pose interpolation (`useRawPose = false` default) + `LateUpdate` XYZ vector sync | **Verified** |
| 14 | Daytime Coastal Backdrop (Inspection Only) | `EnsureInspectionDaytimeBackdrop` strictly scoped inside `EngineeringInspection` (`v41_inspection_clean.png`, destroyed on underwater load) | **Verified** |
| 15 | Unity Script Compile & Zero Leaks | Unity C# compilation clean (`compilationFailed: false, errors: []`), zero lingering Unity/backend background tasks at handoff | **Verified** |
| 16 | Performance & Hardware Budget | `< 6.0 ms` CPU backend step (`0.19–0.36 ms` ONNX CPU), `57–70 FPS` across live scenes on EliteBook Radeon 860M | **Verified** |
| 17 | Complete V4.1 Documentation Set | All `19` `docs/V41_*.md` files authored and committed | **Verified** |
