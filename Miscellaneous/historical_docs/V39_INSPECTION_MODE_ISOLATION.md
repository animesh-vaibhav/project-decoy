# V3.9 Inspection Mode Isolation Audit

**Audited Files**: `SimulationSessionManager.cs`, `AUVVisualRig.cs`, `AUV_Telemetry_Client.cs`, `sota_interactive_backend.py`

## 1. Root Causes of Pre-V3.9 Dry-Dock Instability
1. `EngineeringInspection` scene loaded at `2.2 m` depth while leaving Python simulation active (`wave_height = 0.6 m`), causing wave oscillations against position hover control.
2. `AUVVisualRig.cs` kept `showWakeBubbles = true` and `showDvlBeams = true` and enforced `>= 2–3` wake/mist particles/s even at `0 RPM`.

## 2. Clean Dry-Dock Decoupling
- `SimulationSessionManager::ApplySceneEnvironmentSettings("EngineeringInspection")` now calls `telemetryClient.SetSceneBoundaries(4f, true)` and `visualRig.SetInspectionIsolation(true)`.
- Python backend (`step()` when `self.inspection_mode == True`) zeroes angular rates/velocities (`nu = 0`, `rpy = 0`), zeroes actuator thrusts & RPMs, disables wave integration, and sets telemetry status flag bit `64` (`INSPECT LAB`).
- Unity `AUVVisualRig` suppresses `wakePs`, `fineMistPs`, `sideBubblePs`, and all 4 `DVL` laser beams when `inspectionModeIsolated == true` while keeping cutaway key lighting, variant/ghost comparison, and camera zone focusing active.

## 3. Verified Play Mode Check (`v39_engineering_inspection.png`)
- `Actual Pos = (0.00, 0.00, 2.20 m)`, `Att = (0, 0, 0)`, `Aft Prop = 0 RPM | 0%`, `4 Fans = H:0/0 V:0/0`, `BackendStep = 0.04 ms`, zero bubbles, zero DVL beams, zero visual oscillation.
