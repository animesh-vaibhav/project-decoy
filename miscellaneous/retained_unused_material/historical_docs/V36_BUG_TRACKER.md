# V3.6 Bug Tracker

| ID | Issue | Status | Resolution / Evidence |
| :--- | :--- | :--- | :--- |
| V36-01 | Pink ocean surface (`LightweightOcean.shader`) & seabed (`SandySeabedCaustics.shader`) when simulated | **Fixed / Roslyn+Asset Audited** *(GPU Play screenshot pending Editor)* | Upgraded `#pragma target 3.0 -> 3.5`, replaced raw `VFACE` with URP `FRONT_FACE_SEMANTIC` + `IS_FRONT_VFACE`, guarded `normalize` with `SafeNormalize`, added `Fog.hlsl` & `Fallback`, optimized 3×3 Voronoi to dual `2×2` Voronoi, added `shader.isSupported` check in `OceanWaveSurface.cs`. |
| V36-02 | `SandySeabedCaustics` `_SimTime` frozen under SRP Batcher | **Fixed** | Moved global broadcast to `_GlobalOceanTime` outside `UnityPerMaterial` CBUFFER. |
| V36-03 | `Abyssal_Marine_Snow` missing particle material in `DeepUnderwater` builder | **Fixed** | Assigned `MarineSnowMat.mat` / `Universal Render Pipeline/Particles/Unlit` in `V33PresentationBuilder.cs`. |
| V36-04 | `unity-text-align` CSS typo in `AUVDashboard.uss` | **Fixed** | Corrected to `-unity-text-align: middle-right;` (`0` missing classes in USS check). |
| V36-05 | Default quality tier defaulted to `MED` instead of HP EliteBook `LOW` profile | **Fixed & C# Compiled** | Defaulted `qualityTier = 0` (`LOW`) in `AUVDashboardController.cs` + `AUVDashboard.uxml`, configuring `UniversalRenderPipelineAsset` + `OceanWaveSurface` + `AUVVisualRig`. |
| V36-06 | Git branch/commit blocked inside sandbox (`.git/refs/...lock` `Permission denied`) | **Blocked in Sandbox** | Branch `v3.6-rendering-repair` must be created & committed locally (`V36_NEXT_STEPS.md`). |
| V36-07 | Loopback UDP & Unity Editor CLI (`unity.exe` `Access is denied`) blocked inside sandbox | **Blocked in Sandbox** | `test_udp_*` and live Play Mode screenshots must be run locally on desktop (`V36_NEXT_STEPS.md`). |
