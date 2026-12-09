# V3.6 Final Verification Matrix

## Verification Ledger
| Category | Check / Command | Outcome | Honest Status |
| :--- | :--- | :--- | :--- |
| **Material & Texture GUID Audit** | `forensic_audit_v36.py` (`57` `.mat` files) | `0` broken shader/texture refs | **Confirmed / Fixed** |
| **Built-in Default Material Leak Audit** | Scene/prefab GUID scan (`0000000000000000f000000000000000`) | `0` `Default-Material`/`Default-Particle`/`Default-Line` refs | **Confirmed** |
| **Scene Integrity Scan** | `audit_deps_and_hw.py` (`SampleScene`, `CoastalShowcase`, `VisualLab/*`) | `0` missing scripts; `176`/`183` MeshRenderers valid | **Confirmed** *(2 new scenes awaiting Editor build)* |
| **Unity C# Runtime & Editor Compilation** | Unity `6000.6.3f1` Roslyn `csc.dll` (`verify_unity_cs.py`) | `EXIT 0`, `0` errors (`Runtime` + `Editor`) | **Verified** |
| **UI Toolkit & UDP JSON Contract** | `check_ui_contracts.py` | `147` UXML IDs, `0` missing USS classes, `32` JSON keys matched | **Verified** |
| **Python Backend Test Suite (`not udp`)** | `pytest tests/test_backend.py -v -k "not udp"` | **16 passed, 2 deselected** in `15.78s` | **Verified** |
| **Backend & ONNX Benchmark (`20 Hz`)** | `profile_backend_v36.py` (`AMD Ryzen AI 7 350`) | Fossen `3.77 ms` (`148.2 MB`), PINN `4.12 ms` (`ONNX 0.30 ms`, `150.9 MB`) | **Verified** |
| **Live Loopback UDP Socket Tests** | `pytest tests/test_backend.py -v` | `2` failed (`0 == 2` packets received due to sandbox block) | **Not Tested Outside Sandbox** |
| **Live Unity GPU Render & Play Mode Screenshots** | Unity `6000.6.3f1` / `unity.exe` | Blocked in sandbox (`unity.exe` `Access is denied`) | **Not Tested** |
| **Git `v3.6-rendering-repair` Branch/Commit** | `git checkout -b v3.6-rendering-repair` | Blocked in sandbox (`.git/refs/...lock` `Permission denied`) | **Not Tested** |
