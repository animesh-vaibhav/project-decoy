# Project Decoy V5.0 — Installation Guide (`docs/INSTALLATION_GUIDE.md`)

## 1. Tested Target Hardware
- **OS:** Windows 11 (local execution)
- **CPU / iGPU:** `AMD Ryzen AI 7 350` + `AMD Radeon 860M` (integrated graphics)
- **RAM:** `32 GB` (no paid packages or discrete GPU required)

## 2. Python Backend Setup (`3.10+`, tested on `3.12.10`)
1. From the repository root (`project decoy/`), install backend dependencies:
   ```powershell
   pip install -r backend/requirements.txt
   ```
2. *(Optional editable package install)*:
   ```powershell
   pip install -e backend/
   ```
3. Verify installation by running the test suite:
   ```bat
   scripts\run_tests.bat
   ```

## 3. Unity Frontend Setup
1. Install **Unity Hub** and **Unity `6000.6.3f1`** (with `URP 17.6.0` packages resolved automatically from `frontend/unity/Packages/manifest.json`).
2. In Unity Hub, click **Add -> Add project from disk** and select `frontend/unity/`.
3. Open `Assets/Scenes/SampleScene.unity`.

## 4. Launch Order
1. Terminal 1: `scripts\run_backend.bat pinn`
2. Unity Editor: Press **Play** and verify the top bar displays `UDP 5005/5006 LOCKED` in green.
