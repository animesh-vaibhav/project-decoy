# 22 — Original Vehicle & Reference Image Audit (V3.2 Stage 1)

> **Status**: Verified read-only audit of `C:\Users\KIIT\Desktop\ML JUPYTER\project decoy` and Unity project `animesh vaibhav\decoy`.

---

## 1. Reference Image Inventory

Twelve PNG reference schematics/renders were located in the workspace root (`10` unique images; two pairs are byte-identical or near-identical variants):

| File | Size (Bytes) | MD5 (8) | Visual Content & Architectural Role |
|---|---:|---|---|
| [Gemini_Generated_Image_6zzqv16zzqv16zzq.png](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/Gemini_Generated_Image_6zzqv16zzqv16zzq.png) | 2,124,867 | `79C113CE` | **Primary 3D Cutaway Source**: Exact render used to generate the original Tripo3D FBX (`tripo_convert_21af0ac5-6492-4268-8e22-a1067bda597a.fbx`). Shows clear parabolic nose dome over transducer array, VBS tank + IMU + bottom DVL dome, 4-cell battery + green PCB + Sony PCM recorder, lateral tunnel thruster + ESC, rear motor + fin servos, open shroud + 6-blade bronze prop + 4 tail fins. |
| [Gemini_Generated_Image_dbj2y0dbj2y0dbj2.png](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/Gemini_Generated_Image_dbj2y0dbj2y0dbj2.png) | 1,679,405 | `0BF89516` | **Annotated 6-Zone Engineering Spec**: Zone 1 Acoustic Payload (Rho-C dome + external hydrophones); Zone 2 Navigation & Flotation (VBE tank/pump/bladder + IMU + DVL); Zone 3 Central Electronics Bay (4x D-cells, hydrophone DSP board, Sony PCM-D50, SubConn); Zone 4 Lateral Maneuvering Pod (Flush Tunnel Thruster + transverse impeller + ESC); Zone 5 Rear Propulsion (DC brushless motor + 4 fin servos); Zone 6 Main Drive (open shroud, 6-blade prop, cross-shaped 4-strut guide vanes). |
| [Gemini_Generated_Image_k4sgxhk4sgxhk4sg.png](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/Gemini_Generated_Image_k4sgxhk4sgxhk4sg.png) | 2,591,888 | `81F1BF4C` | **Multi-Axis Orthographic Blueprint**: Front, Top-Down, Bottom-Up, Rear-End, and Perspective views. Confirms **side-integrated duct fans** for low-speed maneuverability, **gimbaled/rotatable lower DVL/swivel assembly (180°)**, **cross-strut guide vanes**, **external stabilizing fins**, and **6-blade aft propeller**. |
| [Gemini_Generated_Image_q54iyiq54iyiq54i.png](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/Gemini_Generated_Image_q54iyiq54iyiq54i.png) | 2,559,745 | `FDBF1B84` | **Clean Translucent Multi-Axis Variant**: Clear outer hull showing internal bays, rear 6-blade prop with guide vanes, ventral DVL sensor pack, and external hydrophones. |
| [Gemini_Generated_Image_5wzuid5wzuid5wzu.png](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/Gemini_Generated_Image_5wzuid5wzuid5wzu.png) | 2,634,710 | `A7D78162` | **Ultra-Wide Cutaway w/ Labels**: Explicitly labels **Side-Integrated High-Definition Duct Fans**, **Gimbaled & Rotatable Lower Module Assembly with Swivel Gland**, **Main Propulsion Nozzle**, **Tail Cones**, **Stabilizing Fins**, and **Integrated Multi-Colored Acoustic Transducer Array**. |
| [Gemini_Generated_Image_qr9mauqr9mauqr9m.png](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/Gemini_Generated_Image_qr9mauqr9mauqr9m.png) | 2,501,019 | `3EA8CDA4` | Unlabeled clean high-contrast version of `5wzuid5wzuid5wzu.png`. |
| [Gemini_Generated_Image_n3q8txn3q8txn3q8 (1).png](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/Gemini_Generated_Image_n3q8txn3q8txn3q8%20(1).png) | 2,642,623 | `A99FE307` | Elongated cutaway variant adding **Secondary VBS Sub-Module**, **Redundant Battery Module B**, and **Upper/Lower Side-Integrated Duct Fans**. |
| [Gemini_Generated_Image_n3q8txn3q8txn3q8 (2).png](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/Gemini_Generated_Image_n3q8txn3q8txn3q8%20(2).png) | 2,642,623 | `A99FE307` | Exact byte-identical duplicate of `(1)`. |
| [Gemini_Generated_Image_oj5v3noj5v3noj5v.png](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/Gemini_Generated_Image_oj5v3noj5v3noj5v.png) | 2,686,135 | `E70824F1` | Extended-range variant with auxiliary twin propellant/gas tanks and dual mission computer bay. |
| [Gemini_Generated_Image_pqu3rgpqu3rgpqu3.png](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/Gemini_Generated_Image_pqu3rgpqu3rgpqu3.png) | 2,111,000 | `2FAF0294` | **Operational Dynamics 4-Panel Blueprint**: (1) High-speed transit w/ intake vents & CTD sensor; (2) Stealth loitering w/ bubble shield & acoustic decoupling; (3) Evasive maneuvering w/ differential thrust & lateral impulse; (4) VBE deep-diving pathway & DVL tracking. |
| [Gemini_Generated_Image_t0j2pkt0j2pkt0j2.png](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/Gemini_Generated_Image_t0j2pkt0j2pkt0j2.png) | 2,468,383 | `98BC4F47` | **System Architecture & Operational Pipeline**: Acoustic signature capture (towed array / host ship) -> Payload selection -> Station keeping (VBE states) -> Active decoy broadcast (`CANTO` confusion pattern) -> Ballistic transit & evasive maneuvering. |
| [Gemini_Generated_Image_dbj2y0dbj2y0dbj2 (1).png](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/Gemini_Generated_Image_dbj2y0dbj2y0dbj2%20(1).png) | 1,864,635 | `669A442F` | **Station-Keeping Physics Diagram**: Shows `CB` above `CG` VBE oil-bladder logic (Z-axis) and equatorial through-hull tunnel thrusters + 4-beam DVL acoustic seabed tracking + piezoresistive depth sensor + PID controller (X/Y-axis). |

---

## 2. Original Detailed Model vs. Current Model Audit

### A. Original Asset (`Assets/AUV_Model/tripo_convert_21af0ac5-6492-4268-8e22-a1067bda597a.fbx`)
- **Geometry**: Monolithic Tripo3D mesh (`tripo_node_21af0ac5`), `211,493` vertices, `349,646` triangles, `1` submesh.
- **Local Axis Mapping (verified via vertex slice analysis)**:
  - `+X`: Bow (`+0.50` m normalized) -> `-X`: Stern (`-0.50` m)
  - `+Z`: Dorsal Up (`0.00 .. +0.2377`, hull centerline at `Z = 0.13`, ventral DVL pod protruding to `Z = 0.00`)
  - `Y`: Port/Starboard (`-0.1262 .. +0.1262`, cutaway cavity centered on open side)
- **Textures (`4096 x 4096`)**:
  - `turboprop_engine_3d_model_final_basecolor.JPEG` (despite the auto-generated filename, pixel inspection confirms the 6-zone AUV cutaway colors: silver hull, green PCB, blue/copper batteries, bronze prop, hazard stripes)
  - `turboprop_engine_3d_model_final_normal.PNG`
  - `turboprop_engine_3d_model_final_metallic.JPEG` (**unassigned** in `tripo_mat_21af0ac5.mat`)
  - `turboprop_engine_3d_model_final_roughness.JPEG` (**unassigned** in `tripo_mat_21af0ac5.mat`)
  - `turboprop_engine_3d_model_final_rm.JPEG` (packed roughness/metallic)

### B. Current Simplified Model (`AUVVisualRig.cs` -> `AUV_Hull_Rig`)
- During V2 visual pass, `tripo_convert_21af0ac5...` was hidden (`activeSelf = false`) and replaced by a procedural yellow-and-titanium cylinder (`Pressure_Hull`), 3 cylinder collars, 4 cube X-stern fins, and a 5-blade cube propeller.
- While clean in orientation, it **lost all internal cutaway engineering detail**, clear Rho-C acoustic dome, transducer array, VBS bladder, DVL ventral pod, internal electronics/batteries, and side ducted fans.

---

## 3. Feature Comparison Table

| Feature | Original Model (`tripo_node_21af0ac5`) | Current Model (`AUV_Hull_Rig`) | Reference Blueprints (`Gemini_*`) | Proposed V3.2 Improvement |
|---|---|---|---|---|
| **Overall Identity** | 6-zone cutaway torpedo AUV (`211k` verts, rich detail) | Simplified yellow cylinder + cube fins | 6-zone acoustic decoy & survey AUV (`2.5 m x 0.32 m`) | **Restore Tripo 6-zone cutaway core** as primary visual identity, properly oriented (`+Z` bow, `+Y` up) & centerline-aligned |
| **Forward Nose & Sonar** | Opaque baked dome covering transducer shapes | Solid yellow parabolic cap + spotlight | Translucent **Rho-C elastomer dome** over multi-transducer array + external hydrophones | Reconstruct **translucent glass/elastomer Rho-C outer nose fairing** + emissive acoustic transducer array nodes |
| **VBS & Ventral DVL** | Visible VBS tank + protruding ventral DVL pod | Missing (only a flat ring collar) | VBE tank/pump/bladder + **180° gimbaled ventral DVL pod** with 4 seabed acoustic beams | Preserve original VBS/DVL geometry; add optional gimbaled housing + 4 animated DVL acoustic seabed rays |
| **Electronics & Battery Bay** | Detailed green PCB, 4 cells, wiring baked into mesh | Completely absent | 4x battery cells, hydrophone DSP board, Sony PCM recorder, SubConn connectors | Exposed cleanly via restored Tripo core + enhanced PBR metallic/smoothness contrast |
| **Side Ducted Fans** | Partially recessed side cavities, non-spinning | Completely absent | **Side-integrated ducted fans** (port/starboard + upper/lower on `n3q8tx`) for low-speed DP | Reconstruct **modular, toggleable Side Duct Fan pods** (`OptionalComponents`) with spinning impellers linked to lateral/yaw thruster physics |
| **Aft Propulsion** | 6-blade prop frozen inside monolithic mesh + shroud | 5-blade cube prop (separate animated Transform) | Open shroud + **6-blade bronze propeller** + conical spinner + **cross/X guide vanes** | Reconstruct clean **6-blade hydrodynamic bronze propeller + shrouded nozzle + spinner** animated from `aft_rpm`, cleanly blended at stern |
| **Stabilizing Tail Fins** | Baked stubby end plates | 4 static orange cubes at 45° | 4 external X/cross stabilizing control fins + servo actuators | Reconstruct **4 articulated tapered hydrofoil tail fins** deflecting dynamically with `delta_1..delta_4` |
| **Materials & PBR** | `basecolor` + `normal` only (`metallic=0, smooth=0.5`, flat look) | Flat procedural `Lit` colors | Brushed alloy hull, dark anodized bays, bronze prop, clear elastomer dome | Pack `metallic.JPEG` + `1 - roughness.JPEG` into URP **MetallicGlossMap** (`AUV_Original_PBR.mat`), plus glass dome shader |
| **Triangle Budget (HP EliteBook)** | `349,646` tris in 1 mesh (heavy if duplicated, ok for 1 hero) | ~3,500 tris | N/A | Keep original intact in `Original/`; optionally build decimated/LOD variant or optimize draw calls (`1–6` materials total, smooth 60 FPS on Radeon iGPU) |

---

## 4. Side Fans & Propulsion Findings (§5)
- **Present in Reference Images**: Explicitly labeled in `5wzuid5wzuid5wzu.png`, `k4sgxhk4sgxhk4sg.png`, `n3q8txn3q8txn3q8 (1).png`, `oj5v3noj5v3noj5v.png`, `qr9mauqr9mauqr9m.png`, and `dbj2y0dbj2y0dbj2 (1).png` as *"Side-Integrated High-Definition Duct Fans (for low-speed maneuverability)"* / *"Lateral Maneuvering Pod (Flush Tunnel Thruster)"*.
- **Geometry & Symmetry**: Recessed circular shroud ports on **port and starboard** sides (Zone 4, ~35–40% forward of stern, `z ≈ -0.45 m` from CG), containing multi-blade transverse impellers; `n3q8tx` also depicts a secondary vertical/dorsal-ventral duct pair.
- **Physical Integration Plan**: Make side ducted fans **individually configurable** (`enable_side_duct_fans: bool`) in both Python physics (contributing calibrated lateral & yaw vectoring thrust `[±120 N]` without the extreme high-speed crossflow loss of a single bare tunnel, or augmenting it cleanly) and Unity `OptionalComponents` (separate reversible prefab variants: `AUV_Original`, `AUV_Enhanced_Base`, `AUV_Enhanced_SideFans`).
