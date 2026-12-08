# V3.6 Project Cleanup & Dependency Audit

## Quarantined / Documented Unreferenced Assets (Zero Destructive Deletes)
Per V3.6 cleanup rules, uncertain/superseded assets were audited by full-project GUID scan rather than deleted blindly:

1. **Superseded V3.2 Prefabs** (`Assets/Prefabs/Enhanced/`):
   - `AUV_Enhanced_Base.prefab` (`07-Dec-26 10:29 PM`)
   - `AUV_Enhanced_SideFans.prefab` (`07-Dec-26 10:29 PM`)
   - `AUV_Masterwork_Base.prefab` (`08-Dec-26 12:57 PM`) — preserved optional fanless variant.
   - *Active primary prefab*: `AUV_Masterwork_4SideFans.prefab`.
2. **Stale Numbered Material Duplicates** (`16` unreferenced `.mat` files in `Assets/Generated/V33_AUV/Materials/` from earlier `V33PresentationBuilder` runs):
   - `Avionics_Main_PCB_12.mat`, `Battery_Retention_Strap_11.mat`, `Dorsal_Strobe_7.mat`, `DRFM_Sonar_Ring_21.mat`, `DVL_Beam_1_9.mat`, `ESC_Port_Heatsink_15.mat`, `FPGA_Processor_IC_13.mat`, `Intake_Glow_Ring_16.mat`, `Intake_Glow_Ring_17.mat`, `Intake_Glow_Ring_18.mat`, `LiPo_Cell_1_10.mat`, `PCB_Status_LED_14.mat`, `Prop_Wake_Particles_20.mat`, `Transducer_Cap_1_6.mat`, `Transducer_Center_5.mat`, `Vbs_Active_Bladder_8.mat`.
3. **Stale Numbered Mesh Duplicates** (`11` unreferenced `.asset` meshes in `Assets/Generated/V33_AUV/Meshes/`):
   - `Aft_Prop_Blade_17.asset`, `Aft_Prop_Blade_22.asset`, `Aft_Tail_Spinner_21.asset`, `AUV_LOD1_Hull_23.asset`, `GlowRing_10.asset`, `GlowRing_12.asset`, `GlowRing_13.asset`, `Kort_Nozzle_Shroud_16.asset`, `Side_Duct_Cowling_9.asset`, `Side_Fan_Blade_11.asset`, `XStern_NACA_Fin_15.asset`.
4. **Preserved Original Assets**:
   - `Assets/Prefabs/Original/AUV_Original.prefab`, `Assets/AUV_Model/`, reference PNGs, `sota_pinn_nndo.onnx`, `sota_pinn_nndo_v2.onnx`, datasets (`*.csv`, `*.h5`), and `backups/v32_baseline` untouched.
5. **Scripts**: `SimulationSessionManager.cs`, `AUVManualInputController.cs`, `AUVMasterworkMeshes.cs`, and `V33PresentationBuilder.cs` are active (added dynamically by `V33PresentationBuilder` / `AUVVisualRig`); `MissingScriptRefs = 0` across all scenes.
