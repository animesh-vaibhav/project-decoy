using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Controls the multi-part CAD-grade 6-zone Bespoke Masterwork AUV rig,
/// cutaway/closed-hull switching, preserved Tripo baseline fallback,
/// 4 individual side ducted fans, rear shrouded 6-blade propeller,
/// animated VBS bladder, articulated X-stern NACA fins, DVL acoustic beams,
/// and buoyant wake cavitation bubbles.
/// </summary>
[DisallowMultipleComponent]
public class AUVVisualRig : MonoBehaviour
{
    public enum VisualVariant
    {
        EnhancedRestored = 0, // Bespoke 6-Zone CAD Masterwork (Port Cutaway Open)
        OriginalCutaway = 1,  // Preserved Original Tripo Reference Mesh
        SimplifiedHull = 2    // Bespoke Masterwork (Closed Hydrodynamic Hull)
    }

    [Header("Variant & Optional Components")]
    public VisualVariant activeVariant = VisualVariant.EnhancedRestored;
    public bool sideDuctFansEnabled = true;
    public bool showDvlBeams = true;

    [Header("References")]
    public GameObject originalTripoObject;
    public GameObject enhancedOverlayRoot;
    public GameObject simplifiedHullRoot; // Port Cutaway Cover fairing when closed
    public GameObject sideDuctFansRoot;

    private Light dorsalStrobe;
    private Material strobeMat;
    private Material pcbLedMat;
    private Material[] fanGlowMats = new Material[4];

    private Transform mainPropeller;
    private readonly Transform[] sideImpellers = new Transform[4]; // PF, PA, SF, SA
    private readonly Transform[] finBlades = new Transform[4];
    private Transform vbsBladder;
    private Vector3 vbsBaseScale = new Vector3(0.11f, 0.11f, 0.22f);

    private Transform dvlPodOrigin;
    private readonly LineRenderer[] dvlBeams = new LineRenderer[4];
    private Transform sonarPulseRing;
    private LineRenderer sonarPulseLine;
    private Transform waypointBeacon;
    private LineRenderer plumbLine;
    private ParticleSystem wakePs;

    private float currentAftRpm = 0f;
    private Vector4 currentSideRpms = Vector4.zero; // PF, PA, SF, SA
    private Vector4 currentFinAnglesRad = Vector4.zero;
    private float currentVbsVolM3 = 0f;

    void Awake()
    {
        EnsureRigBuilt();
        ApplyVariantState();
    }

    private static void SafeDestroy(Object obj)
    {
        if (obj == null) return;
        if (Application.isPlaying) Destroy(obj);
        else DestroyImmediate(obj);
    }

    public void EnsureRigBuilt()
    {
        // 1. Keep preserved Tripo mesh cleanly oriented ONLY for OriginalCutaway comparison
        if (originalTripoObject == null)
        {
            Transform tripo = transform.Find("tripo_convert_21af0ac5-6492-4268-8e22-a1067bda597a");
            if (tripo != null) originalTripoObject = tripo.gameObject;
        }
        if (originalTripoObject != null)
        {
            Transform t = originalTripoObject.transform;
            t.localRotation = Quaternion.Euler(-90f, -90f, 0f);
            t.localScale = new Vector3(2.5f, 2.5f, 2.5f);
            t.localPosition = new Vector3(0f, -0.3375f, 0f);
        }

        // Clean up legacy primitive hull rig if present from older builds
        Transform legacySimple = transform.Find("AUV_Hull_Rig");
        if (legacySimple != null) SafeDestroy(legacySimple.gameObject);

        // 2. Rebind if already built with valid V3.3 persistent meshes & materials; otherwise rebuild cleanly
        Transform existingEnh = transform.Find("AUV_Enhanced_Overlay");
        if (existingEnh != null)
        {
            Transform shellChk = existingEnh.Find("Outer_Hull_Structure/Hull_Starboard_Shell");
            MeshFilter shellMf = shellChk != null ? shellChk.GetComponent<MeshFilter>() : null;
            MeshRenderer shellMr = shellChk != null ? shellChk.GetComponent<MeshRenderer>() : null;
            bool validAssets = shellMf != null && shellMf.sharedMesh != null &&
                               shellMr != null && shellMr.sharedMaterial != null;
            if (validAssets &&
                existingEnh.Find("Zone1_Bow_Acoustic_Array") != null &&
                existingEnh.Find("Side_Duct_Fans/Port_Fwd_Duct_Fan/Impeller") != null)
            {
                enhancedOverlayRoot = existingEnh.gameObject;
                RebindExistingOverlay(existingEnh);
                ApplyVariantState();
                return;
            }
            SafeDestroy(existingEnh.gameObject);
        }

        Shader litShader = Shader.Find("Universal Render Pipeline/Lit");
        if (litShader == null) litShader = Shader.Find("Standard");

        Texture2D hullTex = AUVMasterworkMeshes.CreateCompositeHullTexture();

        Material matHullComposite = MakeLitMat(litShader, Color.white, 0.42f, 0.66f);
        matHullComposite.SetTexture("_BaseMap", hullTex);

        Material matTitanium = MakeLitMat(litShader, new Color(0.20f, 0.24f, 0.30f), 0.86f, 0.68f);
        Material matDarkFrame = MakeLitMat(litShader, new Color(0.10f, 0.12f, 0.16f), 0.78f, 0.56f);
        Material matChrome = MakeLitMat(litShader, new Color(0.76f, 0.80f, 0.85f), 0.94f, 0.88f);
        Material matPropBronze = MakeLitMat(litShader, new Color(0.84f, 0.63f, 0.28f), 0.90f, 0.78f);
        Material matCopperWinding = MakeLitMat(litShader, new Color(0.82f, 0.42f, 0.16f), 0.92f, 0.76f);
        Material matFinAccent = MakeLitMat(litShader, new Color(0.90f, 0.36f, 0.10f), 0.32f, 0.58f);
        Material matBatteryCell = MakeLitMat(litShader, new Color(0.12f, 0.48f, 0.82f), 0.25f, 0.65f);
        Material matPcbGreen = MakeLitMat(litShader, new Color(0.06f, 0.44f, 0.26f), 0.22f, 0.55f);
        Material matSiliconIc = MakeLitMat(litShader, new Color(0.08f, 0.09f, 0.11f), 0.15f, 0.42f);
        Material matDuctAlloy = MakeLitMat(litShader, new Color(0.16f, 0.22f, 0.30f), 0.80f, 0.66f);

        Material matGlassDome = MakeTransparentMat(litShader, new Color(0.64f, 0.90f, 1.0f, 0.22f), 0.05f, 0.95f);
        Material matBladder = MakeTransparentMat(litShader, new Color(0.95f, 0.68f, 0.16f, 0.78f), 0.08f, 0.72f);

        strobeMat = MakeLitMat(litShader, new Color(0.15f, 0.92f, 1.0f), 0.0f, 0.9f);
        strobeMat.EnableKeyword("_EMISSION");
        strobeMat.SetColor("_EmissionColor", new Color(0.2f, 2.2f, 2.8f));

        pcbLedMat = MakeLitMat(litShader, new Color(0.2f, 1.0f, 0.45f), 0.0f, 0.85f);
        pcbLedMat.EnableKeyword("_EMISSION");
        pcbLedMat.SetColor("_EmissionColor", new Color(0.2f, 2.0f, 0.6f));

        GameObject enhRoot = new GameObject("AUV_Enhanced_Overlay");
        enhRoot.transform.SetParent(transform, false);
        enhancedOverlayRoot = enhRoot;

        // =========================================================================
        // 0. OUTER COMPOSITE SHELLS + PORT CUTAWAY COVER + 6 BULKHEAD RINGS
        // =========================================================================
        GameObject shellGroup = new GameObject("Outer_Hull_Structure");
        shellGroup.transform.SetParent(enhRoot.transform, false);

        // Starboard + Dorsal + Ventral main hull shell (-112 deg to +112 deg around +X)
        GameObject stbdShell = CreateCustomMeshPart(
            "Hull_Starboard_Shell",
            shellGroup.transform,
            AUVMasterworkMeshes.BuildSplitHullShell("Hull_Starboard_Shell", -112f, 112f, -1.21f, 0.73f, 0.016f, 28, 32),
            matHullComposite);

        // Port removable cutaway cover (+112 deg to +248 deg around -X port side)
        GameObject portCover = CreateCustomMeshPart(
            "Hull_Port_Cover",
            enhRoot.transform,
            AUVMasterworkMeshes.BuildSplitHullShell("Hull_Port_Cover", 112f, 248f, -1.21f, 0.73f, 0.016f, 28, 20),
            matHullComposite);
        simplifiedHullRoot = portCover;

        // Internal backing spine rail & lower mounting tray inside cutaway bay
        CreatePrimitivePart("Internal_Keel_Tray", PrimitiveType.Cube, shellGroup.transform,
            new Vector3(0.02f, -0.22f, 0.02f), Vector3.zero, new Vector3(0.32f, 0.022f, 1.56f), matDarkFrame);
        CreatePrimitivePart("Internal_Center_Spine", PrimitiveType.Cylinder, shellGroup.transform,
            new Vector3(0.06f, 0.21f, 0.04f), new Vector3(90f, 0f, 0f), new Vector3(0.024f, 0.76f, 0.024f), matChrome);

        // Dorsal fairing ridge & retractable UHF/acoustic whip antenna
        CreatePrimitivePart("Dorsal_Fairing_Ridge", PrimitiveType.Cube, shellGroup.transform,
            new Vector3(0f, 0.312f, 0.02f), Vector3.zero, new Vector3(0.06f, 0.032f, 1.32f), matTitanium);
        CreatePrimitivePart("Comms_Antenna_Mast", PrimitiveType.Cylinder, shellGroup.transform,
            new Vector3(0f, 0.42f, -0.08f), new Vector3(-12f, 0f, 0f), new Vector3(0.010f, 0.11f, 0.010f), matDarkFrame);

        // 6 Machined Titanium Ring Bulkheads separating Zones 1..6
        float[] ringZ = { 0.72f, 0.26f, -0.14f, -0.58f, -0.94f, -1.14f };
        for (int rIdx = 0; rIdx < ringZ.Length; rIdx++)
        {
            float outerR = AUVMasterworkMeshes.EvaluateHullRadius(ringZ[rIdx]) + 0.004f;
            float innerR = Mathf.Max(0.055f, outerR - 0.042f);
            GameObject ringGo = CreateCustomMeshPart(
                $"Bulkhead_Ring_{rIdx + 1}",
                shellGroup.transform,
                AUVMasterworkMeshes.BuildBulkheadRingMesh($"Bulkhead_Ring_{rIdx + 1}", innerR, outerR, 0.028f, 36),
                matTitanium);
            ringGo.transform.localPosition = new Vector3(0f, 0f, ringZ[rIdx]);
        }

        // =========================================================================
        // ZONE 1 (z = +0.72 .. +1.25): RHO-C BOW DOME + 9 TRANSDUCERS + HYDROPHONES
        // =========================================================================
        GameObject z1 = new GameObject("Zone1_Bow_Acoustic_Array");
        z1.transform.SetParent(enhRoot.transform, false);

        GameObject domeGo = CreateCustomMeshPart(
            "RhoC_Acoustic_Dome",
            z1.transform,
            AUVMasterworkMeshes.BuildNoseDomeMesh(0.71f, 1.255f, 0.315f, 36, 18),
            matGlassDome);
        domeGo.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        // Backing plate for piezoelectric sonar array
        CreatePrimitivePart("Transducer_Backplate", PrimitiveType.Cylinder, z1.transform,
            new Vector3(0f, 0f, 0.745f), new Vector3(90f, 0f, 0f), new Vector3(0.56f, 0.018f, 0.56f), matDarkFrame);

        // 1 Center + 8 Outer Ring Piezoelectric Brass/Copper Transducer Cones
        CreatePrimitivePart("Transducer_Center", PrimitiveType.Cylinder, z1.transform,
            new Vector3(0f, 0f, 0.84f), new Vector3(90f, 0f, 0f), new Vector3(0.095f, 0.075f, 0.095f), matPropBronze);
        for (int k = 0; k < 8; k++)
        {
            float ang = k * 45f * Mathf.Deg2Rad;
            Vector3 p = new Vector3(Mathf.Cos(ang) * 0.165f, Mathf.Sin(ang) * 0.165f, 0.815f);
            Vector3 rot = new Vector3(90f - Mathf.Sin(ang) * 18f, Mathf.Cos(ang) * 18f, 0f);
            CreatePrimitivePart($"Transducer_Cone_{k + 1}", PrimitiveType.Cylinder, z1.transform,
                p, rot, new Vector3(0.068f, 0.06f, 0.068f), matPropBronze);
            CreatePrimitivePart($"Transducer_Cap_{k + 1}", PrimitiveType.Sphere, z1.transform,
                p + new Vector3(Mathf.Cos(ang) * 0.01f, Mathf.Sin(ang) * 0.01f, 0.048f),
                Vector3.zero, new Vector3(0.064f, 0.064f, 0.032f), matCopperWinding);
        }

        // External side hydrophone pods with streamlined mounting pylons
        CreateHydrophonePod("Hydrophone_Port", z1.transform, -1f, matTitanium, matPropBronze);
        CreateHydrophonePod("Hydrophone_Stbd", z1.transform, 1f, matTitanium, matPropBronze);

        // Dorsal strobe & bow spotlight
        GameObject strobeObj = CreatePrimitivePart("Dorsal_Strobe", PrimitiveType.Sphere, z1.transform,
            new Vector3(0f, 0.34f, 0.16f), Vector3.zero, Vector3.one * 0.046f, strobeMat);
        GameObject strobeLightGo = new GameObject("Strobe_PointLight");
        strobeLightGo.transform.SetParent(strobeObj.transform, false);
        dorsalStrobe = strobeLightGo.AddComponent<Light>();
        dorsalStrobe.type = LightType.Point;
        dorsalStrobe.color = new Color(0.2f, 0.92f, 1.0f);
        dorsalStrobe.range = 4.2f;
        dorsalStrobe.intensity = 1.8f;

        GameObject headLightGo = new GameObject("Bow_Spotlight");
        headLightGo.transform.SetParent(z1.transform, false);
        headLightGo.transform.localPosition = new Vector3(0f, -0.02f, 1.24f);
        headLightGo.transform.localRotation = Quaternion.Euler(8f, 0f, 0f);
        Light spot = headLightGo.AddComponent<Light>();
        spot.type = LightType.Spot;
        spot.color = new Color(0.68f, 0.95f, 1.0f);
        spot.range = 32f;
        spot.spotAngle = 46f;
        spot.intensity = 20f;

        // Soft cutaway fill light centered on Port (-X) inspection window
        GameObject fillLightGo = new GameObject("Cutaway_Fill_Light");
        fillLightGo.transform.SetParent(enhRoot.transform, false);
        fillLightGo.transform.localPosition = new Vector3(-0.95f, 0.25f, 0.0f);
        Light fill = fillLightGo.AddComponent<Light>();
        fill.type = LightType.Point;
        fill.color = new Color(0.92f, 0.97f, 1.0f);
        fill.range = 3.2f;
        fill.intensity = 1.65f;

        // =========================================================================
        // ZONE 2 (z = +0.26 .. +0.72): VBS PRESSURE CHAMBER, BLADDER, IMU & DVL
        // =========================================================================
        GameObject z2 = new GameObject("Zone2_VBS_Nav_Bay");
        z2.transform.SetParent(enhRoot.transform, false);

        // VBS end-caps & stainless guide rods (leaving translucent expanding bladder cleanly visible)
        CreatePrimitivePart("VBS_Cap_Fwd", PrimitiveType.Cylinder, z2.transform,
            new Vector3(0f, 0.04f, 0.64f), new Vector3(90f, 0f, 0f), new Vector3(0.26f, 0.022f, 0.26f), matTitanium);
        CreatePrimitivePart("VBS_Cap_Aft", PrimitiveType.Cylinder, z2.transform,
            new Vector3(0f, 0.04f, 0.34f), new Vector3(90f, 0f, 0f), new Vector3(0.26f, 0.022f, 0.26f), matTitanium);
        CreatePrimitivePart("VBS_Rod_Top", PrimitiveType.Cylinder, z2.transform,
            new Vector3(0f, 0.15f, 0.49f), new Vector3(90f, 0f, 0f), new Vector3(0.016f, 0.16f, 0.016f), matChrome);
        CreatePrimitivePart("VBS_Rod_Front", PrimitiveType.Cylinder, z2.transform,
            new Vector3(-0.11f, 0.04f, 0.49f), new Vector3(90f, 0f, 0f), new Vector3(0.016f, 0.16f, 0.016f), matChrome);

        // Expanding/contracting VBS Oil Bladder driven dynamically by telemetry vbsVolumeM3
        GameObject bladderGo = CreatePrimitivePart("Vbs_Active_Bladder", PrimitiveType.Sphere, z2.transform,
            new Vector3(0f, 0.04f, 0.49f), Vector3.zero, vbsBaseScale * 2f, matBladder);
        vbsBladder = bladderGo.transform;
        vbsBaseScale = vbsBladder.localScale;

        // 6-Axis IMU / FOG Navigation Block + Micro-Valve Manifold
        CreatePrimitivePart("FOG_IMU_Module", PrimitiveType.Cube, z2.transform,
            new Vector3(0.04f, 0.19f, 0.48f), Vector3.zero, new Vector3(0.11f, 0.065f, 0.12f), matPropBronze);
        CreatePrimitivePart("VBS_Hydraulic_Manifold", PrimitiveType.Cube, z2.transform,
            new Vector3(-0.04f, -0.11f, 0.48f), Vector3.zero, new Vector3(0.10f, 0.06f, 0.14f), matDarkFrame);

        // Ventral 180-deg Gimbaled 4-Beam DVL Housing + 4 Acoustic Rays
        GameObject dvlGo = new GameObject("DVL_4Beam_Emitter");
        dvlGo.transform.SetParent(enhRoot.transform, false);
        dvlGo.transform.localPosition = new Vector3(0f, -0.322f, 0.46f);
        dvlPodOrigin = dvlGo.transform;

        CreatePrimitivePart("DVL_Housing_Collar", PrimitiveType.Cylinder, dvlPodOrigin,
            new Vector3(0f, 0.025f, 0f), Vector3.zero, new Vector3(0.145f, 0.035f, 0.145f), matTitanium);
        for (int j = 0; j < 4; j++)
        {
            float yaw = (j * 90f + 45f) * Mathf.Deg2Rad;
            CreatePrimitivePart($"DVL_Janus_Transducer_{j + 1}", PrimitiveType.Cylinder, dvlPodOrigin,
                new Vector3(Mathf.Cos(yaw) * 0.036f, -0.004f, Mathf.Sin(yaw) * 0.036f),
                new Vector3(Mathf.Sin(yaw) * 28f, 0f, -Mathf.Cos(yaw) * 28f),
                new Vector3(0.038f, 0.012f, 0.038f), matPropBronze);
        }

        Shader unlit = Shader.Find("Universal Render Pipeline/Unlit");
        Material beamMat = unlit != null ? new Material(unlit) : null;
        if (beamMat != null) beamMat.color = new Color(0.15f, 0.95f, 0.85f, 0.25f);
        for (int j = 0; j < 4; j++)
        {
            GameObject bGo = new GameObject($"DVL_Beam_{j + 1}");
            bGo.transform.SetParent(dvlPodOrigin, false);
            LineRenderer lr = bGo.AddComponent<LineRenderer>();
            lr.useWorldSpace = true;
            lr.positionCount = 2;
            lr.startWidth = 0.014f;
            lr.endWidth = 0.055f;
            if (beamMat != null) lr.sharedMaterial = beamMat;
            dvlBeams[j] = lr;
        }

        // =========================================================================
        // ZONE 3 (z = -0.14 .. +0.26): 4 BATTERY CELLS, AVIONICS PCB & WIRING
        // =========================================================================
        GameObject z3 = new GameObject("Zone3_Power_Avionics_Bay");
        z3.transform.SetParent(enhRoot.transform, false);

        Vector2[] battOffsets = {
            new Vector2(-0.08f, -0.08f), new Vector2(0.08f, -0.08f),
            new Vector2(-0.08f, -0.17f), new Vector2(0.08f, -0.17f)
        };
        for (int bi = 0; bi < 4; bi++)
        {
            CreatePrimitivePart($"LiPo_Cell_{bi + 1}", PrimitiveType.Cylinder, z3.transform,
                new Vector3(battOffsets[bi].x, battOffsets[bi].y, 0.06f),
                new Vector3(90f, 0f, 0f),
                new Vector3(0.072f, 0.17f, 0.072f), matBatteryCell);
        }
        CreatePrimitivePart("Battery_Retention_Strap", PrimitiveType.Cube, z3.transform,
            new Vector3(0f, -0.125f, 0.06f), Vector3.zero, new Vector3(0.24f, 0.11f, 0.03f), matFinAccent);

        // Multi-Layer Avionics PCB + FPGA + Heatsink + Telemetry LED + Data Logger
        CreatePrimitivePart("Avionics_Main_PCB", PrimitiveType.Cube, z3.transform,
            new Vector3(0f, 0.07f, 0.06f), Vector3.zero, new Vector3(0.26f, 0.018f, 0.34f), matPcbGreen);
        CreatePrimitivePart("FPGA_Processor_IC", PrimitiveType.Cube, z3.transform,
            new Vector3(-0.03f, 0.095f, 0.10f), Vector3.zero, new Vector3(0.09f, 0.025f, 0.09f), matSiliconIc);
        CreatePrimitivePart("Power_Regulator_Heatsink", PrimitiveType.Cube, z3.transform,
            new Vector3(0.05f, 0.10f, -0.03f), Vector3.zero, new Vector3(0.07f, 0.032f, 0.11f), matChrome);
        CreatePrimitivePart("Sony_PCM_Recorder", PrimitiveType.Cube, z3.transform,
            new Vector3(-0.04f, 0.16f, 0.04f), Vector3.zero, new Vector3(0.11f, 0.045f, 0.15f), matTitanium);
        CreatePrimitivePart("PCB_Status_LED", PrimitiveType.Sphere, z3.transform,
            new Vector3(-0.11f, 0.095f, 0.17f), Vector3.zero, Vector3.one * 0.020f, pcbLedMat);

        // Color-coded CAN / Power bus harness
        CreatePrimitivePart("Harness_Power_Red", PrimitiveType.Cylinder, z3.transform,
            new Vector3(-0.15f, 0.02f, 0.06f), new Vector3(90f, 0f, 0f), new Vector3(0.016f, 0.19f, 0.016f), matFinAccent);
        CreatePrimitivePart("Harness_CAN_Cyan", PrimitiveType.Cylinder, z3.transform,
            new Vector3(-0.15f, -0.02f, 0.06f), new Vector3(90f, 0f, 0f), new Vector3(0.012f, 0.19f, 0.012f), matBatteryCell);

        // =========================================================================
        // ZONE 4 (z = -0.58 .. -0.14): 4 SIDE-INTEGRATED DUCTED FANS + DUAL ESCs
        // =========================================================================
        GameObject z4 = new GameObject("Zone4_ESC_Thruster_Bay");
        z4.transform.SetParent(enhRoot.transform, false);
        CreatePrimitivePart("ESC_Port_Heatsink", PrimitiveType.Cube, z4.transform,
            new Vector3(-0.09f, 0.03f, -0.36f), Vector3.zero, new Vector3(0.09f, 0.09f, 0.28f), matDuctAlloy);
        CreatePrimitivePart("ESC_Stbd_Heatsink", PrimitiveType.Cube, z4.transform,
            new Vector3(0.09f, 0.03f, -0.36f), Vector3.zero, new Vector3(0.09f, 0.09f, 0.28f), matDuctAlloy);

        // 4 Individually Spinning Side Ducted Fans (Port Fwd, Port Aft, Stbd Fwd, Stbd Aft)
        GameObject sideRoot = new GameObject("Side_Duct_Fans");
        sideRoot.transform.SetParent(enhRoot.transform, false);
        sideDuctFansRoot = sideRoot;

        Mesh sideShroudMesh = AUVMasterworkMeshes.BuildAirfoilShroudMesh("Side_Duct_Cowling", 0.068f, 0.094f, 0.095f, 24);
        Mesh sideBladeMesh = AUVMasterworkMeshes.BuildSkewedPropellerBlade("Side_Fan_Blade", 0.014f, 0.063f, 0.026f, 0.005f, 38f, 20f, 16f, 4, 6);

        string[] fanNames = { "Port_Fwd_Duct_Fan", "Port_Aft_Duct_Fan", "Stbd_Fwd_Duct_Fan", "Stbd_Aft_Duct_Fan" };
        Vector3[] fanPositions = {
            new Vector3(-0.312f, 0f, -0.20f),
            new Vector3(-0.308f, 0f, -0.50f),
            new Vector3( 0.312f, 0f, -0.20f),
            new Vector3( 0.308f, 0f, -0.50f)
        };
        float[] fanRotY = { -90f, -90f, 90f, 90f };

        for (int fi = 0; fi < 4; fi++)
        {
            fanGlowMats[fi] = MakeLitMat(litShader, new Color(0.05f, 0.65f, 0.95f), 0.1f, 0.85f);
            fanGlowMats[fi].EnableKeyword("_EMISSION");
            fanGlowMats[fi].SetColor("_EmissionColor", Color.black);
            sideImpellers[fi] = BuildSideDuctPod(
                fanNames[fi], sideRoot.transform, fanPositions[fi], fanRotY[fi],
                sideShroudMesh, sideBladeMesh, matDuctAlloy, matPropBronze, matChrome, fanGlowMats[fi]);
        }

        // =========================================================================
        // ZONE 5 (z = -0.94 .. -0.58): COPPER BRUSHLESS MOTOR, SHAFT & FIN SERVOS
        // =========================================================================
        GameObject z5 = new GameObject("Zone5_Motor_Servo_Bay");
        z5.transform.SetParent(enhRoot.transform, false);

        // Main Brushless Motor Housing with exposed copper stator coils + shaft
        CreatePrimitivePart("Main_Motor_Housing_Fwd", PrimitiveType.Cylinder, z5.transform,
            new Vector3(0f, 0f, -0.68f), new Vector3(90f, 0f, 0f), new Vector3(0.22f, 0.04f, 0.22f), matTitanium);
        CreatePrimitivePart("Main_Motor_Copper_Stator", PrimitiveType.Cylinder, z5.transform,
            new Vector3(0f, 0f, -0.76f), new Vector3(90f, 0f, 0f), new Vector3(0.195f, 0.06f, 0.195f), matCopperWinding);
        CreatePrimitivePart("Main_Motor_Housing_Aft", PrimitiveType.Cylinder, z5.transform,
            new Vector3(0f, 0f, -0.84f), new Vector3(90f, 0f, 0f), new Vector3(0.21f, 0.035f, 0.21f), matTitanium);
        CreatePrimitivePart("Main_Prop_DriveShaft", PrimitiveType.Cylinder, z5.transform,
            new Vector3(0f, 0f, -1.03f), new Vector3(90f, 0f, 0f), new Vector3(0.032f, 0.20f, 0.032f), matChrome);

        // 4 Radial Fin Servos
        float[] finAngles = { 45f, 135f, -135f, -45f };
        for (int i = 0; i < 4; i++)
        {
            Vector3 dir = Quaternion.Euler(0f, 0f, finAngles[i]) * new Vector3(0f, 0.115f, -0.89f);
            CreatePrimitivePart($"Fin_Servo_{i + 1}", PrimitiveType.Cube, z5.transform,
                dir, new Vector3(0f, 0f, finAngles[i]), new Vector3(0.036f, 0.065f, 0.075f), matDarkFrame);
        }

        // =========================================================================
        // ZONE 6 (z = -1.25 .. -0.94): SWEPT NACA X-STERN FINS & SHROUDED 6-BLADE PROP
        // =========================================================================
        Mesh finMesh = AUVMasterworkMeshes.BuildSweptNacaFin("XStern_NACA_Fin", 0.23f, 0.18f, 0.135f, 0.024f, 0.055f);
        for (int i = 0; i < 4; i++)
        {
            GameObject finMount = new GameObject($"XStern_Fin_{i + 1}");
            finMount.transform.SetParent(enhRoot.transform, false);
            finMount.transform.localPosition = new Vector3(0f, 0f, -1.02f);
            finMount.transform.localRotation = Quaternion.Euler(0f, 0f, finAngles[i]);

            float mountR = AUVMasterworkMeshes.EvaluateHullRadius(-1.02f) - 0.01f;
            GameObject finPivot = CreateCustomMeshPart("Deflection_Pivot", finMount.transform, finMesh, matFinAccent);
            finPivot.transform.localPosition = new Vector3(0f, mountR, 0f);
            finBlades[i] = finPivot.transform;
        }

        GameObject aftAssembly = new GameObject("Aft_Prop_Assembly");
        aftAssembly.transform.SetParent(enhRoot.transform, false);
        aftAssembly.transform.localPosition = new Vector3(0f, 0f, -1.21f);

        CreateCustomMeshPart(
            "Propeller_Shroud",
            aftAssembly.transform,
            AUVMasterworkMeshes.BuildAirfoilShroudMesh("Kort_Nozzle_Shroud", 0.205f, 0.242f, 0.175f, 36),
            matTitanium);

        for (int v = 0; v < 4; v++)
        {
            GameObject vane = CreatePrimitivePart($"Guide_Vane_{v + 1}", PrimitiveType.Cube, aftAssembly.transform,
                Quaternion.Euler(0f, 0f, v * 90f) * new Vector3(0f, 0.125f, 0.048f),
                new Vector3(0f, 0f, v * 90f),
                new Vector3(0.010f, 0.17f, 0.065f),
                matTitanium);
        }

        GameObject propGo = new GameObject("Main_Propeller");
        propGo.transform.SetParent(aftAssembly.transform, false);
        propGo.transform.localPosition = new Vector3(0f, 0f, -0.022f);
        mainPropeller = propGo.transform;

        CreatePrimitivePart("Prop_Spinner", PrimitiveType.Sphere, mainPropeller,
            new Vector3(0f, 0f, -0.024f), Vector3.zero, new Vector3(0.072f, 0.072f, 0.15f), matPropBronze);

        Mesh aftBladeMesh = AUVMasterworkMeshes.BuildSkewedPropellerBlade(
            "Aft_Prop_Blade", 0.028f, 0.192f, 0.068f, 0.012f, 44f, 22f, 22f, 6, 8);
        for (int b = 0; b < 6; b++)
        {
            GameObject bladePivot = CreateCustomMeshPart($"Blade_{b + 1}", mainPropeller, aftBladeMesh, matPropBronze);
            bladePivot.transform.localRotation = Quaternion.Euler(0f, 0f, b * 60f);
        }

        // Cavitation Bubble Wake + DRFM Sonar Ring
        wakePs = CreateWakeBubbleSystem(enhRoot.transform);
        sonarPulseRing = CreateSonarPulseRing(enhRoot.transform, unlit, out sonarPulseLine);

        AUV_Telemetry_Client client = GetComponent<AUV_Telemetry_Client>();
        if (client != null)
        {
            client.mainPropeller = mainPropeller;
            client.wakeParticles = wakePs;
        }
        SetupWaypointAndUkfVisuals(litShader, client);
        ApplyVariantState();
    }

    private void RebindExistingOverlay(Transform enh)
    {
        mainPropeller = enh.Find("Aft_Prop_Assembly/Main_Propeller");
        Transform cover = enh.Find("Hull_Port_Cover");
        if (cover != null) simplifiedHullRoot = cover.gameObject;

        sideDuctFansRoot = enh.Find("Side_Duct_Fans")?.gameObject;
        if (sideDuctFansRoot != null)
        {
            string[] fanNames = { "Port_Fwd_Duct_Fan", "Port_Aft_Duct_Fan", "Stbd_Fwd_Duct_Fan", "Stbd_Aft_Duct_Fan" };
            for (int fi = 0; fi < 4; fi++)
            {
                Transform f = sideDuctFansRoot.transform.Find(fanNames[fi]);
                if (f != null)
                {
                    sideImpellers[fi] = f.Find("Impeller");
                    var glowMr = f.Find("Intake_Glow_Ring")?.GetComponent<MeshRenderer>();
                    if (glowMr != null) fanGlowMats[fi] = glowMr.sharedMaterial;
                }
            }
        }
        for (int i = 0; i < 4; i++)
        {
            finBlades[i] = enh.Find($"XStern_Fin_{i + 1}/Deflection_Pivot");
        }
        vbsBladder = enh.Find("Zone2_VBS_Nav_Bay/Vbs_Active_Bladder");
        if (vbsBladder != null) vbsBaseScale = new Vector3(0.22f, 0.22f, 0.22f);

        dvlPodOrigin = enh.Find("DVL_4Beam_Emitter");
        if (dvlPodOrigin != null)
        {
            for (int j = 0; j < 4; j++)
            {
                dvlBeams[j] = dvlPodOrigin.Find($"DVL_Beam_{j + 1}")?.GetComponent<LineRenderer>();
            }
        }
        sonarPulseRing = enh.Find("DRFM_Sonar_Ring");
        if (sonarPulseRing != null) sonarPulseLine = sonarPulseRing.GetComponent<LineRenderer>();

        Transform strobeT = enh.Find("Zone1_Bow_Acoustic_Array/Dorsal_Strobe");
        if (strobeT != null)
        {
            strobeMat = strobeT.GetComponent<MeshRenderer>()?.sharedMaterial;
            dorsalStrobe = strobeT.Find("Strobe_PointLight")?.GetComponent<Light>();
        }
        Transform ledT = enh.Find("Zone3_Power_Avionics_Bay/PCB_Status_LED");
        if (ledT != null) pcbLedMat = ledT.GetComponent<MeshRenderer>()?.sharedMaterial;

        wakePs = enh.Find("Prop_Wake_Particles")?.GetComponent<ParticleSystem>();
    }

    public void SetTelemetryActuators(float aftRpm, float sideFanRpm, Vector4 finAnglesRad)
    {
        currentAftRpm = aftRpm;
        currentSideRpms = new Vector4(sideFanRpm, -sideFanRpm, sideFanRpm, -sideFanRpm);
        currentFinAnglesRad = finAnglesRad;
    }

    public void SetTelemetryActuators(float aftRpm, Vector4 sideFanRpms, Vector4 finAnglesRad, float vbsVolumeM3)
    {
        currentAftRpm = aftRpm;
        currentSideRpms = sideFanRpms;
        currentFinAnglesRad = finAnglesRad;
        currentVbsVolM3 = vbsVolumeM3;
    }

    public void SetVariant(VisualVariant variant)
    {
        activeVariant = variant;
        ApplyVariantState();
    }

    public void SetSideFansEnabled(bool enabled)
    {
        sideDuctFansEnabled = enabled;
        ApplyVariantState();
    }

    public void SetCutawayMode(bool showClosedHull)
    {
        SetVariant(showClosedHull ? VisualVariant.SimplifiedHull : VisualVariant.EnhancedRestored);
    }

    public void ApplyVariantState()
    {
        bool showMasterwork = activeVariant == VisualVariant.EnhancedRestored || activeVariant == VisualVariant.SimplifiedHull;
        if (originalTripoObject != null)
        {
            originalTripoObject.SetActive(activeVariant == VisualVariant.OriginalCutaway);
        }
        if (enhancedOverlayRoot != null)
        {
            enhancedOverlayRoot.SetActive(showMasterwork);
        }
        if (simplifiedHullRoot != null)
        {
            simplifiedHullRoot.SetActive(activeVariant == VisualVariant.SimplifiedHull);
        }
        if (sideDuctFansRoot != null)
        {
            sideDuctFansRoot.SetActive(showMasterwork && sideDuctFansEnabled);
        }
    }

    void Update()
    {
        if (dorsalStrobe != null)
        {
            float pulse = Mathf.Pow(0.5f + 0.5f * Mathf.Sin(Time.time * 4.5f), 4f);
            dorsalStrobe.intensity = 0.4f + 2.2f * pulse;
            if (strobeMat != null)
            {
                strobeMat.SetColor("_EmissionColor", new Color(0.15f, 1.0f, 1.3f) * (0.6f + 2.0f * pulse));
            }
        }
        if (pcbLedMat != null)
        {
            float beat = (Mathf.Sin(Time.time * 8f) > 0.2f) ? 2.4f : 0.25f;
            pcbLedMat.SetColor("_EmissionColor", new Color(0.18f, 1.0f, 0.42f) * beat);
        }

        bool showMasterwork = activeVariant == VisualVariant.EnhancedRestored || activeVariant == VisualVariant.SimplifiedHull;
        if (showMasterwork && sideDuctFansEnabled)
        {
            // Spin all 4 side ducted fans individually from telemetry [PF, PA, SF, SA]
            for (int fi = 0; fi < 4; fi++)
            {
                float rpm = currentSideRpms[fi];
                if (sideImpellers[fi] != null)
                {
                    // Convert RPM -> deg/s (6 deg per RPM*s), visually clear even at low RPM
                    float degPerSec = Mathf.Clamp(rpm * 1.6f, -2800f, 2800f);
                    sideImpellers[fi].Rotate(Vector3.forward, degPerSec * Time.deltaTime, Space.Self);
                }
                if (fanGlowMats[fi] != null)
                {
                    float norm = Mathf.Clamp01(Mathf.Abs(rpm) / 1800f);
                    fanGlowMats[fi].SetColor("_EmissionColor", new Color(0.1f, 0.75f, 1.0f) * (norm * 1.8f));
                }
            }
        }

        // Dynamic VBS oil bladder volumetric response (-0.002 .. +0.002 m^3 -> visible expansion)
        if (vbsBladder != null && showMasterwork)
        {
            float factor = Mathf.Clamp(1.0f + currentVbsVolM3 * 165f, 0.66f, 1.38f);
            vbsBladder.localScale = new Vector3(
                vbsBaseScale.x * factor,
                vbsBaseScale.y * factor,
                vbsBaseScale.z * (0.85f + 0.15f * factor));
        }

        // Deflect X-stern control fins dynamically
        for (int i = 0; i < 4; i++)
        {
            if (finBlades[i] != null)
            {
                float deflDeg = Mathf.Clamp(currentFinAnglesRad[i] * Mathf.Rad2Deg, -25f, 25f);
                finBlades[i].localRotation = Quaternion.Euler(0f, deflDeg, 0f);
            }
        }

        // Update 4-beam Janus DVL acoustic rays to seabed (-75m)
        if (dvlPodOrigin != null && showMasterwork)
        {
            Vector3[] dirs = {
                new Vector3(0.35f, -1f, 0.35f).normalized,
                new Vector3(-0.35f, -1f, 0.35f).normalized,
                new Vector3(0.35f, -1f, -0.35f).normalized,
                new Vector3(-0.35f, -1f, -0.35f).normalized
            };
            Vector3 p0 = dvlPodOrigin.position;
            float dy = Mathf.Max(2f, p0.y + 75f);
            for (int j = 0; j < 4; j++)
            {
                if (dvlBeams[j] == null) continue;
                dvlBeams[j].enabled = showDvlBeams;
                if (showDvlBeams)
                {
                    Vector3 worldDir = dvlPodOrigin.TransformDirection(dirs[j]);
                    float t = worldDir.y < -0.05f ? dy / -worldDir.y : 25f;
                    dvlBeams[j].SetPosition(0, p0);
                    dvlBeams[j].SetPosition(1, p0 + worldDir * Mathf.Min(t, 45f));
                }
            }
        }

        // H. Compact forward DRFM sonar pulse animation right ahead of Rho-C nose
        if (sonarPulseRing != null && showMasterwork)
        {
            float cyc = Application.isPlaying ? Mathf.Repeat(Time.time * 0.55f, 1f) : 0.2f;
            float scale = Mathf.Lerp(0.24f, 0.85f, cyc);
            sonarPulseRing.localPosition = new Vector3(0f, 0f, 1.28f + cyc * 1.1f);
            sonarPulseRing.localScale = new Vector3(scale, scale, 1f);
            if (sonarPulseLine != null)
            {
                Color c = new Color(0.15f, 0.95f, 1.0f, (1f - cyc) * 0.34f);
                sonarPulseLine.startColor = c;
                sonarPulseLine.endColor = c;
            }
        }

        if (waypointBeacon != null)
        {
            float s = 0.32f + 0.04f * Mathf.Sin(Time.time * 3.2f);
            waypointBeacon.localScale = Vector3.one * s;
            if (plumbLine != null)
            {
                plumbLine.SetPosition(0, waypointBeacon.position);
                plumbLine.SetPosition(1, new Vector3(waypointBeacon.position.x, -75f, waypointBeacon.position.z));
            }
        }
    }

    private ParticleSystem CreateWakeBubbleSystem(Transform parent)
    {
        GameObject wakeGo = new GameObject("Prop_Wake_Particles");
        wakeGo.transform.SetParent(parent, false);
        wakeGo.transform.localPosition = new Vector3(0f, 0f, -1.36f);
        wakeGo.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);

        ParticleSystem ps = wakeGo.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startLifetime = new ParticleSystem.MinMaxCurve(1.4f, 2.6f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.6f, 1.8f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.018f, 0.068f);
        main.gravityModifier = -0.16f; // Buoyant micro-bubbles rising slowly toward surface
        main.startColor = new Color(0.75f, 0.95f, 1.0f, 0.55f);
        main.maxParticles = 190;

        var emission = ps.emission;
        emission.rateOverTime = 24f;

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 12f;
        shape.radius = 0.14f;

        var noise = ps.noise;
        noise.enabled = true;
        noise.strength = 0.22f;
        noise.frequency = 0.65f;
        noise.quality = ParticleSystemNoiseQuality.Medium;

        var sizeOverLifetime = ps.sizeOverLifetime;
        sizeOverLifetime.enabled = true;
        AnimationCurve sc = new AnimationCurve(
            new Keyframe(0f, 0.55f),
            new Keyframe(0.35f, 1.0f),
            new Keyframe(1.0f, 0.15f));
        sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(1f, sc);

        var psRenderer = wakeGo.GetComponent<ParticleSystemRenderer>();
        Shader pShader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (pShader == null) pShader = Shader.Find("Sprites/Default");
        if (pShader != null)
        {
            Material pMat = new Material(pShader);
            pMat.SetFloat("_Surface", 1f);
            pMat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            pMat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            pMat.SetInt("_ZWrite", 0);
            pMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            pMat.renderQueue = 3000;
            pMat.SetTexture("_BaseMap", CreateSpecularBubbleTexture());
            pMat.SetColor("_BaseColor", new Color(0.82f, 0.96f, 1.0f, 0.52f));
            psRenderer.sharedMaterial = pMat;
        }
        return ps;
    }

    private static Transform CreateSonarPulseRing(Transform parent, Shader unlit, out LineRenderer lineOut)
    {
        GameObject ringGo = new GameObject("DRFM_Sonar_Ring");
        ringGo.transform.SetParent(parent, false);
        ringGo.transform.localPosition = new Vector3(0f, 0f, 1.34f);
        ringGo.transform.localScale = new Vector3(0.38f, 0.38f, 1f);
        lineOut = ringGo.AddComponent<LineRenderer>();
        lineOut.useWorldSpace = false;
        lineOut.loop = true;
        lineOut.positionCount = 32;
        lineOut.startWidth = 0.016f;
        lineOut.endWidth = 0.016f;
        for (int s = 0; s < 32; s++)
        {
            float a = (float)s / 32f * Mathf.PI * 2f;
            lineOut.SetPosition(s, new Vector3(Mathf.Cos(a) * 0.5f, Mathf.Sin(a) * 0.5f, 0f));
        }
        if (unlit != null)
        {
            Material m = new Material(unlit) { color = new Color(0.15f, 0.95f, 1.0f, 0.45f) };
            lineOut.sharedMaterial = m;
        }
        return ringGo.transform;
    }

    private void SetupWaypointAndUkfVisuals(Shader litShader, AUV_Telemetry_Client client)
    {
        GameObject wp = GameObject.Find("Target_Waypoint");
        if (wp != null)
        {
            waypointBeacon = wp.transform;
            Material wpMat = MakeLitMat(litShader, new Color(0.1f, 0.9f, 1.0f), 0.1f, 0.8f);
            wpMat.EnableKeyword("_EMISSION");
            wpMat.SetColor("_EmissionColor", new Color(0.15f, 1.6f, 2.2f));
            var mr = wp.GetComponent<MeshRenderer>();
            if (mr != null) mr.sharedMaterial = wpMat;

            plumbLine = wp.GetComponent<LineRenderer>();
            if (plumbLine == null) plumbLine = wp.AddComponent<LineRenderer>();
            plumbLine.positionCount = 2;
            plumbLine.startWidth = 0.028f;
            plumbLine.endWidth = 0.028f;
            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit");
            if (unlit != null)
            {
                plumbLine.sharedMaterial = new Material(unlit) { color = new Color(0.1f, 0.85f, 1.0f, 0.45f) };
            }
        }

        if (client != null && client.ukfMarker == null)
        {
            GameObject ukfGo = GameObject.Find("UKF_Estimate_Marker");
            if (ukfGo == null)
            {
                ukfGo = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                ukfGo.name = "UKF_Estimate_Marker";
                SafeDestroy(ukfGo.GetComponent<Collider>());
                ukfGo.transform.localScale = Vector3.one * 0.13f;
                Material ukfMat = MakeLitMat(litShader, new Color(0.2f, 1.0f, 0.7f), 0.0f, 0.7f);
                ukfMat.EnableKeyword("_EMISSION");
                ukfMat.SetColor("_EmissionColor", new Color(0.1f, 1.4f, 0.8f));
                ukfGo.GetComponent<MeshRenderer>().sharedMaterial = ukfMat;
            }
            client.ukfMarker = ukfGo.transform;
        }
    }

    private static Transform BuildSideDuctPod(
        string name, Transform parent, Vector3 localPos, float rotYDeg,
        Mesh shroudMesh, Mesh bladeMesh, Material shroudMat, Material bladeMat, Material hubMat, Material glowMat)
    {
        GameObject pod = new GameObject(name);
        pod.transform.SetParent(parent, false);
        pod.transform.localPosition = localPos;
        pod.transform.localRotation = Quaternion.Euler(0f, rotYDeg, 0f);

        CreateCustomMeshPart("Duct_Shroud", pod.transform, shroudMesh, shroudMat);

        // Glowing thrust ring inside shroud throat
        GameObject ring = CreateCustomMeshPart("Intake_Glow_Ring", pod.transform,
            AUVMasterworkMeshes.BuildBulkheadRingMesh("GlowRing", 0.065f, 0.070f, 0.012f, 24), glowMat);
        ring.transform.localPosition = new Vector3(0f, 0f, 0.036f);

        // 3 Stator mounting struts
        for (int s = 0; s < 3; s++)
        {
            float a = s * 120f;
            CreatePrimitivePart($"Stator_Strut_{s + 1}", PrimitiveType.Cube, pod.transform,
                Quaternion.Euler(0f, 0f, a) * new Vector3(0f, 0.042f, -0.025f),
                new Vector3(0f, 0f, a), new Vector3(0.006f, 0.056f, 0.014f), shroudMat);
        }

        GameObject impGo = new GameObject("Impeller");
        impGo.transform.SetParent(pod.transform, false);

        CreatePrimitivePart("Motor_Hub", PrimitiveType.Cylinder, impGo.transform,
            Vector3.zero, new Vector3(90f, 0f, 0f), new Vector3(0.030f, 0.028f, 0.030f), hubMat);

        for (int i = 0; i < 6; i++)
        {
            GameObject bl = CreateCustomMeshPart($"Blade_{i + 1}", impGo.transform, bladeMesh, bladeMat);
            bl.transform.localRotation = Quaternion.Euler(0f, 0f, i * 60f);
        }

        return impGo.transform;
    }

    private static void CreateHydrophonePod(string name, Transform parent, float sideSign, Material bodyMat, Material tipMat)
    {
        CreatePrimitivePart($"{name}_Pylon", PrimitiveType.Cube, parent,
            new Vector3(sideSign * 0.312f, 0f, 0.74f), Vector3.zero, new Vector3(0.045f, 0.018f, 0.045f), bodyMat);
        CreatePrimitivePart(name, PrimitiveType.Capsule, parent,
            new Vector3(sideSign * 0.336f, 0f, 0.75f), new Vector3(90f, 0f, 0f), new Vector3(0.036f, 0.088f, 0.036f), bodyMat);
        CreatePrimitivePart($"{name}_Tip", PrimitiveType.Sphere, parent,
            new Vector3(sideSign * 0.336f, 0f, 0.838f), Vector3.zero, Vector3.one * 0.034f, tipMat);
    }

    private static GameObject CreateCustomMeshPart(string name, Transform parent, Mesh mesh, Material mat)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>().sharedMaterial = mat;
        return go;
    }

    private static GameObject CreatePrimitivePart(
        string name, PrimitiveType type, Transform parent,
        Vector3 localPos, Vector3 localEuler, Vector3 localScale, Material mat)
    {
        GameObject go = GameObject.CreatePrimitive(type);
        go.name = name;
        SafeDestroy(go.GetComponent<Collider>());
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localRotation = Quaternion.Euler(localEuler);
        go.transform.localScale = localScale;
        go.GetComponent<MeshRenderer>().sharedMaterial = mat;
        return go;
    }

    private static Material MakeLitMat(Shader shader, Color color, float metallic, float smoothness)
    {
        Material m = new Material(shader);
        m.SetColor("_BaseColor", color);
        m.SetFloat("_Metallic", metallic);
        m.SetFloat("_Smoothness", smoothness);
        return m;
    }

    private static Material MakeTransparentMat(Shader shader, Color color, float metallic, float smoothness)
    {
        Material m = MakeLitMat(shader, color, metallic, smoothness);
        m.SetFloat("_Surface", 1f);
        m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
        m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        m.SetInt("_ZWrite", 0);
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.renderQueue = 3000;
        return m;
    }

    /// <summary>
    /// Crisp rim-lit spherical bubble texture (specular highlight + hollow bright meniscus).
    /// </summary>
    private static Texture2D CreateSpecularBubbleTexture()
    {
        const int sz = 48;
        Texture2D tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
        float c = (sz - 1) * 0.5f;
        for (int py = 0; py < sz; py++)
        {
            for (int px = 0; px < sz; px++)
            {
                float dx = (px - c) / c;
                float dy = (py - c) / c;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                if (r > 1.0f)
                {
                    tex.SetPixel(px, py, Color.clear);
                    continue;
                }
                float rim = Mathf.Pow(r, 2.4f) * (1f - r) * 3.8f;
                float spec = Mathf.Exp(-((dx + 0.35f) * (dx + 0.35f) + (dy - 0.35f) * (dy - 0.35f)) * 18f);
                float alpha = Mathf.Clamp01(0.18f * (1f - r * r) + rim + spec * 0.9f);
                tex.SetPixel(px, py, new Color(1f, 1f, 1f, alpha));
            }
        }
        tex.Apply();
        return tex;
    }
}
