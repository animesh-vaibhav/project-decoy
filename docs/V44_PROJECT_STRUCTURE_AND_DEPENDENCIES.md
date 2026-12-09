# Project Decoy V4.4 — Project Structure, Dependency Audit & Archive Registry

---

## 1. Complete Workspace Directory Map

```text
C:\Users\KIIT\Desktop\ML JUPYTER\project decoy\
|-- README.md                                 # V4.4 master entry hub & quickstart
|-- requirements.txt                          # Python 3.10+ dependencies
|-- sota_auv_generator.py                     # Fossen 6-DOF dynamics, 9-unit propulsion, CTD & HDF5 generator
|-- sota_interactive_backend.py               # 20 Hz UKF + NDO + DO-MPC + ILOS + ONNX UDP backend (5005/5006/5007)
|-- train_pinn_nndo.py                        # Baseline ONNX PINN trainer (exports sota_pinn_nndo.onnx)
|-- train_conditioned_pinn.py                 # Cholesky/Skew/Dissipative PINN v2 trainer (exports sota_pinn_nndo_v2.onnx)
|-- train_pinn_kaggle.ipynb                   # GPU notebook trainer (retained at root for cloud reproducibility)
|-- pinn_scalers.pt                           # Baseline scaler checkpoint
|-- sota_pinn_nndo.onnx(.data)                # Baseline ONNX PINN model
|-- sota_pinn_nndo_v2.onnx(.data)             # Active conditioned ONNX PINN model (selected by default)
|-- sota_auv_dataset.h5 / .csv                # 250,000-row x 56-column physics training/evaluation dataset
|-- tests/                                    # Complete automated verification suite (test_backend, v39..v44)
|-- tools/                                    # Offline validation (validate_v42_pinn_physics.py) & Unity live runner
|-- docs/                                     # Active V4.2 & V4.4 engineering documentation + fig01..fig05 plots
|-- models/                                   # Preserved baseline/ & candidate/ ONNX snapshots
|-- archive/reference_images/                 # All 12 original Gemini engineering design schematics (preserved)
|-- Miscellaneous/historical_docs/            # Pre-V4.2 historical working notes (01_..27_, V35_..V41_)
|-- backups/                                  # Gitignored snapshots (v32_baseline/, PROJECT_DECOY_PRE_CLEANUP_PRESERVED/)
`-- animesh vaibhav/decoy/                    # Unity 6000.6.3f1 (URP 17.6.0) 3D simulation project
    |-- Assets/AUV_Telemetry_Client.cs        # Thread-safe 20Hz->60Hz UDP client & NED->Unity mapper
    |-- Assets/CameraOrbit.cs                 # Smooth orbit/follow/cutaway camera rig
    |-- Assets/Scripts/AUVVisualRig.cs        # 6-zone CAD AUV, 8 side fans, searchlights, hull fill light, bubbles
    |-- Assets/Scripts/EnvironmentLifeBuilder.cs # GPU-instanced biomes across Coastal, Normal & Deep + glimmers
    |-- Assets/Scripts/SimulationSessionManager.cs # Singleton lifecycle, scene switcher, colliders & lighting
    |-- Assets/Scripts/OceanWaveSurface.cs    # GPU Gerstner wave sync + LOW/MED/HIGH URP tiering
    |-- Assets/Scripts/V38DiagnosticHUD.cs    # F2 live runtime diagnostic overlay
    |-- Assets/UI/                            # Apple frosted dark glassmorphism UXML/USS/Controller
    |-- Assets/Shaders/                       # LightweightOcean.shader & SandySeabedCaustics.shader
    |-- Assets/Settings/                      # URP pipeline assets (PC_RPAsset, Mobile_RPAsset, SampleSceneProfile)
    |-- Assets/Scenes/                        # SampleScene, CoastalShowcase, DeepUnderwater, EngineeringInspection
    |-- Assets/Prefabs/                       # Original Tripo AUV_Original.prefab & Enhanced/ prefabs
    |-- Assets/_Recovery/ & TutorialInfo/     # Unity-tracked historical scene/template assets (GUID-safe in place)
    |-- Packages/ & ProjectSettings/          # Exact Unity 6000.6.3f1 & URP 17.6.0 package manifests
```

---

## 2. Verified Dependency Matrix

| Module / Asset Group | Direct Callers / Consumers | Verified Relocation / Preservation Decision |
| :--- | :--- | :--- |
| `sota_auv_generator.py`, `sota_interactive_backend.py`, `sota_*.onnx*`, `sota_auv_dataset.*` | `tests/test_*.py`, `tools/validate_v42_pinn_physics.py`, `train_*.py`, Unity UDP runtime | **Kept at root** — all scripts resolve via `BASE_DIR = os.path.dirname(__file__)` with zero path breakage. |
| `Gemini_Generated_Image_*.png` (12 schematics) | Historical visual design references only (`0` code/Unity/scene dependencies) | **Moved cleanly via `git mv`** -> `archive/reference_images/` (all 12 preserved). |
| `V42LiveVerify.cs` (live Unity automation) | Invoked explicitly via `unity command script run --file` | **Moved cleanly** from `animesh vaibhav/decoy/AgentScripts/` -> `tools/unity_live_verify/V42LiveVerify.cs`. |
| `01_*`..`27_*`, `V35_*`..`V41_*` docs (`94` files) | Historical changelogs & audit logs (`0` code/Unity/test imports) | **Moved cleanly via `git mv`** -> `Miscellaneous/historical_docs/` (zero broken links in active runtime). |
| `animesh vaibhav/decoy/Assets/**` | Unity `.unity` scenes, `.prefab`, `.mat`, GUID `.meta` links | **Kept intact** with 100% matched `.meta` GUIDs (prevents pink materials & missing refs). |
| `PROJECT_DECOY_PRE_CLEANUP_PRESERVED` | Git tag `@090a8f2` + `backups/PROJECT_DECOY_PRE_CLEANUP_PRESERVED/` (`605` files, `65.54 MB`) | **Verified present & untouched** prior to V4.4 edits/reorganization. |
