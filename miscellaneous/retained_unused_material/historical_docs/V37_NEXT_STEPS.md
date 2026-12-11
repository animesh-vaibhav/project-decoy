# V3.7 Operational Summary & Clean Checkpoint Guidance

All V3.7 rendering, shader, pipeline configuration, runtime safety, scene generation, and backend tests are verified and passing (`0` Unity console errors, `18/18` pytest pass, visually verified non-pink across all 6 scenes).

## To Run Live End-to-End Interactive Simulation
1. Start the Python physics / PINN ONNX backend from `C:\Users\KIIT\Desktop\ML JUPYTER\project decoy`:
   ```powershell
   python sota_interactive_backend.py
   ```
2. Open any operational scene (`SampleScene.unity`, `CoastalShowcase.unity`, `DeepUnderwater.unity`, or `EngineeringInspection.unity`) in Unity `6000.6.3f1` and press **Play**.
3. Keep Windows system Virtual Memory commit headroom healthy when recompiling Unity shaders so `UnityShaderCompiler.exe` workers have ample commit space.

## Git Checkpoint
- Branch `v3.7-rendering-reconstruction` holds the verified V3.7 changes cleanly separate from earlier baselines. Review with `git status` and commit desired tracked artifacts before merging or pushing.
