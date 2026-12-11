# Marine Digital Twin V4.2 — Setup, Execution & Troubleshooting Guide

---

## 1. Prerequisites & Environment Setup

- **OS & Target Hardware:** Windows 10/11 (tested on HP EliteBook 6 G1a, `AMD Ryzen AI 7 350`, `AMD Radeon 860M`, `32 GB RAM`).
- **Python:** Python `3.10+` with packages listed in [requirements.txt](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/requirements.txt):
  ```powershell
  pip install -r requirements.txt
  ```
- **Unity:** Unity Editor **`6000.6.3f1`** with Universal Render Pipeline `17.6.0`.

---

## 2. Step-by-Step Local Execution

### Step 1: Verify the Python Physics & Navigation Test Suite
```powershell
pytest tests/ -v
```
Expected: All `64` automated unit, physics equilibrium, shallow-water obstacle clearance, patrol/survey loop, vertical jump/sonar-up, and UDP integration tests pass without skipping.

### Step 2: Launch the Authoritative `20 Hz` Backend
From the workspace root (`C:\Users\KIIT\Desktop\ML JUPYTER\project decoy`):
```powershell
python -u sota_interactive_backend.py --controller pinn
```
*(Or omit `--controller pinn` / use `--controller fossen` to boot in pure analytical Fossen mode; both can be toggled live in the Unity dashboard.)*  
Confirm console output displays:
```text
SOTA DO-MPC Backend active (controller=pinn, dt=0.05s). Listening on UDP 5005, sending to 5006...
```

### Step 3: Launch the Unity Digital Twin
1. Open Unity Hub / Unity `6000.6.3f1` pointing to:
   `C:\Users\KIIT\Desktop\ML JUPYTER\project decoy\animesh vaibhav\decoy`
2. Open `Assets/Scenes/SampleScene.unity` (or any of the 4 scenes) and press **Play**.
3. Verify the top glassmorphism pill turns green: **`UDP 5005/5006 LOCKED`**.
4. Switch freely between scenes via **VIEW/RIG -> Environment** (`Open Ocean`, `Shallow Sea`, `Deep Abyss`, `Inspect Lab`), guidance modes (`Pos XYZ`, `Vel UVW`, `Orient RPY`, `Manual 6DOF`), or **ILOS Path** presets (`WAYPOINT`, `PATROL LOOP`, `SURVEY GRID`).
5. Press **`F1`** for clean Presentation Mode or **`F2`** to toggle the `V4.2 Diagnostic HUD`.

### Step 4: Regenerate PINN & Physics Validation Figures (Optional)
```powershell
python tools/validate_v42_pinn_physics.py
```
Outputs `fig01`–`fig05` PNG plots and `validation_metrics.json` inside `docs/visualizations/v42/`.

---

## 3. Troubleshooting Quick Reference

| Symptom | Likely Cause | Fix |
| :--- | :--- | :--- |
| Top pill stuck at `WAITING UDP` | Python backend not running or another instance holding `5005` | Check `netstat -ano \| findstr "5005 5006"` and launch a single `python -u sota_interactive_backend.py` instance. |
| Pink/magenta objects after pulling assets | Wrong URP shader or unimported shader graph/profile | Confirm URP `17.6.0` is active in Graphics/Quality Settings and reimport `Assets/Shaders/` & `Assets/Settings/SampleSceneProfile.asset`. |
| White glare disk on coastal seafloor | HDR Bloom amplification on invalid zero normals or unclamped additive lights | Verified fixed in V4.2 via `EnvironmentLifeBuilder.SanitizeNormals()`, `Bloom.clamp = 8.0`, and shader soft-shoulder light limiting. |
| AUV rotates unexpectedly after scene switch | Residual target/path state from previous scene | Click **`RESET`** on the top bar; `AUVDashboardController.ResetSimulation()` sends clean `reset_sim=true` + reverts path mode to `waypoint`. |
| Low frame rate (`< 30 FPS`) on integrated GPU | Ocean shader set to `HIGH` or editor profiler open | Set **VIEW/RIG -> Quality** to **`LOW`** (default lightweight Radeon 860M tier at `1280x720`). |
