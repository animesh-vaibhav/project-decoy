# V3.9 Visual Ghost Comparison & Reference Architecture

**Modified File**: `animesh vaibhav/decoy/Assets/Scripts/AUVVisualRig.cs`, `animesh vaibhav/decoy/Assets/UI/AUVDashboardController.cs`

## 1. Preserved Original Asset & 5-Way Comparison Cycling
- `AUV_Original.prefab` and the embedded Tripo reference transform remain unmodified.
- `AUVVisualRig.VisualVariant` expanded from 3 to **5 comparison modes**, cycled cleanly from HUD button `btn-toggle-variant`:
  1. `EnhancedRestored` (`HULL: CUTAWAY`): Bespoke 6-zone CAD masterwork with open port cutaway.
  2. `OriginalCutaway` (`HULL: ORIG REF`): Preserved original Tripo reference vehicle alone.
  3. `SimplifiedHull` (`HULL: CLOSED`): Closed outer fairing over the masterwork hull.
  4. `GhostComparison` (`HULL: GHOST`): Live Enhanced masterwork superimposed inside a semi-transparent cyan URP/Lit holographic ghost (`alpha = 0.24`, zero shadow casting, all child `Collider` components stripped).
  5. `SideBySideComparison` (`HULL: SIDE x2`): Enhanced masterwork at `(0, 0, 0)` paired side-by-side with the preserved Original reference offset portward at `(-1.20, -0.3375, 0)`.

## 2. Live Play Mode Visual Verification
- Captured `v39_ghost_overlay.png` at `1280x720` in `SampleScene` confirming non-z-fighting semi-transparent envelope over VBS tank, IMU, PCB rack, 4 fans, and bronze propeller.
