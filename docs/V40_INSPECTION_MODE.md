# V4.0 Inspection Mode Decoupling & Verification

**Files**: [AUVVisualRig.cs](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/animesh%20vaibhav/decoy/Assets/Scripts/AUVVisualRig.cs), [sota_interactive_backend.py](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/sota_interactive_backend.py)

---

## 1. Authoritative & Visual Decoupling
- When switching to `EngineeringInspection` (`INSPECT LAB`, envelope flag bit `6` = `64`), Python holds the backend vehicle static (`0.0 RPM` across aft prop, 4H fans, and 4V fans) and ignores storm/current disturbances so the vehicle does not oscillate or fight controller loops during CAD close-up inspection.
- In Unity `AUVVisualRig.cs`, `inspectionModeIsolated == true` automatically suppresses underwater particle emitters (`wakePs`, `fineMistPs`, `sideBubblePs`, `vertBubblePs`), hides DVL sonar beams (`dvlBeams`), hides bow sonar rings (`sonarPulseRing`), and switches off underwater exploration cones (`Bow_Headlight_Port/Stbd`, `Ventral_Seabed_Light`, `Dorsal_Searchlight`), leaving clean cutaway bay visibility.
- Verified in live Unity screenshot (`v40_engineering_inspection.png`): `0 RPM | 0%`, `H:0/0/0/0 V:0/0/0/0`, `0.0 N` NDO, `FPS = 59`, zero bubbles and zero DVL beams.
