# V4.0 Changelog (`v4.0-dynamics-guidance-upgrade`)

## Commit `d0dbc75` — Python Physics, 8-Fan Allocation, Braking FSM & Bounded PINN
- **`sota_auv_generator.py`**: Fixed `compute_wave_velocity_and_forces` `m_roll` beam lever (`0.28 * DIAMETER`), aligned symmetric `VERT_FAN_POSITIONS` (`[±0.42, ±0.22, ∓0.21]`), implemented `8fan` roll/pitch priority clipping, added low-flow `fin_flow_authority` blend.
- **`sota_interactive_backend.py`**: Implemented 6-state Mission State Machine (`IDLE`, `PATH_FOLLOWING`, `APPROACH`, `CAPTURE`, `HOLD`, `RECOVERY`) in `flags` bits `8..10`; added braking speed curve, continuous Patrol/Survey segment lookahead, overshoot-safe waypoint return (`along_overshoot > -0.25 -> atan2(err_pos[1], err_pos[0])`), filtered diagonal-residual PINN integration, and `140°/s` fin servo rate cap.

## Commit `f763d46` — Unity 8-Fan Visuals, Concealed Lighting & Dashboard Integration
- **`AUVVisualRig.cs`**: Built all 4 vertical shoulder/bilge ducted fan pods (`Vert_Port_Fwd_Fan`, `Vert_Port_Aft_Fan`, `Vert_Stbd_Fwd_Fan`, `Vert_Stbd_Aft_Fan`) alongside the 4 equatorial pods (`8/8` total), added concealed interior LED channel strip/ring (`Interior_LED_Channel_Top/Ring`), twin forward spotlights (`Bow_Headlight_Port/Stbd`), broad underside seabed spot (`Ventral_Seabed_Light`), dorsal `Dorsal_Searchlight`, calmed flashing strobe/PCB LEDs, recessed `Cutaway_Fill_Light` to remove specular mirror glare, and suppressed DVL/sonar/bubbles during `EngineeringInspection`.
- **`AUV_Telemetry_Client.cs`**: Decoded `missionState` from `(rawEnvelopeFlags >> 8) & 7` and passed `vertFanRpms` to `AUVVisualRig`.
- **`SimulationSessionManager.cs`**: Smoothed `ndoDisplayVec` (`> 5.0 N` outside hull) eliminating orange noise whipping, and elevated compact world triad `+0.58 m` above dorsal fairing.
- **`AUVDashboard.uxml` & `AUVDashboardController.cs`**: Added `MARINE DIGITAL TWIN V4.0` header, live mission-state status pill (`HOLD`/`APPROACH`/etc.), full `4H | 4V` fan telemetry readout, Searchlight toggle, Intensity slider (`0.2..2.0x`), and `STEALTH` / `EXPLORE` / `INSPECT` lighting presets.
