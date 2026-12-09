# V4.1 DVL Attachment & Original-vs-Ghost Swap Fix

**File**: [AUVVisualRig.cs](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/animesh%20vaibhav/decoy/Assets/Scripts/AUVVisualRig.cs)

---

## 1. DVL Hull-Switching Detachment Bug (Fixed)
- **Root Cause**: `DVL_4Beam_Emitter` was previously parented inside `AUV_Enhanced_Overlay`, which `ApplyVariantState()` disabled (`SetActive(false)`) whenever switching to `OriginalCutaway` (`HULL: ORIG REF`), and `Update()` gated `dvlPodOrigin` ray updates behind `showMasterwork`. As a result, DVL rays stopped moving/updating whenever the reference hull was displayed.
- **Fix**:
  - Parented `DVL_4Beam_Emitter` directly onto `AUV_Digital_Twin` (`transform` root) in both `EnsureRigBuilt()` and `RebindExistingOverlay()`.
  - Removed `&& showMasterwork` gating from the DVL update loop so DVL stays rigidly attached and active across all hull variants (`DvlAtRoot=True, DvlAttached=True` verified in live Play Mode).

## 2. Original Solid Reference vs. Operational Ghost Swap (Fixed)
- **Root Cause**: `GhostComparison` previously turned `AUV_Original` into a semi-transparent ghost (`AUV_Ghost_Reference`) while keeping `AUV_Enhanced_Overlay` opaque.
- **Fix**: Swapped `ApplyVariantState()` behavior so in `VisualVariant.GhostComparison` (`HULL: ORIG+GHOST`), **`originalTripoObject` renders SOLID (`active = true`)** while the **working operational rig** caches its PBR materials (`cachedOperationalMats`) and swaps cleanly to `operationalGhostMat` (`alpha = 0.26`), keeping live spinning rotors, flexing fins, VBS bladder, and attached DVL active (`OrigSolid=True, WorkGhostActive=True, DvlAttached=True` in `v41_coastal_ghost_dvl_searchlight.png`).
