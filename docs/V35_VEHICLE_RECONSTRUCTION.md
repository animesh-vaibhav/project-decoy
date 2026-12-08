# V3.5 VEHICLE RECONSTRUCTION & MECHANICAL INTEGRATION

## 1. Objective
Reconstruct the marine digital twin from the preserved V3.4 multi-part baseline into a symmetrical, physically consistent CAD-grade 6-zone engineering model where every thruster, control surface, and internal bay corresponds cleanly to its mathematical model in [sota_auv_generator.py](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/sota_auv_generator.py).

## 2. Key V3.5 Geometry & Material Refinements
1. **Symmetrical Side Thruster Mounting (`±0.42 m` Fore/Aft)**: Relocated `Port_Fwd` & `Stbd_Fwd` to `z = +0.42 m` and `Port_Aft` & `Stbd_Aft` to `z = -0.42 m` (`y = ±0.305 m`) with flared `0.022 m` hull-integrated fairing collars (`Side_Duct_Cowling`), eliminating the asymmetric aft clustering present in V3.4 and establishing exact `1:1` coordinate parity with Python `SIDE_FAN_POSITIONS`.
2. **Zone 2 Clearance & Optical Lighting Polish**: Shifted `Vbs_Pressure_Vessel` cleanly forward to `z = +0.545 m` (`radius = 0.188 m`) so forward duct housings never intersect the VBS pressure vessel, toned `Vbs_Active_Bladder` smoothness to `0.48`, and reduced `Cutaway_Fill_Light` intensity from `1.45` to `0.62` (`range = 2.3 m`) to eliminate curved specular hotspot glare.
3. **Tapered Hydrofoil Guide Vanes**: Replaced blocky primitive `Cube` guide vanes in `Aft_Prop_Assembly` with sculpted NACA foil stator blades (`BuildSweptNacaFin`).
4. **Native PBR & Distance LOD**: Preserves the `512×512` brushed titanium/composite albedo + tangent-space `_BumpMap` normal texture on `Hull_Starboard_Shell` / `Hull_Port_Cover`, keeps `LOD1` distant hull active above `26 m`, and retains [AUV_Original.prefab](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/animesh%20vaibhav/decoy/Assets/Prefabs/Original/AUV_Original.prefab) untouched for direct comparison (`HULL: TRIPO REF` and `VehicleComparison.unity`).
