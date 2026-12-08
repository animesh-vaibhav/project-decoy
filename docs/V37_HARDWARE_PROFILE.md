# V3.7 Measured Hardware & Environment Profile

## Measured Host Hardware (`winreg` & `GlobalMemoryStatusEx`)

- **CPU:** `AMD Ryzen AI 7 350 w/ Radeon 860M` (`AMD64`, `16` logical CPUs)
- **GPU:** `AMD Radeon (TM) 860M Graphics`
  - Driver Version: `32.0.32029.2010`
  - Video Memory: `512 MB` dedicated carve-out + shared system memory
- **System RAM:** `31.28 GB` physical (`7.92 GB` available during final audit pass)
- **OS:** Windows

## Unity & Package Environment (`Packages/packages-lock.json`, `Library/EditorInstance.json`)

- **Unity Version:** `6000.6.3f1`
- **Active External Editor Process Observed:** `process_id: 30052`
- **Rendering Packages:**
  - `com.unity.render-pipelines.universal`: `17.6.0`
  - `com.unity.render-pipelines.core`: `17.6.0`
  - `com.unity.shadergraph`: `17.6.0`
  - `com.unity.inputsystem`: `1.20.0`
  - `com.unity.pipeline`: `1.0.1`
  - High Definition RP (`com.unity.render-pipelines.high-definition`): Not installed

## Hardware Alignment Tuning Applied

- `LOW` default quality tier (`OceanWaveSurface.gridResolution = 32`, `renderScale = 0.85f`, `shadowDistance = 30f`, `shadowCascadeCount = 2`, `msaaSampleCount = 1`).
- `m_GPUResidentDrawerMode: 0` preserved in `Assets/Settings/PC_RPAsset.asset`.
- Custom shaders rebuilt without SM 3.5+ Voronoi loops or `FRONT_FACE_SEMANTIC` to run cleanly at `#pragma target 2.0`.
