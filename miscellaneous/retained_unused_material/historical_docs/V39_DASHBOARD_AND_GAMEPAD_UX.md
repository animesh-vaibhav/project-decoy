# V3.9 Dashboard, Dual Virtual Joysticks & Logical Reset Controls

**Modified Files**: `AUVDashboard.uxml`, `AUVDashboard.uss`, `AUVDashboardController.cs`, `AUVManualInputController.cs`

## 1. Layout & Readability Improvements (`1280x720`)
- Increased glassmorphic drawer readability (`11–14 px` labels, numeric telemetry, and headers; `342 px` / `344 px` drawers preserving unobstructed center viewport).
- Added **`MODE: ENG / SHOW`** top-bar button (`btn-ui-mode`) to hide/restore telemetry graphs cleanly during showcase presentations.

## 2. Dual Virtual Joysticks (`BindVirtualJoystick`)
- Integrated directly into `MANUAL 6DOF` (`pane-manual-sliders`):
  - **Left Stick (`L-STICK: SURGE / SWAY`)**: Controls normalized `manual_surge` (`Y`) and `manual_sway` (`X`).
  - **Right Stick (`R-STICK: YAW / HEAVE`)**: Controls normalized `manual_yaw` (`X`) and `manual_heave` (`Y`).
  - Features pointer capture across drags, circular unit clamping (`R = 42 px` visual throw), `0.08` radial deadzone, auto-switch into `manual` guidance on drag, and automatic release-to-neutral (`0, 0`) on pointer release or mode exit.

## 3. ILOS Path, Actuator & Logical Reset Controls
- **Path & Propulsion Bar**: `WAYPOINT`, `PATROL LOOP`, `SURVEY GRID`, and `CFG: 8-FAN / 4-FAN`.
- **Logical Resets**: `RST POSE` (full state & trail reset), `SURFACE 0m` (commands surface flotation altitude), `LEVEL RPY` (zeroes Roll/Pitch/Yaw attitude targets), and `ALL NEUTRAL` (zeroes virtual joysticks, manual sliders, and velocity setpoints cleanly).
