# V3.6 Next Steps (Required Local User Verification)

Because the CLI execution sandbox blocks `.git/*.lock` writes, `unity.exe` subprocess launches (`Access is denied`), and loopback UDP socket tests, complete these final checks directly on your machine:

1. **Create & Commit Repair Branch**:
   ```powershell
   git checkout -b v3.6-rendering-repair
   git add -A
   git commit -m "V3.6: Forensic pink rendering recovery, URP 3.5 shaders, LOW default quality & full audit"
   ```
2. **Verify Full Python Suite Including Localhost UDP**:
   ```powershell
   pytest tests/test_backend.py -v
   ```
3. **Verify Unity Shader Recompile, Build All Scenes & Capture Screenshots**:
   - Focus the open Unity Editor window (`6000.6.3f1`) and confirm **0 errors** in the Console (specifically verifying `Custom/LightweightOcean` and `Custom/SandySeabedCaustics` compile cleanly on your `AMD Radeon 860M`).
   - Run **`MarineDigitalTwin -> V3.3 Build All Presentation Assets`** to generate `DeepUnderwater.unity` & `EngineeringInspection.unity`, wire `SimulationSessionManager` + `AUVManualInputController`, and register all 4 build scenes.
   - Start `python sota_interactive_backend.py` and enter **Play Mode** across `SampleScene`, `CoastalShowcase`, `DeepUnderwater`, and `EngineeringInspection`. Confirm zero pink objects, smooth `LOW` quality (`>= 30 FPS` @ `1280×720`), working ocean/caustics, and responsive HUD/manual controls.
