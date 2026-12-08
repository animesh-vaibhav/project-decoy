# 24 — Vehicle Detail & Refinement Plan (V3.3 Stage 1)

## 1. Source-of-Truth References
- **Original 3D Asset**: `Assets/AUV_Model/tripo_convert_21af0ac5-6492-4268-8e22-a1067bda597a.fbx` (`tripo_node_21af0ac5`, `211,493` verts, `349,646` tris).
- **Primary Reference Renders**: `Gemini_Generated_Image_6zzqv16zzqv16zzq.png` (direct Tripo source), `dbj2y0dbj2y0dbj2.png` (6-zone spec), `k4sgxhk4sgxhk4sg.png` / `q54iyiq54iyiq54i.png` (multi-axis orthographic), `5wzuid5wzuid5wzu.png` (side ducted fans & gimbaled DVL).

## 2. Specific Visual & Component Refinements
1. **Side-Integrated Ducted Fans (`Side_Duct_Fans`)**:
   - Currently bare blue shrouds (`0.085–0.11 m` radius) + yellow cube blades protruding slightly at `x = ±0.31 m`.
   - **Refinement**: Add machined mounting bezel collar + 4 cross-vane protective intake struts (matching `5wzuid` / `k4sgxh`), subtly taper the blade pitch, and keep them modular in `Assets/Prefabs/Enhanced/AUV_Enhanced_SideFans.prefab` vs `AUV_Enhanced_Base.prefab`.
2. **Forward Acoustic Nose (`RhoC_Acoustic_Dome` & Transducer Bay)**:
   - Currently an empty translucent shell over the opaque Tripo bow cap.
   - **Refinement**: Add 7 subtle dark-titanium/copper acoustic transducer ring bezels inside the clear nose dome (matching `k4sgxh` Front End View & `5wzuid` multi-transducer array) + flush hydrophone collar trim.
3. **Hull Finish & Material Contrast**:
   - Tune `AUV_Original_PBR.mat` smoothness (`0.72` balanced satin-alloy vs `0.82` mirror-hotspots) and add a lightweight baked `ReflectionProbe` on `AUV_Digital_Twin` / ocean environment so metallic bulkheads and bronze propellers reflect natural underwater cyan-sky tones instead of flat black.
4. **DVL Beams & Hydrofoil Fins**:
   - Refine `DVL_4Beam_Emitter` from thick solid cyan tubes (`0.015->0.06 m`) to sleek, semi-transparent acoustic cones (`0.005->0.025 m`, soft alpha fade).
   - Keep `CapsuleCollider` (`2.5 m x 0.32 m`, `isTrigger = true`) completely decoupled from all visual refinements so Fossen mass, inertia, buoyancy, CG/CB, and hydrodynamics remain unaltered.
