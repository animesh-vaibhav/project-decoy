# V4.0 Authoritative Seabed Collision & Environmental Boundaries

**Files**: [sota_interactive_backend.py](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/sota_interactive_backend.py), [SimulationSessionManager.cs](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/animesh%20vaibhav/decoy/Assets/Scripts/SimulationSessionManager.cs)

---

## 1. Dual-Layer Protection (Authoritative Python + Unity Collider)
1. **Authoritative Backend Floor Contact (`SEABED_CLEARANCE_M = 0.17 m`)**:
   - Because Python integrates the authoritative 6-DOF RK4 plant state, downward position `z` is arrested cleanly at `seabed_floor_z = seabed_depth_m - SEABED_CLEARANCE_M` (`10.83 m` for `11.0 m` coastal sea).
   - Downward vertical velocity and downward acceleration are zeroed upon floor contact while tangential slide drag attenuates horizontal scrub, and flag bit `4` (`16`) drives the Unity `SEABED CONTACT` HUD warning pill.
2. **Unity Scene Collider Alignment (`SimulationSessionManager.cs`)**:
   - Ensures scene seabed meshes match `seabed_depth_m` visually (`CoastalShowcase = 11 m`, `SampleScene = 75 m`, `DeepUnderwater = 120 m`).
   - Verified under full manual downward thrust (`manual_heave = +1.0` from `8 m` toward `11 m` coastal floor): vehicle halts cleanly at `<= 10.83 m` without tunneling.
