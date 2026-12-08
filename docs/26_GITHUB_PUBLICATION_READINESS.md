# V3.3 OPERATING GUIDE & GITHUB PUBLICATION READINESS REPORT

## 1. Quick User Operating Guide (Running the Twin)
1. **Start the Python 6-DOF Physics Backend**:
   ```powershell
   cd "C:\Users\KIIT\Desktop\ML JUPYTER\project decoy"
   python sota_interactive_backend.py
   ```
   - Opens UDP receive on port `5005` and transmits `168`-byte (`42f`) live telemetry to Unity on port `5006` at `20 Hz` (`~3.6–4.0 ms/step`).
2. **Start Unity Simulation**:
   - Open `animesh vaibhav/decoy/Assets/Scenes/SampleScene.unity` in Unity `6000.6.3f1` and press **Play**.
   - Top bar confirms **`UDP 5005/5006 LOCKED`** + real-time frequency & latency (`20 Hz | ~5 ms`).
3. **Interactive Controls (`1280×720` Tabbed HUD)**:
   - **Top Bar**: `PAUSE/RESUME`, switch `FOSSEN` vs `PINN ONNX`, toggle `4 FANS: ON/OFF`, `RESET`, or `HIDE`.
   - **Guidance Tab**: Toggle `POS HOLD (XYZ)` vs `VEL TRACK (UVW)`, set target position or body velocities, or click mission waypoints.
   - **Ocean Tab**: Click `CALM / MOD SWELL / STORM`, inject currents `(u_c, v_c)`, disturbance forces `(Fx, Fy)`, waves, and CTD water properties.
   - **Sonar Tab**: Tune DRFM acoustic decoy ping frequency (`kHz`), phantom range (`m`), and phantom speed (`m/s`).
   - **View/Rig Tab**: Smooth camera presets (`ORBIT`, `FOLLOW`, `SIDE`, `TOP`, `REAR`, `UNDER`, `CUTAWAY`, `BOW`, `FOCUS`, `RESET`; RMB orbit, MMB/Shift+RMB pan, scroll zoom), configure `TRAIL: ENG/CINE/OFF` & dot length, toggle `BUBBLES`, `DVL`, `UKF`, `QUAL: LOW/MED/HIGH`, cycle `HULL: CUTAWAY / CLOSED / TRIPO REF`, and switch live between **`OPEN OCEAN (50m)`** and **`COASTAL BAY`**.

---

## 2. GitHub Publication Readiness Audit

> [!IMPORTANT]
> Local Git repository is active on branch `v3.4-presentation-refinement` anchored to immutable tag `v3.3-working-baseline` (`8c77afc`). **`git push` has NOT been executed.** Below is the pre-push verification status.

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
