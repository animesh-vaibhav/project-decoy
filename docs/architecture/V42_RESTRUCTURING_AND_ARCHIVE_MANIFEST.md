# Marine Digital Twin V4.2 — Repository Restructuring & Archive Manifest

---

## 1. Non-Destructive Cleanup Policy

All moves in V4.2 Stage 8 were executed **only after** full-repository dependency tracing (`rg`) across Python scripts, Unity C# source, `.unity` scenes, `.prefab` files, `.mat`/`.asset` serialized assets, `.meta` files, and `pytest` suites:

- **Zero deletions** of datasets (`sota_auv_dataset.h5`, `sota_auv_dataset.csv`), baseline/candidate models (`sota_pinn_nndo.onnx`, `sota_pinn_nndo_v2.onnx`, `pinn_scalers.pt`, `models/`), historical baselines (`backups/v32_baseline/`, Git tags), original Unity `AUV_Original.prefab` / `Assets/AUV_Model/`, or historical `Gemini_Generated_Image_*.png` reference art.
- All moved Git-tracked files used `git mv` to preserve history; all moved untracked files preserve content intact.

---

## 2. File Relocation Ledger

| Old Path | New Path | Dependency Check Result | Rationale |
| :--- | :--- | :--- | :--- |
| `Gemini_Generated_Image_5wzuid5wzuid5wzu.png` | `archive/reference_images/Gemini_Generated_Image_5wzuid5wzuid5wzu.png` | Zero code/Unity/scene references | Declutter project root while preserving design blueprint |
| `Gemini_Generated_Image_6zzqv16zzqv16zzq.png` | `archive/reference_images/Gemini_Generated_Image_6zzqv16zzqv16zzq.png` | Zero code/Unity/scene references | Declutter root (primary Tripo cutaway schematic) |
| `Gemini_Generated_Image_dbj2y0dbj2y0dbj2 (1).png` | `archive/reference_images/Gemini_Generated_Image_dbj2y0dbj2y0dbj2 (1).png` | Zero code/Unity/scene references | Declutter root (VBE station-keeping diagram) |
| `Gemini_Generated_Image_dbj2y0dbj2y0dbj2.png` | `archive/reference_images/Gemini_Generated_Image_dbj2y0dbj2y0dbj2.png` | Zero code/Unity/scene references | Declutter root (6-zone engineering spec) |
| `Gemini_Generated_Image_k4sgxhk4sgxhk4sg.png` | `archive/reference_images/Gemini_Generated_Image_k4sgxhk4sgxhk4sg.png` | Zero code/Unity/scene references | Declutter root (multi-axis orthographic view) |
| `Gemini_Generated_Image_n3q8txn3q8txn3q8 (1).png` | `archive/reference_images/Gemini_Generated_Image_n3q8txn3q8txn3q8 (1).png` | Zero code/Unity/scene references | Declutter root (elongated dual-VBS cutaway) |
| `Gemini_Generated_Image_n3q8txn3q8txn3q8 (2).png` | `archive/reference_images/Gemini_Generated_Image_n3q8txn3q8txn3q8 (2).png` | Zero code/Unity/scene references | Preserved non-destructively inside archive |
| `Gemini_Generated_Image_oj5v3noj5v3noj5v.png` | `archive/reference_images/Gemini_Generated_Image_oj5v3noj5v3noj5v.png` | Zero code/Unity/scene references | Declutter root (extended auxiliary tanks schematic) |
| `Gemini_Generated_Image_pqu3rgpqu3rgpqu3.png` | `archive/reference_images/Gemini_Generated_Image_pqu3rgpqu3rgpqu3.png` | Zero code/Unity/scene references | Declutter root (operational dynamics 4-panel blueprint) |
| `Gemini_Generated_Image_q54iyiq54iyiq54i.png` | `archive/reference_images/Gemini_Generated_Image_q54iyiq54iyiq54i.png` | Zero code/Unity/scene references | Declutter root (translucent multi-axis schematic) |
| `Gemini_Generated_Image_qr9mauqr9mauqr9m.png` | `archive/reference_images/Gemini_Generated_Image_qr9mauqr9mauqr9m.png` | Zero code/Unity/scene references | Declutter root (unlabeled cutaway variant) |
| `Gemini_Generated_Image_t0j2pkt0j2pkt0j2.png` | `archive/reference_images/Gemini_Generated_Image_t0j2pkt0j2pkt0j2.png` | Zero code/Unity/scene references | Declutter root (38-callout zone cross-section) |
| `animesh vaibhav/decoy/AgentScripts/V42LiveVerify.cs` | `tools/unity_live_verify/V42LiveVerify.cs` | Ephemeral `unity command script run` helper; no runtime/Assets refs | Keep Unity project root spotless; co-locate verification tooling under `tools/` |

---

## 3. Preserved Root Runtime Assets (Verified Required in Place)

- **Python Backend & Generators:** `sota_interactive_backend.py`, `sota_auv_generator.py` (`tests/` and Unity workflows resolve from root)
- **Active ML & Data Artifacts:** `sota_pinn_nndo.onnx(.data)`, `sota_pinn_nndo_v2.onnx(.data)`, `pinn_scalers.pt`, `sota_auv_dataset.h5`, `sota_auv_dataset.csv`, `train_pinn_nndo.py`, `train_conditioned_pinn.py`, `train_pinn_kaggle.ipynb` (`BASE_DIR` relative lookups preserved with zero risk)
- **Baseline Archives:** `backups/v32_baseline/`, `models/baseline/`, `models/candidate/`, Git tag `v4.1-preserved-baseline`
- **Unity Project Hierarchy:** `animesh vaibhav/decoy/Assets/**` preserved with 100% matched `.meta` files and scene/prefab GUIDs.
