# V3.5 Dashboard & Interaction Functionality

Implemented across [AUVDashboard.uxml](../animesh%20vaibhav/decoy/Assets/UI/AUVDashboard.uxml), [AUVDashboard.uss](../animesh%20vaibhav/decoy/Assets/UI/AUVDashboard.uss), and [AUVDashboardController.cs](../animesh%20vaibhav/decoy/Assets/UI/AUVDashboardController.cs).

## Top Action Bar
- **Live Status**: `UDP 5005/5006 LOCKED` / `WAITING` / `REPLAY (N frames)`, Operating Envelope pill (`NOMINAL`, `WEATHERVANE`, `EXCEEDED`, `PAUSED`), Packet Hz & Backend ms/step.
- **Controls**: `PAUSE/RESUME`, `FOSSEN` vs `PINN ONNX`, `4 FANS: ON/OFF`, `REC` (up to 1200 frames / ~60s at 20 Hz), `REPLAY`, `F1: PRES` (Presentation Mode toggle), `RESET`, and `HIDE` drawer.

## Control Drawer Tabs
1. **GUIDANCE**:
   - Mode buttons: `POS (XYZ)`, `VEL (UVW)`, `ORIENT (RPY)`, `MANUAL 6DOF`.
   - Bi-directionally synced `Slider <-> FloatField` direct numeric entry (`num-target-x/y/z`, `num-vel-x/y/z`, `num-att-roll/pitch/yaw`).
   - Quick level/zero attitude presets and Manual virtual nudge buttons (`SURGE+/-`, `PORT/STBD`, `YAW L/R`, `ASCEND/DIVE`, `ALL STOP`) alongside Keyboard/Gamepad live status banner.
   - Mission Waypoints (`ORIGIN 50m`, `PATROL 14,-8,42`, `SURVEY 12m`).
2. **OCEAN**:
   - Presets: `CALM SEA`, `MOD SWELL`, `STORM`.
   - Bi-directionally synced **Polar Current** (`Speed m/s` + `Bearing deg`) and Cartesian (`Vx/Vy`), external disturbance forces (`Fx/Fy`), Airy waves (`H_s`, `T_w`, `Dir`), Temperature, and Salinity.
3. **SONAR**:
   - DRFM decoy ping frequency (`12–38 kHz`), phantom range (`400–2500 m`), and phantom radial speed (`-10..10 m/s`).
4. **VIEW/RIG**:
   - 8 Camera presets + `FOCUS` + `RESET`.
   - **4-Scene Switcher**: `OPEN OCEAN`, `SHALLOW SEA`, `DEEP ABYSS`, `INSPECT LAB`.
   - **6-Zone Hardware Inspector**: `1:BOW`, `2:VBS/DVL`, `3:4-FANS`, `4:PCM/IMU`, `5:X-FINS`, `6:PROP` highlighting 3D ring callouts and hardware descriptions.
   - Trail style (`ENG/CINE/OFF`) & dot count, Wake Bubbles, 3D Engineering Vectors (NED triad + Velocity + NDO), Hull Cutaway/Closed/Tripo toggle, DVL beams, UKF marker, Smooth/Raw toggle, and Quality Tier (`LOW/MED/HIGH`).

## Right Telemetry Panel
- Requested vs Actual kinematics, 5-unit RPM breakdown (`Aft Prop` + `PF/PA/SF/SA`), VBS bladder volume & 3-axis thrust, NDO disturbance estimate, CTD $(\rho, c, \text{alt})$, PINN latency & residual, plus 3 live Painter2D sparklines (`Depth vs Target`, `Thrust vs NDO`, `Pos Err vs UKF Err`).
