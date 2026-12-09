# V3.9 Acoustic Sonar Display & Lighting Upgrade

**Modified Files**: `AUVVisualRig.cs`, `AUVDashboard.uxml`, `AUVDashboard.uss`, `AUVDashboardController.cs`

## 1. Interactive 2D Acoustic Sonar & DRFM Scope (`sonar-scope`)
- Implemented `AUVDashboardController::DrawSonarScope` using UI Toolkit `Painter2D` inside the `SONAR` tab (`210 px` panel height, repainted live when active):
  - **4 concentric range rings** & orthogonal bearing crosshairs.
  - **Animated rotating phosphor sweep ray** (`1.45 rad/s`).
  - **Heading vectors**: True AUV heading (`cyan`) vs Desired ILOS guidance heading (`emerald green`).
  - **Target & Echo Blips**: Live relative waypoint marker (`cyan`) and DRFM spoofed target echo blip (`amber`) modulated by live `spoofDelay` and sound speed `c(T, S, z)`.
  - **Live telemetry readout (`val-sonar-telem`)**: Ping frequency (`kHz`), echo delay (`ms`), artificial Doppler shift (`Hz`), and ILOS cross-track error (`XTE`, meters).
- Refined 3D bow `DRFM_Sonar_Ring` pulse scale (`0.18 -> 0.48 m`) and opacity (`<= 0.20`) so it complements without obstructing HUD widgets.

## 2. Independent Interior & Exterior Lighting Switches
- `AUVVisualRig` exposes three independent URP light sources toggled directly from `VIEW/RIG`:
  - **`BOW SPOT` (`Bow_Spotlight`)**: Forward conical spotlight (`range 32 m`, `spotAngle 46 deg`, `intensity 15`).
  - **`INTERIOR` (`Cutaway_Fill_Light`)**: Restrained port cutaway interior inspection fill light (`range 2.4 m`, `intensity 0.68`).
  - **`UNDERSIDE` (`Ventral_Seabed_Light`)**: Newly added downward seabed/DVL spotlight (`range 24 m`, `spotAngle 62 deg`, `intensity 8.5`).
