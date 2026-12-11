# V4.0 Baseline Failure Reproduction Log

**Script**: `scratch/reproduce_v40_baseline.py` executed against clean `v4.0-dynamics-guidance-upgrade` baseline (`1b8ced7`).

---

## Quantified Reproduction Measurements

| Case ID | Scenario | Final Pos (`N, E, D`) | End Err / Last-3s Max | `max \|R, P, Y\|` (`deg`) | Fin Activity (`deg/step`, `max`) | Aft RPM | Max Sat | Observed Failure Confirmed |
| :--- | :--- | :--- | :--- | :--- | :--- | :--- | :--- | :--- |
| `1_ZERO_NOISE_EQUIL` | Still water, `wave=0`, no noise | `[0.00, 0.00, 50.00]` | `0.00 / 0.00 m` | `[0.0, 0.0, 0.0]` | `0.00 / 0.0°` | `0` | `0.02` | Clean calm baseline |
| `2_ZERO_DEFAULT_WAVES_50M_NOISY` | `wave=0.6m`, `SENSOR_NOISE` ON | `[0.00, 0.01, 50.01]` | `0.01 / 0.02 m` | `[0.4, 0.2, 0.1]` | `7.55 / 25.0°` | `73` | `0.09` | **Hover fin jitter from noise** |
| `3_SURFACE_FLOAT_WAVES_1_5M` | `init_z=0.2, tgt_z=0.15, wave=1.5` | `[1.20, -1.12, 2.28]` | `2.69 / 2.79 m` | **`[177.6, 27.2, 36.2]`** | `2.29 / 25.0°` | `-802` | `2.00` | **CAPSIZED UPSIDE DOWN** |
| `4_STORM_PRESET_50M` | Deep `50m`, `curr=-1.05/+0.70`, `wave=3m` | `[-0.03, 0.09, 49.99]` | `0.10 / 0.11 m` | `[1.2, 0.2, 3.7]` | `0.03 / 25.0°` | `504` | `0.46` | Deep storm holds (waves attenuated) |
| `5_STORM_SHALLOW_COASTAL_11M` | Shallow `4.5m`, `curr=-1.05/+0.70`, `wave=3m` | `[5.93, -1.89, 7.20]` | **`4.61 / 5.10 m`** | **`[82.4, 43.7, 179.4]`** | `1.17 / 25.0°` | `-622` | `2.00` | **SHALLOW STORM CAPSIZED** |
| `6_SHALLOW_WAYPOINT_NOISY` | Coastal `4.5m`, `target=(14,-8,4.5)`, `wave=1.4m` | `[14.04, -8.23, 4.78]` | `0.37 / 0.67 m` | **`[75.0, 29.0, 73.9]`** | `1.25 / 25.0°` | `-275` | `2.00` | **Severe shallow wave roll (`75°`)** |
| `7_WAYPOINT_SETTLING_FOSSEN` | `(18,12,42)`, `fossen`, noisy | `[17.85, 11.85, 41.79]` | `0.29 / 0.29 m` | `[2.9, 3.4, 45.8]` | `2.87 / 25.0°` | `-104` | `2.00` | Moderate arrival overshoot |
| `8_WAYPOINT_SETTLING_PINN_NOISY` | `(18,12,42)`, `pinn`, noisy | `[17.79, 11.85, 41.70]` | `0.40 / 0.56 m` | **`[3.0, 29.6, 42.8]`** | `5.55 / 25.0°` | `-46` | `2.00` | **PINN transit pitch surge `29.6°`** |
| `9_PINN_HOVER_NOISY` | Hover `50m`, `pinn`, noisy | `[0.00, 0.01, 50.01]` | `0.01 / 0.02 m` | `[0.2, 0.2, 0.1]` | **`49.69 / 25.0°`** | `-76` | `0.12` | **EXTREME FIN CHATTER (`49.69°/step`)** |
| `10_PINN_STORM_50M` | Deep `50m` storm, `pinn` | `[-0.06, 0.10, 50.01]` | `0.11 / 0.12 m` | `[1.1, 0.2, 2.7]` | `0.06 / 25.0°` | `535` | `0.45` | Steady current suppresses fin singularity |
| `11_PATROL_LOOP_NOISY` | `patrol` loop `25s` | `[8.36, 8.99, 49.80]` | `12.40 / 15.44 m` | `[13.0, 2.7, 179.3]` | `0.35 / 25.0°` | `992` | `2.00` | Sharp corner roll spikes (`13°`) |
| `12_SURVEY_GRID_NOISY` | `survey` grid `25s` | `[5.60, 8.71, 49.77]` | `16.79 / 17.42 m` | `[13.2, 2.6, 179.5]` | `0.36 / 25.0°` | `857` | `2.00` | Sharp corner roll spikes (`13.2°`) |
