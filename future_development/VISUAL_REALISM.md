# Future Visual & Physical Realism (`VISUAL_REALISM.md`)

**Target Hardware Envelope:** `AMD Ryzen AI 7 350` CPU, `AMD Radeon 860M` integrated GPU (shared system memory), `32 GB RAM`, Windows 11.

## 1. Achievable Lightweight Improvements (Radeon 860M Friendly)
- **Normal-Mapped Caustics & Distance-Faded Detail (`Shader`):**
  - *Benefit:* Richer shallow-water light shimmer on rocks and corals with $< 0.3\text{ ms}$ GPU cost.
  - *Required Components:* Dual-scrolling Voronoi caustic lookup in URP fragment shader (`SandySeabedCaustics.shader`).
  - *Complexity:* Low (1–2 days).
- **Variable-Speed Propeller Cavitation & Wake Ribbon (`Effects`):**
  - *Benefit:* Stronger visual feedback between high-RPM surges and low-speed station keeping.
  - *Required Components:* Velocity-scaled `ParticleSystem` emission + subtle ribbon trail in `AUVVisualRig.cs`.
  - *Complexity:* Low (1 day).
- **Coupled Added-Mass / Cross-Flow Drag Calibration (`Hydrodynamics`):**
  - *Benefit:* Closer alignment between PINN dataset generator and closed-loop aft-fin Munk moment (`95 * u_fwd * v`).
  - *Required Components:* Regenerate `sota_auv_dataset.h5` with `tau_diag_ref` aligned and retrain v3 PINN.
  - *Complexity:* Medium (2–3 days).

## 2. GPU-Intensive Directions (Hardware-Limited on Integrated GPU)
- **Full Screen-Space Refraction + FFT Spectral Ocean Waves:**
  - *Challenge:* Multi-pass FFT compute + depth-pyramid refraction cuts `Radeon 860M` frame rates below `25 FPS` at `1280x720`.
  - *Status:* **Limited by hardware** (keep optional `HIGH` quality tier disabled by default).
- **Real-Time 3D Navier-Stokes / SPH Fluid Coupling:**
  - *Challenge:* Cannot run at `20 Hz` alongside Unity on laptop CPU/iGPU.
  - *Status:* **Not currently feasible** for real-time closed-loop execution; offline CFD parameter identification only.
