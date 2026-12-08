# ORIGINAL VEHICLE RECONSTRUCTION & V3.4 ARCHITECTURE PLAN

## 1. Stage 0 Baseline Inventory & Asset Audit

- **Git Baseline**: Tag `v3.3-working-baseline` (`8c77afc`), branch `v3.4-presentation-refinement`.
- **Unity Version & Pipeline**: Unity `6000.6.3f1`, Universal Render Pipeline (`com.unity.render-pipelines.universal` `17.6.0`), Unity Pipeline `1.0.1`, New Input System (`com.unity.inputsystem` `1.20.0`).
- **Modeling Workflow Decision**: Blender is not installed on this workstation; procedural CAD mesh generation + normal-mapped PBR texture generation in Unity C# (persisting real `.asset` / `.mat` / `.png` assets under `Assets/Generated/V33_AUV/`) provides full engineering reproducibility with zero paid tools.
- **Stage 0 Edit-Mode Performance Baseline (`SampleScene.unity`, `1280×720`)**:
  - `drawCalls: 175`, `batches: 3`, `setPassCalls: 41`, `triangles: 219,129`, `vertices: 135,338`
  - `cpuFrameTimeMs: 12.5337 ms`, `totalAllocatedBytes: ~1203 MB` (`1,261,609,802`), `totalReservedBytes: ~2850 MB` (`2,988,941,312`).

### Reference Assets Found in Workspace
1. **Original AI 2D-to-3D Mesh (`Assets/AUV_Model/tripo_convert_21af0ac5-6492-4268-8e22-a1067bda597a.fbx`, `10,147,772` bytes)**: Preserved untouched in [AUV_Original.prefab](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/animesh%20vaibhav/decoy/Assets/Prefabs/Original/AUV_Original.prefab) (`~349,646` triangles in 1 fused low-detail submesh with muddy UV-baked appearance).
2. **12 Engineering Blueprint / Reference Schematics (`Gemini_Generated_Image_*.png`)**, notably:
   - `Gemini_Generated_Image_6zzqv16zzqv16zzq.png` (side profile CAD cutaway)
   - `Gemini_Generated_Image_q54iyiq54iyiq54i.png` (multi-axis Front / Rear / Top-Down / Bottom-Up / Perspective views)
   - `Gemini_Generated_Image_t0j2pkt0j2pkt0j2.png` (annotated 38-callout cross-section & Zones A–E)
   - `Gemini_Generated_Image_pqu3rgpqu3rgpqu3.png` (operational VBS/thruster/ducted flow blueprints)
   - `Gemini_Generated_Image_qr9mauqr9mauqr9m.png` & `oj5v3noj5v3noj5v.png` (auxiliary VBS/IMU/gimbaled DVL/ESC schematics)

---

## 2. Original vs. V3.3 vs. V3.4 Vehicle Reconstruction Matrix

| Component / Zone | Original (`AUV_Original` Tripo FBX) | V3.3 Baseline (`AUVVisualRig`) | V3.4 Reconstructed CAD Artwork (`LOD0` + `LOD1`) |
|---|---|---|---|
| **Outer Composite Hull** | Single low-res melted mesh (`349,646` tris), opaque fused artifacts | Smooth double-walled Port cutaway + removable cover (`256×256` albedo) | Procedural **normal-mapped + roughness-varied `512×512` brushed titanium/carbon weave** with yellow-black caution chevron strips around cutaway bevel & riveted panel collars |
| **Zone 1: Bow & Rho-C Array** | Muddy opaque nose | Smooth ogive dome + 9 solid cylinders + 2 capsule hydrophones | Clear `Rho-C` ogive glass dome + **inner hemispherical projector lens cup** + **9 hollow lathed conical acoustic transducer horns** with brass coaxial cores + twin winged external hydrophones + bow LED spotlight |
| **Zone 2: VBS, IMU & DVL** | Blurry internal blob | Bare translucent yellow sphere between 2 flat plates + ventral disc | **Lathed pill-shaped titanium VBS pressure vessel** with central saddle ring, **black CNC `IMU` module** with wiring, **translucent viewing window + flexing amber VBS oil bladder**, and **brass 180° gimbaled ventral DVL** projecting 4 acoustic rays |
| **Zone 3: Power & Avionics** | Flat fused boxes | 4 blue cylinders + green slab + 1 box | Anodized tray holding **4 two-tone cylindrical LiPo cells** (copper caps + blue/slate barrels), **detailed green avionics PCB** with **Sony PCM-D50 recorder bezel + dual condenser mics**, **3 knurled SubConn wet-mate connectors**, and bundled multi-wire harness |
| **Zone 4: 4 Side Ducted Fans** | Only asymmetric blurry lumps | 4 airfoil shrouds + 6-blade skewed impellers protruding slightly | **4 flush streamlined fairing collars** smoothly blending into the hull (`2 Port + 2 Starboard`), **airfoil Venturi ducts**, stator struts, glow rings, **6-blade skewed bronze impellers** (driven by individual `PF/PA/SF/SA` telemetry RPMs), + **per-fan micro-bubble plumes** |
| **Zone 5 & 6: Tail, X-Fins & Shroud Prop** | Thick warped cruciform blades | Separate black Kort ring + cylinder motor + X-fins | Smoothly tapered **conical aft shroud integration** enclosing multi-rib copper-wound motor + **upper/lower fin servos & pushrods**, **4 orthogonal stator guide vanes (`0°/90°/180°/270°`)**, **4 diagonal swept NACA-0012 X-stern fins (`±45°/±135°`)**, and **6-blade skewed bronze propeller + pointed tail spinner cone** |
| **LOD & Physics Separation** | No LOD | Single active rig | `LODGroup` (`LOD0`: detailed multi-part `< 22 m`; `LOD1`: closed low-poly composite shell + shroud + fins `>= 22 m`) completely decoupled from `CapsuleCollider` |

---

## 3. Preservation Guarantees
1. `Assets/Prefabs/Original/AUV_Original.prefab` and `Assets/AUV_Model/tripo_convert_21af0ac5-6492-4268-8e22-a1067bda597a.fbx` are preserved intact and remain selectable in `VehicleComparison.unity` and via the `HULL: TRIPO REF` mode toggle.
2. `sota_pinn_nndo.onnx` and all datasets remain preserved untouched.
3. Git tag `v3.3-working-baseline` (`8c77afc`) remains immutable.
