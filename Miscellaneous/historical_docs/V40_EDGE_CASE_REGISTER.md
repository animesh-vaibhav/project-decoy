# V4.0 Edge-Case Register

| Edge Case | Expected Behavior | Observed Result | Status |
| :--- | :--- | :--- | :---: |
| Calm zero-input hover | `0` Aft prop RPM, `0` 4H fan RPM, `< 0.02 m` drift | `< 0.01 m` horiz, `0.00` prop RPM | **PASS** |
| Full +/-1.0 manual surge | Straight trajectory, `< 2°` roll/yaw, no spin | `< 2.0°` roll/yaw, `|u| > 1.8 m/s` | **PASS** |
| Pure `+1.2 m/s` lateral sway | Constant depth without pitch coupling | Depth span `< 0.15 m`, `v > 1.05 m/s` | **PASS** |
| Waterline `1.5 m` surface waves | Upright flotation, no drone-like air leap | `max|roll| = 3.8°`, `min_z >= -0.02 m` | **PASS** |
| Shallow coastal `4.5 m` severe storm | Upright tracking without seabed strike | `max|roll| = 18.6°` (< 30° limit) | **PASS** |
| High-speed dive to `11 m` seabed | Solid arrest at `11.0 - 0.17 = 10.83 m` | `z <= 10.8301 m`, `SEABED CONTACT` flag | **PASS** |
| Storm -> Calm transition recovery | Settles `< 0.35 m` & `< 4°` within `10 s` | Verified in `test_v40_storm_escalation_and_recovery` | **PASS** |
| PINN/ONNX noisy hover | Zero erratic fin chatter (`< 0.5°/step`) | **`0.00°/step`** post-fix vs `49.69°/step` | **PASS** |
| `EngineeringInspection` under storm payload | Static `0 RPM`, zero bubbles, zero DVL beams | Verified in `v40_engineering_inspection.png` | **PASS** |
| Duplicate controller / scene-switch leak | Single UDP bind, persistent `SimulationSessionManager` | Verified `SampleScene -> Coastal -> Inspect` | **PASS** |
