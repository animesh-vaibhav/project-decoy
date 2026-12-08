# V3.5 Next Steps (User Local Execution Checklist)

Because Unity CLI execution (`unity.exe`), localhost UDP socket binding, and `.git/index.lock` writes were blocked inside the execution sandbox, perform these final validation steps locally:

1. **Commit V3.5 Changes on Branch `v3.5-realism-interaction`**:
   ```powershell
   git status
   git add -A
   git commit -m "V3.5: Ocean caustics, persistent multi-scene, 6-DOF manual/attitude control, HUD & docs"
   ```
2. **Run Full Python Suite Including Localhost UDP Tests**:
   ```powershell
   pytest tests/test_backend.py -v
   ```
3. **Rebuild Unity Scenes & Masterwork Prefabs in Unity Editor (`Unity 6000.6.3f1`)**:
   - Open `C:\Users\KIIT\Desktop\ML JUPYTER\project decoy\animesh vaibhav\decoy` in Unity Editor.
   - Verify zero script compile errors in Console.
   - Run top menu: **`MarineDigitalTwin -> V3.3 Build All Presentation Assets`**. This updates `SampleScene`, `CoastalShowcase`, builds `DeepUnderwater` & `EngineeringInspection`, wires `SimulationSessionManager` + `AUVManualInputController`, and registers all 4 scenes in Build Settings.
4. **Live Play Mode Verification (`sota_interactive_backend.py` + Unity Play)**:
   - Start backend: `python sota_interactive_backend.py`
   - Enter Play Mode in `SampleScene.unity`.
   - Test switching across `OPEN OCEAN`, `SHALLOW SEA`, `DEEP ABYSS`, and `INSPECT LAB` while verifying UDP 5005/5006 remains `LOCKED`.
   - Test all 4 guidance modes (`POS`, `VEL`, `ORIENT RPY`, `MANUAL 6DOF` with `WASD/QE/Space` or a Gamepad), Record & Replay, and `F1` Presentation Mode.
