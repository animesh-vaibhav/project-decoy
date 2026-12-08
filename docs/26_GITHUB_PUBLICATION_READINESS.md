# V3.3 OPERATING GUIDE & GITHUB PUBLICATION READINESS REPORT

## 1. Quick User Operating Guide (Running the Twin)
1. **Start the Python 6-DOF Physics Backend**:
   ```powershell
   cd "C:\Users\KIIT\Desktop\ML JUPYTER\project decoy"
   python sota_interactive_backend.py
   ```
   - Opens UDP receive on port `5005` and transmits `148`-byte (`37f`) live telemetry to Unity on port `5006` at `20 Hz` (`~3.6–3.9 ms/step`).
2. **Start Unity Simulation**:
   - Open `animesh vaibhav/decoy/Assets/Scenes/SampleScene.unity` in Unity `6000.6.3f1` and press **Play**.
   - Top bar confirms **`UDP 5005/5006 LOCKED`** + real-time latency (`ms/step`).
3. **Interactive Controls (`1280×720` Tabbed HUD)**:
   - **Top Bar**: `PAUSE/RESUME`, switch `FOSSEN` vs `PINN ONNX`, toggle `4 FANS: ON/OFF`, `RESET`, or `HIDE`.
   - **Guidance Tab**: Move Target North/East/Depth (`X, Y, Z`) or click `ORIGIN 50m`, `PATROL 14,-8,42`, `SURVEY 12m`.
   - **Ocean Tab**: Inject ocean current `(u_c, v_c)`, disturbance forces `(Fx, Fy)`, Gerstner `Wave Height / Period / Direction`, and seawater `Temperature / Salinity`.
   - **Sonar Tab**: Tune DRFM acoustic decoy ping frequency (`kHz`), phantom range (`m`), and phantom speed (`m/s`).
   - **View/Rig Tab**: Smooth camera presets (`CHASE`, `CUTAWAY`, `PORT`, `BOW`, `TOP`, `ORBIT`, `RESET CAM`; right-drag viewport to orbit, scroll to zoom), cycle `HULL: CUTAWAY / CLOSED / TRIPO REF`, toggle `DVL`, `UKF`, `DOTS`, `SMOOTH/RAW`, and switch live between **`OPEN OCEAN (50m)`** (`SampleScene`) and **`COASTAL BAY`** (`CoastalShowcase`).

---

## 2. GitHub Publication Readiness Audit

> [!IMPORTANT]
> Git is not currently initialized in this directory (`git push` was NOT executed). Below is the complete pre-push checklist before running `git init` and pushing to a remote repository.

### A. Large-File Size Audit (GitHub `50 MiB` Warning / `100 MiB` Hard Block)
The following three local training datasets exceed GitHub limits and are now excluded by [`.gitignore`](file:///C:/Users/KIIT/Desktop/ML JUPYTER/project%20decoy/.gitignore):
| File Path | Size | Action Needed Before Push |
|---|---|---|
| `animesh vaibhav/sota_auv_dataset.csv` | `143.79 MB` (> 100 MiB hard block) | Excluded via `*.csv` in `.gitignore` (host via Releases / Kaggle / LFS if needed) |
| `sota_auv_dataset.csv` | `57.60 MB` (> 50 MiB warning) | Excluded via `*.csv` in `.gitignore` |
| `sota_auv_dataset.h5` | `53.41 MB` (> 50 MiB warning) | Excluded via `*.h5` in `.gitignore` |

### B. Repository Hygiene & Secrets Check
- **Added `.gitignore`**: Excludes `Library/`, `Temp/`, `Obj/`, `Logs/`, `UserSettings/`, `builds/`, `backups/`, `__pycache__/`, `.pytest_cache/`, and large datasets (`*.csv`, `*.h5`, `*.npz`).
- **ONNX Model Size**: `sota_pinn_nndo.onnx` (and `.onnx.data` if separate) is small and safe for standard Git tracking.
- **Unity `Library/` Folder**: Note that `animesh vaibhav/decoy/Library/` is properly ignored by `**/[Ll]ibrary/` so collaborators cleanly regenerate it on first Unity open.
- **Secrets / Personal Paths**: Verified runtime code (`sota_interactive_backend.py`, `sota_auv_generator.py`, and all C# scripts under `Assets/`) uses relative paths / localhost `127.0.0.1` UDP with zero API tokens, passwords, or private credentials.
- **Preserved Artifacts**: `Assets/Prefabs/Original/AUV_Original.prefab` remains intact alongside the V3.3 bespoke Masterwork prefabs (`AUV_Masterwork_4SideFans.prefab`, `AUV_Masterwork_Base.prefab`).
- **Verified Automated Tests**: Run `pytest tests/test_backend.py -v` before tagging a release (`16 / 16` passing at V3.3 sign-off).
