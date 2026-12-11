using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// V4.1 multi-part CAD-grade 6-zone Bespoke Masterwork AUV rig with LODGroup,
/// preserved original Tripo fallback, cutaway/closed hull switching,
/// 4 flush side ducted fans + per-fan micro-bubbles, rear shrouded 6-blade propeller,
/// pill-tank VBS bladder, CNC IMU, gimbaled DVL, Sony PCM-D50 PCB, and wake bubbles.
/// </summary>
[DisallowMultipleComponent]
public class AUVVisualRig : MonoBehaviour
{
    public enum VisualVariant
    {
        EnhancedRestored = 0,     // Bespoke 6-Zone CAD Masterwork (Port Cutaway Open)
        OriginalCutaway = 1,      // Preserved Original Tripo Reference Mesh
        SimplifiedHull = 2,       // Bespoke Masterwork (Closed Hydrodynamic Hull)
        GhostComparison = 3,      // Enhanced Masterwork + Semi-Transparent Ghost Reference Overlay
        SideBySideComparison = 4  // Enhanced at Origin + Reference Vehicle Offset Portward (-1.15m)
    }

    [Header("Variant & Optional Components")]
    public VisualVariant activeVariant = VisualVariant.EnhancedRestored;
    public bool sideDuctFansEnabled = true;
    public bool showDvlBeams = true;
    public bool showWakeBubbles = true;
    public bool inspectionModeIsolated = false;
    public bool headlightEnabled = true;
    public bool interiorLightEnabled = true;
    public bool undersideLightEnabled = true;
    public bool searchlightEnabled = true;
    [Range(0.2f, 2.0f)]
    public float lightIntensityScale = 1.0f;
    [Range(0.25f, 2.0f)]
    public float bubbleIntensityScale = 1.0f;

    [Header("References")]
    public GameObject originalTripoObject;
    public GameObject enhancedOverlayRoot;
    public GameObject simplifiedHullRoot; // Port Cutaway Cover fairing when closed
    public GameObject sideDuctFansRoot;
    public GameObject lod1SimpleRoot;

    private Light dorsalStrobe;
    private Light headlightPortSpot;
    private Light headlightStbdSpot;
    private Light interiorFillLight;
    private Light undersideSpotLight;
    private Light searchSpotLight;
    private Light hullFillLight;
    private GameObject ghostReferenceRoot;
    private Renderer strobeRenderer;
    private Renderer pcbLedRenderer;
    private Renderer interiorLedStripRenderer;
    private Renderer internalKeelLedRenderer;
    private Renderer internalRingLedRenderer;
    private readonly Renderer[] fanGlowRenderers = new Renderer[4];
    private readonly Renderer[] vertFanGlowRenderers = new Renderer[4];
    private readonly Dictionary<Renderer, Material[]> cachedOperationalMats = new Dictionary<Renderer, Material[]>();
    private Material operationalGhostMat;
    private MaterialPropertyBlock emissionMpb;
    private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
    private float cachedSeabedY = -75f;
    private bool seabedResolved = false;

    private Transform mainPropeller;
    private readonly Transform[] sideImpellers = new Transform[4]; // PF, PA, SF, SA (Horizontal)
    private readonly Transform[] vertImpellers = new Transform[4]; // V_PF, V_PA, V_SF, V_SA (Vertical)
    private readonly ParticleSystem[] sideBubblePs = new ParticleSystem[4];
    private readonly ParticleSystem[] vertBubblePs = new ParticleSystem[4];
    private readonly Transform[] finBlades = new Transform[4];
    private Transform vbsBladder;
    private Vector3 vbsBaseScale = new Vector3(0.14f, 0.14f, 0.24f);

    private Transform dvlPodOrigin;
    private readonly LineRenderer[] dvlBeams = new LineRenderer[4];
    private Transform sonarPulseRing;
    private LineRenderer sonarPulseLine;
    private Transform waypointBeacon;
    private LineRenderer plumbLine;
    private ParticleSystem wakePs;
    private ParticleSystem fineMistPs;

    private float currentAftRpm = 0f;
    private Vector4 currentSideRpms = Vector4.zero; // PF, PA, SF, SA
    private Vector4 currentVertRpms = Vector4.zero; // V_PF, V_PA, V_SF, V_SA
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
        // 1. Preserve original Tripo asset intact for comparison toggle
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

        Transform legacySimple = transform.Find("AUV_Hull_Rig");
        if (legacySimple != null) SafeDestroy(legacySimple.gameObject);

        // 2. Rebind if already built with V4.1 4x90-deg symmetrical 8-fan + decoupled DVL layout
        Transform existingDvlRoot = transform.Find("DVL_4Beam_Emitter");
        Transform existingEnh = transform.Find("AUV_Enhanced_Overlay");
        if (existingEnh != null)
        {
            Transform shellChk = existingEnh.Find("Outer_Hull_Structure/Hull_Starboard_Shell");
            MeshFilter shellMf = shellChk != null ? shellChk.GetComponent<MeshFilter>() : null;
            MeshRenderer shellMr = shellChk != null ? shellChk.GetComponent<MeshRenderer>() : null;
            Transform pfFan = existingEnh.Find("Side_Duct_Fans/Port_Fwd_Duct_Fan");
            Transform vsaFan = existingEnh.Find("Side_Duct_Fans/Vert_Stbd_Aft_Fan");
            Transform ledKeelChk = existingEnh.Find("Outer_Hull_Structure/Interior_LED_Channel_Keel");
            bool validAssets = existingDvlRoot != null &&
                               shellMf != null && shellMf.sharedMesh != null &&
                               shellMr != null && shellMr.sharedMaterial != null &&
                               pfFan != null && Mathf.Abs(pfFan.localPosition.z - 0.42f) < 0.02f &&
                               vsaFan != null && Mathf.Abs(vsaFan.localPosition.y - 0.215f) < 0.02f &&
                               ledKeelChk != null;
            if (validAssets &&
                existingEnh.Find("Zone2_VBS_Nav_Bay/Vbs_Pressure_Vessel") != null &&
                pfFan.Find("Impeller") != null)
            {
                enhancedOverlayRoot = existingEnh.gameObject;
                RebindExistingOverlay(existingEnh);
                CacheOperationalMaterials();
                ApplyVariantState();
                return;
            }
            SafeDestroy(existingEnh.gameObject);
        }
        if (existingDvlRoot != null) SafeDestroy(existingDvlRoot.gameObject);

        Transform oldLod1 = transform.Find("AUV_LOD1_Distance");
        if (oldLod1 != null) SafeDestroy(oldLod1.gameObject);

        Shader litShader = Shader.Find("Universal Render Pipeline/Lit");
        if (litShader == null) litShader = Shader.Find("Standard");

        Texture2D hullTex = AUVMasterworkMeshes.CreateCompositeHullTexture();
        Texture2D hullNorm = AUVMasterworkMeshes.CreateCompositeHullNormalMap();

        // Restrained, engineered PBR material palette (non-plastic, calibrated specular)
        Material matHullComposite = MakeLitMat(litShader, Color.white, 0.46f, 0.56f);
        matHullComposite.SetTexture("_BaseMap", hullTex);
        matHullComposite.SetTexture("_BumpMap", hullNorm);
        matHullComposite.SetFloat("_BumpScale", 0.45f);
        matHullComposite.EnableKeyword("_NORMALMAP");

        Material matTitanium = MakeLitMat(litShader, new Color(0.35f, 0.41f, 0.48f), 0.72f, 0.48f);
        Material matVesselSilver = MakeLitMat(litShader, new Color(0.64f, 0.69f, 0.75f), 0.28f, 0.26f);
        matVesselSilver.EnableKeyword("_EMISSION");
        matVesselSilver.SetColor("_EmissionColor", new Color(0.05f, 0.08f, 0.11f));
        Material matVbsBand = MakeLitMat(litShader, new Color(0.24f, 0.50f, 0.62f), 0.60f, 0.52f);
        Material matDarkFrame = MakeLitMat(litShader, new Color(0.22f, 0.26f, 0.31f), 0.50f, 0.40f);
        matDarkFrame.EnableKeyword("_EMISSION");
        matDarkFrame.SetColor("_EmissionColor", new Color(0.025f, 0.045f, 0.06f));
        Material matChrome = MakeLitMat(litShader, new Color(0.72f, 0.76f, 0.80f), 0.78f, 0.52f);
        Material matPropBronze = MakeLitMat(litShader, new Color(0.84f, 0.64f, 0.28f), 0.90f, 0.74f);
        Material matCopperWinding = MakeLitMat(litShader, new Color(0.80f, 0.42f, 0.16f), 0.92f, 0.72f);
        Material matFinAccent = MakeLitMat(litShader, new Color(0.86f, 0.40f, 0.12f), 0.35f, 0.54f);
        Material matBatteryCell = MakeLitMat(litShader, new Color(0.16f, 0.44f, 0.74f), 0.22f, 0.55f);
        Material matPcbGreen = MakeLitMat(litShader, new Color(0.06f, 0.42f, 0.25f), 0.14f, 0.44f);
        Material matSiliconIc = MakeLitMat(litShader, new Color(0.08f, 0.09f, 0.11f), 0.10f, 0.34f);
        Material matDuctAlloy = MakeLitMat(litShader, new Color(0.18f, 0.23f, 0.30f), 0.82f, 0.62f);

        Material matGlassDome = MakeTransparentMat(litShader, new Color(0.68f, 0.90f, 1.0f, 0.20f), 0.06f, 0.96f);
        Material matProjectorGlass = MakeTransparentMat(litShader, new Color(0.76f, 0.94f, 1.0f, 0.32f), 0.08f, 0.96f);
        Material matBladder = MakeTransparentMat(litShader, new Color(0.95f, 0.68f, 0.16f, 0.84f), 0.08f, 0.68f);

        Material strobeMat = MakeLitMat(litShader, new Color(0.15f, 0.92f, 1.0f), 0.0f, 0.9f);
        strobeMat.EnableKeyword("_EMISSION");
        strobeMat.SetColor("_EmissionColor", new Color(0.2f, 2.0f, 2.6f));

        Material pcbLedMat = MakeLitMat(litShader, new Color(0.2f, 1.0f, 0.45f), 0.0f, 0.85f);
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

        CreateCustomMeshPart(
            "Hull_Starboard_Shell",
            shellGroup.transform,
            AUVMasterworkMeshes.BuildSplitHullShell("Hull_Starboard_Shell", -114f, 114f, -1.21f, 0.73f, 0.016f, 28, 32),
            matHullComposite);

        GameObject portCover = CreateCustomMeshPart(
            "Hull_Port_Cover",
            enhRoot.transform,
            AUVMasterworkMeshes.BuildSplitHullShell("Hull_Port_Cover", 114f, 246f, -1.21f, 0.73f, 0.016f, 28, 20),
            matHullComposite);
        simplifiedHullRoot = portCover;

        // Longitudinal cutaway edge rails, keel tray & dorsal antenna mast
        CreatePrimitivePart("Internal_Keel_Tray", PrimitiveType.Cube, shellGroup.transform,
            new Vector3(0.02f, -0.225f, 0.02f), Vector3.zero, new Vector3(0.32f, 0.022f, 1.56f), matDarkFrame);
        CreatePrimitivePart("Internal_Center_Spine", PrimitiveType.Cylinder, shellGroup.transform,
            new Vector3(0.06f, 0.215f, 0.04f), new Vector3(90f, 0f, 0f), new Vector3(0.024f, 0.76f, 0.024f), matChrome);
        CreatePrimitivePart("Dorsal_Fairing_Ridge", PrimitiveType.Cube, shellGroup.transform,
            new Vector3(0f, 0.312f, 0.02f), Vector3.zero, new Vector3(0.062f, 0.032f, 1.32f), matTitanium);
        CreatePrimitivePart("Comms_Antenna_Mast", PrimitiveType.Cylinder, shellGroup.transform,
            new Vector3(0f, 0.42f, -0.08f), new Vector3(-12f, 0f, 0f), new Vector3(0.010f, 0.11f, 0.010f), matDarkFrame);
        // Concealed frosted LED diffuser strips & rings (natural diffuse interior illumination, no bare point bulbs)
        Material matConcealedLed = MakeLitMat(litShader, new Color(0.72f, 0.94f, 0.98f), 0.0f, 0.25f);
        matConcealedLed.EnableKeyword("_EMISSION");
        matConcealedLed.SetColor("_EmissionColor", new Color(0.52f, 0.82f, 0.92f));
        GameObject ledStrip = CreatePrimitivePart("Interior_LED_Channel_Top", PrimitiveType.Cube, shellGroup.transform,
            new Vector3(0.03f, 0.205f, 0.02f), Vector3.zero, new Vector3(0.028f, 0.014f, 1.48f), matConcealedLed);
        interiorLedStripRenderer = ledStrip.GetComponent<Renderer>();
        GameObject ledKeel = CreatePrimitivePart("Interior_LED_Channel_Keel", PrimitiveType.Cube, shellGroup.transform,
            new Vector3(-0.04f, -0.205f, 0.02f), Vector3.zero, new Vector3(0.026f, 0.012f, 1.44f), matConcealedLed);
        internalKeelLedRenderer = ledKeel.GetComponent<Renderer>();
        GameObject ledRing = CreateCustomMeshPart("Interior_LED_Channel_Ring", shellGroup.transform,
            AUVMasterworkMeshes.BuildBulkheadRingMesh("Interior_LED_Channel_Ring", 0.244f, 0.262f, 0.018f, 32), matConcealedLed);
        ledRing.transform.localPosition = new Vector3(0f, 0f, 0.255f);
        internalRingLedRenderer = ledRing.GetComponent<Renderer>();

        // 6 Machined Titanium Ring Bulkheads separating Zones 1..6
        float[] ringZ = { 0.72f, 0.25f, -0.14f, -0.58f, -0.94f, -1.14f };
        for (int rIdx = 0; rIdx < ringZ.Length; rIdx++)
        {
            float outerR = AUVMasterworkMeshes.EvaluateHullRadius(ringZ[rIdx]) + 0.005f;
            float innerR = Mathf.Max(0.060f, outerR - 0.044f);
            GameObject ringGo = CreateCustomMeshPart(
                $"Bulkhead_Ring_{rIdx + 1}",
                shellGroup.transform,
                AUVMasterworkMeshes.BuildBulkheadRingMesh($"Bulkhead_Ring_{rIdx + 1}", innerR, outerR, 0.030f, 36),
                matTitanium);
            ringGo.transform.localPosition = new Vector3(0f, 0f, ringZ[rIdx]);
        }

        // =========================================================================
        // ZONE 1 (z = +0.72 .. +1.25): RHO-C BOW DOME + 9 CUPPED TRANSDUCER HORNS
        // =========================================================================
        GameObject z1 = new GameObject("Zone1_Bow_Acoustic_Array");
        z1.transform.SetParent(enhRoot.transform, false);

        GameObject domeGo = CreateCustomMeshPart(
            "RhoC_Acoustic_Dome",
            z1.transform,
            AUVMasterworkMeshes.BuildNoseDomeMesh(0.71f, 1.255f, 0.315f, 36, 18),
            matGlassDome);
        domeGo.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        // Inner hemispherical optical/acoustic projector cap inside the Rho-C window
        GameObject innerProj = CreateCustomMeshPart(
            "Inner_Projector_Cup",
            z1.transform,
            AUVMasterworkMeshes.BuildNoseDomeMesh(0.95f, 1.15f, 0.125f, 24, 10),
            matProjectorGlass);
        innerProj.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        CreatePrimitivePart("Transducer_Backplate", PrimitiveType.Cylinder, z1.transform,
            new Vector3(0f, 0f, 0.745f), new Vector3(90f, 0f, 0f), new Vector3(0.56f, 0.018f, 0.56f), matDarkFrame);

        Mesh hornMesh = AUVMasterworkMeshes.BuildCuppedTransducerHorn("Cupped_Transducer_Horn", 0.056f, 0.115f, 22);
        GameObject centerHorn = CreateCustomMeshPart("Transducer_Center_Horn", z1.transform, hornMesh, matTitanium);
        centerHorn.transform.localPosition = new Vector3(0f, 0f, 0.87f);
        CreatePrimitivePart("Transducer_Center_Core", PrimitiveType.Sphere, z1.transform,
            new Vector3(0f, 0f, 0.90f), Vector3.zero, Vector3.one * 0.044f, matPropBronze);

        for (int k = 0; k < 8; k++)
        {
            float ang = k * 45f * Mathf.Deg2Rad;
            Vector3 p = new Vector3(Mathf.Cos(ang) * 0.172f, Mathf.Sin(ang) * 0.172f, 0.815f);
            Vector3 rot = new Vector3(-Mathf.Sin(ang) * 16f, Mathf.Cos(ang) * 16f, 0f);
            GameObject h = CreateCustomMeshPart($"Transducer_Horn_{k + 1}", z1.transform, hornMesh, matTitanium);
            h.transform.localPosition = p;
            h.transform.localRotation = Quaternion.Euler(rot);
            CreatePrimitivePart($"Transducer_Piezo_{k + 1}", PrimitiveType.Sphere, h.transform,
                new Vector3(0f, 0f, 0.01f), Vector3.zero, Vector3.one * 0.036f, matCopperWinding);
        }

        // Streamlined lateral cheek hydrophones
        CreateHydrophonePod("Hydrophone_Port", z1.transform, -1f, matTitanium, matPropBronze);
        CreateHydrophonePod("Hydrophone_Stbd", z1.transform, 1f, matTitanium, matPropBronze);

        // Quiet frosted optical indicator (no visible blinking/flashing point strobe)
        GameObject strobeObj = CreatePrimitivePart("Dorsal_Strobe", PrimitiveType.Sphere, z1.transform,
            new Vector3(0f, 0.335f, 0.16f), Vector3.zero, Vector3.one * 0.038f, strobeMat);
        strobeRenderer = strobeObj.GetComponent<Renderer>();
        GameObject strobeLightGo = new GameObject("Strobe_PointLight");
        strobeLightGo.transform.SetParent(strobeObj.transform, false);
        dorsalStrobe = strobeLightGo.AddComponent<Light>();
        dorsalStrobe.type = LightType.Point;
        dorsalStrobe.enabled = false; // Zero visible bare point-light dot/glare; frosted emblem only

        // Twin Forward Exploration Headlights (Port/Stbd recessed forward housings)
        GameObject hlPortGo = new GameObject("Bow_Headlight_Port");
        hlPortGo.transform.SetParent(z1.transform, false);
        hlPortGo.transform.localPosition = new Vector3(-0.14f, -0.02f, 1.22f);
        hlPortGo.transform.localRotation = Quaternion.Euler(7f, -4f, 0f);
        headlightPortSpot = hlPortGo.AddComponent<Light>();
        headlightPortSpot.type = LightType.Spot;
        headlightPortSpot.color = new Color(0.70f, 0.95f, 1.0f);
        headlightPortSpot.range = 32f;
        headlightPortSpot.spotAngle = 44f;
        headlightPortSpot.intensity = 10.5f;

        GameObject hlStbdGo = new GameObject("Bow_Headlight_Stbd");
        hlStbdGo.transform.SetParent(z1.transform, false);
        hlStbdGo.transform.localPosition = new Vector3(0.14f, -0.02f, 1.22f);
        hlStbdGo.transform.localRotation = Quaternion.Euler(7f, 4f, 0f);
        headlightStbdSpot = hlStbdGo.AddComponent<Light>();
        headlightStbdSpot.type = LightType.Spot;
        headlightStbdSpot.color = new Color(0.70f, 0.95f, 1.0f);
        headlightStbdSpot.range = 32f;
        headlightStbdSpot.spotAngle = 44f;
        headlightStbdSpot.intensity = 10.5f;

        // Diffuse indirect interior ambiance replaced bare visible point hotspot
        interiorFillLight = null;

        // Broad ventral seabed exploration floodlight
        GameObject underLightGo = new GameObject("Ventral_Seabed_Light");
        underLightGo.transform.SetParent(enhRoot.transform, false);
        underLightGo.transform.localPosition = new Vector3(0f, -0.34f, 0.25f);
        underLightGo.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        undersideSpotLight = underLightGo.AddComponent<Light>();
        undersideSpotLight.type = LightType.Spot;
        undersideSpotLight.color = new Color(0.55f, 0.90f, 1.0f);
        undersideSpotLight.range = 30f;
        undersideSpotLight.spotAngle = 82f;
        undersideSpotLight.intensity = 14.0f;

        // Downward-forward exploration Searchlight mounted cleanly below forward keel skid (no glass dome flare)
        GameObject searchGo = new GameObject("Dorsal_Searchlight");
        searchGo.transform.SetParent(enhRoot.transform, false);
        searchGo.transform.localPosition = new Vector3(0f, -0.35f, 0.72f);
        searchGo.transform.localRotation = Quaternion.Euler(74f, 0f, 0f);
        searchSpotLight = searchGo.AddComponent<Light>();
        searchSpotLight.type = LightType.Spot;
        searchSpotLight.color = new Color(0.86f, 0.98f, 1.0f);
        searchSpotLight.range = 88f;
        searchSpotLight.spotAngle = 50f;
        searchSpotLight.intensity = 68.0f;

        // Soft local exterior rim fill (external Spot angled inward, zero interior glare bulb)
        hullFillLight = EnsureHullExteriorFillLight(enhRoot.transform);

        // =========================================================================
        // ZONE 2 (z = +0.28 .. +0.72): VBS PRESSURE VESSEL, BLADDER, CNC IMU & DVL
        // =========================================================================
        GameObject z2 = new GameObject("Zone2_VBS_Nav_Bay");
        z2.transform.SetParent(enhRoot.transform, false);

        GameObject vesselGo = CreateCustomMeshPart(
            "Vbs_Pressure_Vessel",
            z2.transform,
            AUVMasterworkMeshes.BuildVbsPressureShell("Vbs_Pressure_Vessel", 0.188f, 0.078f, 0.082f, 28),
            matVesselSilver);
        vesselGo.transform.localPosition = new Vector3(0.02f, 0.02f, 0.545f);

        // Central retention collar band around VBS tank
        GameObject vbsBand = CreateCustomMeshPart(
            "Vbs_Retention_Collar",
            z2.transform,
            AUVMasterworkMeshes.BuildBulkheadRingMesh("Vbs_Retention_Collar", 0.187f, 0.204f, 0.072f, 28),
            matVbsBand);
        vbsBand.transform.localPosition = new Vector3(0.02f, 0.02f, 0.545f);

        // Active expanding/contracting amber oil bladder inside VBS cutaway belly
        Material matBladderMatte = MakeTransparentMat(litShader, new Color(0.92f, 0.64f, 0.16f, 0.86f), 0.05f, 0.48f);
        GameObject bladderGo = CreatePrimitivePart("Vbs_Active_Bladder", PrimitiveType.Sphere, z2.transform,
            new Vector3(-0.01f, 0.02f, 0.545f), Vector3.zero, vbsBaseScale * 1.85f, matBladderMatte);
        vbsBladder = bladderGo.transform;
        vbsBaseScale = vbsBladder.localScale;

        // CNC Black IMU Box mounted cleanly on VBS saddle with brushed ID plate
        CreatePrimitivePart("FOG_IMU_Chassis", PrimitiveType.Cube, z2.transform,
            new Vector3(-0.145f, 0.115f, 0.545f), Vector3.zero, new Vector3(0.062f, 0.095f, 0.11f), matSiliconIc);
        CreatePrimitivePart("FOG_IMU_Plate", PrimitiveType.Cube, z2.transform,
            new Vector3(-0.178f, 0.115f, 0.545f), Vector3.zero, new Vector3(0.008f, 0.068f, 0.078f), matChrome);
        CreatePrimitivePart("VBS_Hydraulic_Manifold", PrimitiveType.Cube, z2.transform,
            new Vector3(-0.06f, -0.135f, 0.545f), Vector3.zero, new Vector3(0.09f, 0.055f, 0.11f), matDarkFrame);

        // Ventral DVL mounted directly on operational AUV root (stays rigidly attached across all hull switches!)
        GameObject dvlGo = new GameObject("DVL_4Beam_Emitter");
        dvlGo.transform.SetParent(transform, false);
        dorsalAlignDvl(dvlGo.transform);
        dvlPodOrigin = dvlGo.transform;

        CreatePrimitivePart("DVL_Yoke_Mount", PrimitiveType.Cube, dvlPodOrigin,
            new Vector3(0f, 0.055f, 0f), Vector3.zero, new Vector3(0.11f, 0.065f, 0.11f), matPropBronze);
        CreatePrimitivePart("DVL_Housing_Collar", PrimitiveType.Cylinder, dvlPodOrigin,
            new Vector3(0f, 0.022f, 0f), Vector3.zero, new Vector3(0.142f, 0.036f, 0.142f), matTitanium);
        for (int j = 0; j < 4; j++)
        {
            float yaw = (j * 90f + 45f) * Mathf.Deg2Rad;
            CreatePrimitivePart($"DVL_Janus_Transducer_{j + 1}", PrimitiveType.Cylinder, dvlPodOrigin,
                new Vector3(Mathf.Cos(yaw) * 0.035f, -0.005f, Mathf.Sin(yaw) * 0.035f),
                new Vector3(Mathf.Sin(yaw) * 28f, 0f, -Mathf.Cos(yaw) * 28f),
                new Vector3(0.036f, 0.012f, 0.036f), matPropBronze);
        }

        Shader unlit = Shader.Find("Universal Render Pipeline/Unlit");
        Material beamMat = unlit != null ? new Material(unlit) : null;
        if (beamMat != null) beamMat.color = new Color(0.15f, 0.95f, 0.85f, 0.24f);
        for (int j = 0; j < 4; j++)
        {
            GameObject bGo = new GameObject($"DVL_Beam_{j + 1}");
            bGo.transform.SetParent(dvlPodOrigin, false);
            LineRenderer lr = bGo.AddComponent<LineRenderer>();
            lr.useWorldSpace = true;
            lr.positionCount = 2;
            lr.startWidth = 0.013f;
            lr.endWidth = 0.052f;
            if (beamMat != null) lr.sharedMaterial = beamMat;
            dvlBeams[j] = lr;
        }

        // =========================================================================
        // ZONE 3 (z = -0.14 .. +0.25): 4 TWO-TONE LIPO CELLS, SONY PCM-D50 & SUBCONN
        // =========================================================================
        GameObject z3 = new GameObject("Zone3_Power_Avionics_Bay");
        z3.transform.SetParent(enhRoot.transform, false);

        CreatePrimitivePart("Avionics_Bay_Frame", PrimitiveType.Cube, z3.transform,
            new Vector3(-0.04f, -0.02f, 0.055f), Vector3.zero, new Vector3(0.22f, 0.29f, 0.34f), matDarkFrame);

        // 4 Two-Tone Cylindrical Cells with Copper End-Caps
        Vector2[] battGrid = {
            new Vector2(-0.02f,  0.14f), new Vector2(0.08f,  0.14f),
            new Vector2(-0.02f, -0.02f), new Vector2(0.08f, -0.02f)
        };
        for (int bi = 0; bi < 4; bi++)
        {
            float zc = battGrid[bi].y;
            float yc = battGrid[bi].x - 0.11f;
            CreatePrimitivePart($"LiPo_Cell_{bi + 1}_Barrel", PrimitiveType.Cylinder, z3.transform,
                new Vector3(-0.14f, yc, zc), new Vector3(0f, 0f, 90f),
                new Vector3(0.054f, 0.036f, 0.054f), matBatteryCell);
            CreatePrimitivePart($"LiPo_Cell_{bi + 1}_CapTop", PrimitiveType.Cylinder, z3.transform,
                new Vector3(-0.14f, yc + 0.038f, zc), Vector3.zero,
                new Vector3(0.052f, 0.012f, 0.052f), matCopperWinding);
            CreatePrimitivePart($"LiPo_Cell_{bi + 1}_CapBot", PrimitiveType.Cylinder, z3.transform,
                new Vector3(-0.14f, yc - 0.038f, zc), Vector3.zero,
                new Vector3(0.052f, 0.012f, 0.052f), matPropBronze);
        }

        // Green Multi-Layer PCB + Sony PCM-D50 Recorder + Condenser Mics
        CreatePrimitivePart("Avionics_Main_PCB", PrimitiveType.Cube, z3.transform,
            new Vector3(-0.12f, 0.02f, -0.05f), Vector3.zero, new Vector3(0.022f, 0.24f, 0.16f), matPcbGreen);
        CreatePrimitivePart("FPGA_Processor_IC", PrimitiveType.Cube, z3.transform,
            new Vector3(-0.142f, 0.08f, -0.03f), Vector3.zero, new Vector3(0.018f, 0.055f, 0.055f), matSiliconIc);
        CreatePrimitivePart("Sony_PCM_D50_Body", PrimitiveType.Cube, z3.transform,
            new Vector3(-0.145f, -0.02f, -0.05f), Vector3.zero, new Vector3(0.028f, 0.135f, 0.085f), matVesselSilver);
        CreatePrimitivePart("Sony_PCM_Screen", PrimitiveType.Cube, z3.transform,
            new Vector3(-0.162f, -0.01f, -0.05f), Vector3.zero, new Vector3(0.006f, 0.058f, 0.052f), matSiliconIc);
        CreatePrimitivePart("PCM_Mic_L", PrimitiveType.Cylinder, z3.transform,
            new Vector3(-0.155f, 0.06f, -0.025f), new Vector3(22f, 0f, 0f), new Vector3(0.014f, 0.022f, 0.014f), matChrome);
        CreatePrimitivePart("PCM_Mic_R", PrimitiveType.Cylinder, z3.transform,
            new Vector3(-0.155f, 0.06f, -0.075f), new Vector3(-22f, 0f, 0f), new Vector3(0.014f, 0.022f, 0.014f), matChrome);
        GameObject pcbLedObj = CreatePrimitivePart("PCB_Status_LED", PrimitiveType.Sphere, z3.transform,
            new Vector3(-0.156f, 0.11f, -0.095f), Vector3.zero, Vector3.one * 0.018f, pcbLedMat);
        pcbLedRenderer = pcbLedObj.GetComponent<Renderer>();

        // 3 Knurled SubConn Wet-Mate Bulkhead Connectors bridging Zone 3 -> Zone 4
        for (int ci = 0; ci < 3; ci++)
        {
            CreatePrimitivePart($"SubConn_Bulkhead_{ci + 1}", PrimitiveType.Cylinder, z3.transform,
                new Vector3(-0.13f, -0.08f + ci * 0.08f, -0.14f),
                new Vector3(90f, 0f, 0f), new Vector3(0.028f, 0.024f, 0.028f), matDarkFrame);
        }
        CreatePrimitivePart("Harness_Power_Red", PrimitiveType.Cylinder, z3.transform,
            new Vector3(-0.16f, -0.14f, 0.05f), new Vector3(90f, 0f, 0f), new Vector3(0.016f, 0.20f, 0.016f), matFinAccent);
        CreatePrimitivePart("Harness_CAN_Cyan", PrimitiveType.Cylinder, z3.transform,
            new Vector3(-0.16f, -0.17f, 0.05f), new Vector3(90f, 0f, 0f), new Vector3(0.012f, 0.20f, 0.012f), matBatteryCell);

        // =========================================================================
        // ZONE 4 (z = -0.58 .. -0.14): 4 SYMMETRIC SIDE DUCTED FANS (+-0.42m) + ESC
        // Exact geometric alignment with Python B_SIDE_THRUSTERS (+0.42 m fwd / -0.42 m aft)
        // =========================================================================
        GameObject z4 = new GameObject("Zone4_ESC_Thruster_Bay");
        z4.transform.SetParent(enhRoot.transform, false);
        CreatePrimitivePart("ESC_Controller_Module", PrimitiveType.Cube, z4.transform,
            new Vector3(-0.07f, 0.135f, -0.30f), Vector3.zero, new Vector3(0.105f, 0.060f, 0.20f), matSiliconIc);
        CreatePrimitivePart("ESC_Heatsink_Port", PrimitiveType.Cube, z4.transform,
            new Vector3(-0.07f, 0.025f, -0.30f), Vector3.zero, new Vector3(0.115f, 0.072f, 0.24f), matDuctAlloy);

        GameObject sideRoot = new GameObject("Side_Duct_Fans");
        sideRoot.transform.SetParent(enhRoot.transform, false);
        sideDuctFansRoot = sideRoot;

        Mesh sideShroudMesh = AUVMasterworkMeshes.BuildAirfoilShroudMesh("Side_Duct_Cowling", 0.066f, 0.095f, 0.105f, 24, 0.022f);
        Mesh sideBladeMesh = AUVMasterworkMeshes.BuildSkewedPropellerBlade("Side_Fan_Blade", 0.014f, 0.062f, 0.026f, 0.005f, 38f, 20f, 16f, 4, 6);

        // Lower 45-deg Symmetrical Bays (Bay 0 Port-Lower, Bay 3 Stbd-Lower @ +/-0.42m axial)
        string[] fanNames = { "Port_Fwd_Duct_Fan", "Port_Aft_Duct_Fan", "Stbd_Fwd_Duct_Fan", "Stbd_Aft_Duct_Fan" };
        Vector3[] fanPositions = {
            new Vector3(-0.215f, -0.215f,  0.42f),
            new Vector3(-0.215f, -0.215f, -0.42f),
            new Vector3( 0.215f, -0.215f,  0.42f),
            new Vector3( 0.215f, -0.215f, -0.42f)
        };
        float[] fanRotZ = { 135f, 135f, -135f, -135f };

        for (int fi = 0; fi < 4; fi++)
        {
            Material fanGlowMat = MakeLitMat(litShader, new Color(0.05f, 0.65f, 0.95f), 0.1f, 0.85f);
            fanGlowMat.EnableKeyword("_EMISSION");
            fanGlowMat.SetColor("_EmissionColor", Color.black);
            sideImpellers[fi] = BuildSideDuctPod(
                fanNames[fi], sideRoot.transform, fanPositions[fi], new Vector3(0f, -90f, fanRotZ[fi]),
                sideShroudMesh, sideBladeMesh, matDuctAlloy, matPropBronze, matChrome, fanGlowMat,
                out sideBubblePs[fi]);
            Transform fanRoot = sideRoot.transform.Find(fanNames[fi]);
            if (fanRoot != null)
            {
                fanGlowRenderers[fi] = fanRoot.Find("Intake_Glow_Ring")?.GetComponent<Renderer>();
            }
        }

        // Upper 45-deg Symmetrical Bays (Bay 1 Port-Upper, Bay 2 Stbd-Upper @ +/-0.42m axial -> exact 90-deg C4 symmetry)
        string[] vertFanNames = { "Vert_Port_Fwd_Fan", "Vert_Port_Aft_Fan", "Vert_Stbd_Fwd_Fan", "Vert_Stbd_Aft_Fan" };
        Vector3[] vertFanPositions = {
            new Vector3(-0.215f,  0.215f,  0.42f),
            new Vector3(-0.215f,  0.215f, -0.42f),
            new Vector3( 0.215f,  0.215f,  0.42f),
            new Vector3( 0.215f,  0.215f, -0.42f)
        };
        float[] vertRotZ = { 45f, 45f, -45f, -45f };
        for (int vi = 0; vi < 4; vi++)
        {
            Material vGlowMat = MakeLitMat(litShader, new Color(0.12f, 0.82f, 0.92f), 0.1f, 0.85f);
            vGlowMat.EnableKeyword("_EMISSION");
            vGlowMat.SetColor("_EmissionColor", Color.black);
            vertImpellers[vi] = BuildSideDuctPod(
                vertFanNames[vi], sideRoot.transform, vertFanPositions[vi], new Vector3(0f, 90f, vertRotZ[vi]),
                sideShroudMesh, sideBladeMesh, matDuctAlloy, matPropBronze, matChrome, vGlowMat,
                out vertBubblePs[vi]);
            Transform vRoot = sideRoot.transform.Find(vertFanNames[vi]);
            if (vRoot != null)
            {
                vertFanGlowRenderers[vi] = vRoot.Find("Intake_Glow_Ring")?.GetComponent<Renderer>();
            }
        }

        // =========================================================================
        // ZONE 5 (z = -0.94 .. -0.58): COPPER BRUSHLESS MOTOR, SHAFT & FIN SERVOS
        // =========================================================================
        GameObject z5 = new GameObject("Zone5_Motor_Servo_Bay");
        z5.transform.SetParent(enhRoot.transform, false);

        CreatePrimitivePart("Main_Motor_Housing_Fwd", PrimitiveType.Cylinder, z5.transform,
            new Vector3(0f, 0f, -0.68f), new Vector3(90f, 0f, 0f), new Vector3(0.22f, 0.04f, 0.22f), matTitanium);
        CreatePrimitivePart("Main_Motor_Copper_Stator", PrimitiveType.Cylinder, z5.transform,
            new Vector3(0f, 0f, -0.76f), new Vector3(90f, 0f, 0f), new Vector3(0.195f, 0.06f, 0.195f), matCopperWinding);
        CreatePrimitivePart("Main_Motor_Housing_Aft", PrimitiveType.Cylinder, z5.transform,
            new Vector3(0f, 0f, -0.84f), new Vector3(90f, 0f, 0f), new Vector3(0.21f, 0.035f, 0.21f), matTitanium);
        CreatePrimitivePart("Main_Prop_DriveShaft", PrimitiveType.Cylinder, z5.transform,
            new Vector3(0f, 0f, -1.03f), new Vector3(90f, 0f, 0f), new Vector3(0.032f, 0.20f, 0.032f), matChrome);

        float[] finAngles = { 45f, 135f, -135f, -45f };
        for (int i = 0; i < 4; i++)
        {
            Vector3 dir = Quaternion.Euler(0f, 0f, finAngles[i]) * new Vector3(0f, 0.115f, -0.89f);
            CreatePrimitivePart($"Fin_Servo_{i + 1}", PrimitiveType.Cube, z5.transform,
                dir, new Vector3(0f, 0f, finAngles[i]), new Vector3(0.036f, 0.065f, 0.075f), matDarkFrame);
        }

        // =========================================================================
        // ZONE 6 (z = -1.28 .. -0.94): SWEPT NACA X-FINS, SHROUD & 6-BLADE PROP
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
            AUVMasterworkMeshes.BuildAirfoilShroudMesh("Kort_Nozzle_Shroud", 0.205f, 0.244f, 0.18f, 36, 0.01f),
            matTitanium);

        // Tapered hydrofoil stator guide vanes inside rear Kort nozzle
        Mesh vaneMesh = AUVMasterworkMeshes.BuildSweptNacaFin("Aft_Guide_Vane", 0.068f, 0.060f, 0.172f, 0.012f, 0.0f);
        for (int v = 0; v < 4; v++)
        {
            GameObject vanePivot = new GameObject($"Guide_Vane_{v + 1}");
            vanePivot.transform.SetParent(aftAssembly.transform, false);
            vanePivot.transform.localPosition = new Vector3(0f, 0f, 0.045f);
            vanePivot.transform.localRotation = Quaternion.Euler(0f, 0f, v * 90f);
            GameObject vaneBlade = CreateCustomMeshPart("Vane_Foil", vanePivot.transform, vaneMesh, matTitanium);
            vaneBlade.transform.localPosition = new Vector3(0f, 0.032f, 0f);
        }

        GameObject propGo = new GameObject("Main_Propeller");
        propGo.transform.SetParent(aftAssembly.transform, false);
        propGo.transform.localPosition = new Vector3(0f, 0f, -0.022f);
        mainPropeller = propGo.transform;

        // Sharp conical tail spinner cone matching schematic #37
        CreateCustomMeshPart("Prop_Tail_Spinner", mainPropeller,
            AUVMasterworkMeshes.BuildConicalSpinnerMesh("Aft_Tail_Spinner", 0.045f, 0.17f, 24), matChrome);

        Mesh aftBladeMesh = AUVMasterworkMeshes.BuildSkewedPropellerBlade(
            "Aft_Prop_Blade", 0.028f, 0.194f, 0.070f, 0.012f, 44f, 22f, 22f, 6, 8);
        for (int b = 0; b < 6; b++)
        {
            GameObject bladePivot = CreateCustomMeshPart($"Blade_{b + 1}", mainPropeller, aftBladeMesh, matPropBronze);
            bladePivot.transform.localRotation = Quaternion.Euler(0f, 0f, b * 60f);
        }

        // Dual-layer cavitation bubbles & wake mist + DRFM ring
        wakePs = CreateWakeBubbleSystem(enhRoot.transform, "Prop_Wake_Particles", 120, 0.022f, 0.068f, -0.18f, 0.52f);
        fineMistPs = CreateWakeBubbleSystem(enhRoot.transform, "Prop_Wake_Mist", 80, 0.010f, 0.026f, -0.06f, 0.30f);
        sonarPulseRing = CreateSonarPulseRing(enhRoot.transform, unlit, out sonarPulseLine);

        // =========================================================================
        // 3. DISTANT LOD1 LOW-POLY REPRESENTATION & LODGroup
        // =========================================================================
        GameObject lod1Go = new GameObject("AUV_LOD1_Distance");
        lod1Go.transform.SetParent(transform, false);
        lod1SimpleRoot = lod1Go;
        CreateCustomMeshPart("LOD1_Hull", lod1Go.transform, AUVMasterworkMeshes.BuildLod1LowPolyHullMesh(), matHullComposite);
        lod1Go.SetActive(false);

        AUV_Telemetry_Client client = GetComponent<AUV_Telemetry_Client>();
        if (client != null)
        {
            client.mainPropeller = mainPropeller;
            client.wakeParticles = wakePs;
        }
        SetupWaypointAndUkfVisuals(litShader, client);
        CacheOperationalMaterials();
        ApplyVariantState();
    }

    private void CacheOperationalMaterials()
    {
        cachedOperationalMats.Clear();
        if (enhancedOverlayRoot != null)
        {
            foreach (Renderer r in enhancedOverlayRoot.GetComponentsInChildren<Renderer>(true))
            {
                if (r != null && !(r is ParticleSystemRenderer) && !(r is LineRenderer))
                {
                    cachedOperationalMats[r] = r.sharedMaterials;
                }
            }
        }
        if (operationalGhostMat == null)
        {
            Shader litShader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            operationalGhostMat = MakeTransparentMat(litShader, new Color(0.20f, 0.88f, 1.0f, 0.26f), 0.1f, 0.65f);
            operationalGhostMat.EnableKeyword("_EMISSION");
            operationalGhostMat.SetColor("_EmissionColor", new Color(0.08f, 0.34f, 0.44f));
        }
    }

    private static void dorsalAlignDvl(Transform dvlT)
    {
        dvlT.localPosition = new Vector3(0f, -0.322f, 0.485f);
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
                    sideBubblePs[fi] = f.Find("Side_Fan_Bubbles")?.GetComponent<ParticleSystem>();
                    fanGlowRenderers[fi] = f.Find("Intake_Glow_Ring")?.GetComponent<Renderer>();
                }
            }
            string[] vertFanNames = { "Vert_Port_Fwd_Fan", "Vert_Port_Aft_Fan", "Vert_Stbd_Fwd_Fan", "Vert_Stbd_Aft_Fan" };
            for (int vi = 0; vi < 4; vi++)
            {
                Transform vf = sideDuctFansRoot.transform.Find(vertFanNames[vi]);
                if (vf != null)
                {
                    vertImpellers[vi] = vf.Find("Impeller");
                    vertBubblePs[vi] = vf.Find("Side_Fan_Bubbles")?.GetComponent<ParticleSystem>();
                    vertFanGlowRenderers[vi] = vf.Find("Intake_Glow_Ring")?.GetComponent<Renderer>();
                }
            }
        }
        for (int i = 0; i < 4; i++)
        {
            finBlades[i] = enh.Find($"XStern_Fin_{i + 1}/Deflection_Pivot");
        }
        vbsBladder = enh.Find("Zone2_VBS_Nav_Bay/Vbs_Active_Bladder");
        if (vbsBladder != null) vbsBaseScale = new Vector3(0.28f, 0.28f, 0.28f);

        dvlPodOrigin = transform.Find("DVL_4Beam_Emitter") ?? enh.Find("DVL_4Beam_Emitter");
        if (dvlPodOrigin != null && dvlPodOrigin.parent != transform)
        {
            dvlPodOrigin.SetParent(transform, false);
            dorsalAlignDvl(dvlPodOrigin);
        }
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
            strobeRenderer = strobeT.GetComponent<Renderer>();
            dorsalStrobe = strobeT.Find("Strobe_PointLight")?.GetComponent<Light>();
        }
        headlightPortSpot = enh.Find("Zone1_Bow_Acoustic_Array/Bow_Headlight_Port")?.GetComponent<Light>();
        headlightStbdSpot = enh.Find("Zone1_Bow_Acoustic_Array/Bow_Headlight_Stbd")?.GetComponent<Light>();
        interiorFillLight = enh.Find("Cutaway_Fill_Light")?.GetComponent<Light>();
        if (interiorFillLight != null) interiorFillLight.enabled = false;
        undersideSpotLight = enh.Find("Ventral_Seabed_Light")?.GetComponent<Light>();
        searchSpotLight = enh.Find("Dorsal_Searchlight")?.GetComponent<Light>();
        hullFillLight = EnsureHullExteriorFillLight(enh);
        interiorLedStripRenderer = enh.Find("Outer_Hull_Structure/Interior_LED_Channel_Top")?.GetComponent<Renderer>();
        internalKeelLedRenderer = enh.Find("Outer_Hull_Structure/Interior_LED_Channel_Keel")?.GetComponent<Renderer>();
        internalRingLedRenderer = enh.Find("Outer_Hull_Structure/Interior_LED_Channel_Ring")?.GetComponent<Renderer>();
        ghostReferenceRoot = transform.Find("AUV_Ghost_Reference")?.gameObject;
        Transform ledT = enh.Find("Zone3_Power_Avionics_Bay/PCB_Status_LED");
        if (ledT != null) pcbLedRenderer = ledT.GetComponent<Renderer>();

        wakePs = enh.Find("Prop_Wake_Particles")?.GetComponent<ParticleSystem>();
        fineMistPs = enh.Find("Prop_Wake_Mist")?.GetComponent<ParticleSystem>();
        lod1SimpleRoot = transform.Find("AUV_LOD1_Distance")?.gameObject;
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

    public void SetTelemetryActuators(float aftRpm, Vector4 sideFanRpms, Vector4 vertFanRpms, Vector4 finAnglesRad, float vbsVolumeM3)
    {
        currentAftRpm = aftRpm;
        currentSideRpms = sideFanRpms;
        currentVertRpms = vertFanRpms;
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

    public void SetLightingToggles(bool bowHeadlight, bool interiorFill, bool undersideSeabed, bool searchlight = false, float scale = -1f)
    {
        headlightEnabled = bowHeadlight;
        interiorLightEnabled = interiorFill;
        undersideLightEnabled = undersideSeabed;
        searchlightEnabled = searchlight;
        if (scale > 0f) lightIntensityScale = Mathf.Clamp(scale, 0.2f, 2.0f);
        ApplyLightingState();
    }

    private static Light EnsureHullExteriorFillLight(Transform enh)
    {
        Transform existing = enh.Find("Hull_Exterior_FillLight");
        GameObject go = existing != null ? existing.gameObject : new GameObject("Hull_Exterior_FillLight");
        if (existing == null) go.transform.SetParent(enh, false);
        go.transform.localPosition = new Vector3(1.35f, 1.35f, -0.55f);
        go.transform.localRotation = Quaternion.LookRotation((-go.transform.localPosition).normalized, Vector3.up);
        Light l = go.GetComponent<Light>();
        if (l == null) l = go.AddComponent<Light>();
        l.type = LightType.Spot;
        l.color = new Color(0.80f, 0.92f, 1.0f);
        l.range = 3.6f;
        l.spotAngle = 112f;
        l.intensity = 9.5f;
        l.shadows = LightShadows.None;
        return l;
    }

    private static GameObject EnsureSearchlightBeamCone(Transform searchGo)
    {
        Transform existing = searchGo.Find("Searchlight_Beam_Cone");
        if (existing != null) return existing.gameObject;

        GameObject cone = new GameObject("Searchlight_Beam_Cone");
        cone.transform.SetParent(searchGo, false);
        cone.transform.localPosition = Vector3.zero;
        cone.transform.localRotation = Quaternion.identity;

        const int segs = 18;
        const float len = 11.5f;
        const float rNear = 0.06f;
        const float rFar = 3.65f;
        var verts = new List<Vector3>();
        var cols = new List<Color>();
        var tris = new List<int>();
        for (int i = 0; i <= segs; i++)
        {
            float a = (float)i / segs * Mathf.PI * 2f;
            float ca = Mathf.Cos(a), sa = Mathf.Sin(a);
            verts.Add(new Vector3(ca * rNear, sa * rNear, 0.02f));
            cols.Add(new Color(0.75f, 0.96f, 1.0f, 0.13f));
            verts.Add(new Vector3(ca * rFar, sa * rFar, len));
            cols.Add(new Color(0.45f, 0.86f, 1.0f, 0.0f));
        }
        for (int i = 0; i < segs; i++)
        {
            int i0 = i * 2, i1 = i0 + 1, i2 = i0 + 2, i3 = i0 + 3;
            tris.Add(i0); tris.Add(i2); tris.Add(i1);
            tris.Add(i1); tris.Add(i2); tris.Add(i3);
        }
        Mesh m = new Mesh { name = "SearchlightVolumetricCone" };
        m.SetVertices(verts);
        m.SetColors(cols);
        m.SetTriangles(tris, 0);
        m.RecalculateNormals();
        m.RecalculateBounds();
        cone.AddComponent<MeshFilter>().sharedMesh = m;

        Shader pShader = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default");
        Material bm = new Material(pShader);
        if (bm.HasProperty("_BaseColor")) bm.SetColor("_BaseColor", new Color(0.72f, 0.94f, 1.0f, 0.45f));
        if (bm.HasProperty("_Surface")) bm.SetFloat("_Surface", 1f);
        if (bm.HasProperty("_Blend")) bm.SetFloat("_Blend", 2f);
        if (bm.HasProperty("_Cull")) bm.SetFloat("_Cull", 0f);
        if (bm.HasProperty("_SrcBlend")) bm.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
        if (bm.HasProperty("_DstBlend")) bm.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
        if (bm.HasProperty("_ZWrite")) bm.SetFloat("_ZWrite", 0f);
        bm.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        bm.renderQueue = 3040;
        var mr = cone.AddComponent<MeshRenderer>();
        mr.sharedMaterial = bm;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = false;
        return cone;
    }

    public void ApplyLightingState()
    {
        float s = Mathf.Clamp(lightIntensityScale, 0.2f, 2.0f);
        bool underwaterLights = !inspectionModeIsolated;
        if (headlightPortSpot != null) { headlightPortSpot.enabled = headlightEnabled && underwaterLights; headlightPortSpot.intensity = 28.0f * s; headlightPortSpot.range = 48f; headlightPortSpot.spotAngle = 48f; }
        if (headlightStbdSpot != null) { headlightStbdSpot.enabled = headlightEnabled && underwaterLights; headlightStbdSpot.intensity = 28.0f * s; headlightStbdSpot.range = 48f; headlightStbdSpot.spotAngle = 48f; }
        if (interiorFillLight != null) interiorFillLight.enabled = false;
        if (hullFillLight != null) { hullFillLight.enabled = underwaterLights; hullFillLight.intensity = 9.5f * s; hullFillLight.range = 3.6f; hullFillLight.spotAngle = 112f; }
        if (undersideSpotLight != null) { undersideSpotLight.enabled = undersideLightEnabled && underwaterLights; undersideSpotLight.intensity = 42.0f * s; undersideSpotLight.range = 52f; undersideSpotLight.spotAngle = 84f; }
        if (searchSpotLight != null)
        {
            bool activeSearch = searchlightEnabled && underwaterLights;
            searchSpotLight.enabled = activeSearch;
            searchSpotLight.transform.localPosition = new Vector3(0f, -0.35f, 0.72f);
            searchSpotLight.transform.localRotation = Quaternion.Euler(72f, 0f, 0f);
            searchSpotLight.intensity = 165.0f * s;
            searchSpotLight.range = 92f;
            searchSpotLight.spotAngle = 52f;
            GameObject cone = EnsureSearchlightBeamCone(searchSpotLight.transform);
            cone.SetActive(activeSearch);
        }
        Color ledCol = interiorLightEnabled ? new Color(0.24f, 0.38f, 0.44f) * s : Color.black;
        if (interiorLedStripRenderer != null) SetRendererEmission(interiorLedStripRenderer, ledCol);
        if (internalKeelLedRenderer != null) SetRendererEmission(internalKeelLedRenderer, ledCol * 0.90f);
        if (internalRingLedRenderer != null) SetRendererEmission(internalRingLedRenderer, ledCol * 0.75f);
    }

    public void SetSeabedDepth(float seabedDepthMeters)
    {
        cachedSeabedY = -Mathf.Abs(seabedDepthMeters);
        seabedResolved = true;
    }

    public void SetInspectionIsolation(bool isolated)
    {
        inspectionModeIsolated = isolated;
        ApplyLightingState();
    }

    public void ApplyVariantState()
    {
        bool showMasterwork = activeVariant == VisualVariant.EnhancedRestored ||
            activeVariant == VisualVariant.SimplifiedHull ||
            activeVariant == VisualVariant.GhostComparison ||
            activeVariant == VisualVariant.SideBySideComparison;

        if (originalTripoObject != null)
        {
            bool showOrig = activeVariant == VisualVariant.OriginalCutaway ||
                activeVariant == VisualVariant.GhostComparison ||
                activeVariant == VisualVariant.SideBySideComparison;
            originalTripoObject.SetActive(showOrig);
            originalTripoObject.transform.localPosition = activeVariant == VisualVariant.SideBySideComparison
                ? new Vector3(-1.20f, -0.3375f, 0f)
                : new Vector3(0f, -0.3375f, 0f);
        }

        if (ghostReferenceRoot != null)
        {
            ghostReferenceRoot.SetActive(false);
        }

        if (cachedOperationalMats.Count == 0 && enhancedOverlayRoot != null) CacheOperationalMaterials();
        bool isOperationalGhost = activeVariant == VisualVariant.GhostComparison;
        foreach (var kv in cachedOperationalMats)
        {
            if (kv.Key == null) continue;
            if (isOperationalGhost && operationalGhostMat != null)
            {
                Material[] gArr = new Material[Mathf.Max(1, kv.Value.Length)];
                for (int gi = 0; gi < gArr.Length; gi++) gArr[gi] = operationalGhostMat;
                kv.Key.sharedMaterials = gArr;
                kv.Key.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            else
            {
                kv.Key.sharedMaterials = kv.Value;
                kv.Key.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            }
        }

        if (enhancedOverlayRoot != null) enhancedOverlayRoot.SetActive(showMasterwork);
        if (simplifiedHullRoot != null) simplifiedHullRoot.SetActive(activeVariant == VisualVariant.SimplifiedHull);
        if (sideDuctFansRoot != null) sideDuctFansRoot.SetActive(showMasterwork && sideDuctFansEnabled);
        if (dvlPodOrigin != null) dvlPodOrigin.gameObject.SetActive(true);
        ApplyLightingState();
    }

    private void BuildGhostReference()
    {
        if (originalTripoObject == null) return;
        ghostReferenceRoot = Instantiate(originalTripoObject, transform);
        ghostReferenceRoot.name = "AUV_Ghost_Reference";
        ghostReferenceRoot.transform.localPosition = new Vector3(0f, -0.3375f, 0f);
        ghostReferenceRoot.transform.localRotation = Quaternion.Euler(-90f, -90f, 0f);
        ghostReferenceRoot.transform.localScale = new Vector3(2.5f, 2.5f, 2.5f);
        foreach (Collider c in ghostReferenceRoot.GetComponentsInChildren<Collider>(true))
        {
            SafeDestroy(c);
        }
        Shader litShader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        Material ghostMat = MakeTransparentMat(litShader, new Color(0.20f, 0.88f, 1.0f, 0.24f), 0.1f, 0.72f);
        ghostMat.EnableKeyword("_EMISSION");
        ghostMat.SetColor("_EmissionColor", new Color(0.08f, 0.35f, 0.45f));
        foreach (Renderer r in ghostReferenceRoot.GetComponentsInChildren<Renderer>(true))
        {
            Material[] shared = r.sharedMaterials;
            Material[] mats = new Material[Mathf.Max(1, shared.Length)];
            for (int i = 0; i < mats.Length; i++) mats[i] = ghostMat;
            r.sharedMaterials = mats;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
        }
        ghostReferenceRoot.SetActive(false);
    }

    void Update()
    {
        // Distance-based LOD check without overriding explicit variant toggle
        bool distantLod = false;
        if (Application.isPlaying && Camera.main != null && lod1SimpleRoot != null)
        {
            float camDist = Vector3.Distance(Camera.main.transform.position, transform.position);
            distantLod = camDist > 26f && activeVariant != VisualVariant.OriginalCutaway;
            if (enhancedOverlayRoot != null && enhancedOverlayRoot.activeSelf == distantLod)
            {
                enhancedOverlayRoot.SetActive(!distantLod);
                lod1SimpleRoot.SetActive(distantLod);
            }
        }
        if (distantLod) return;

        // Frosted static optical indicator (no point-light sphere glare)
        if (dorsalStrobe != null) dorsalStrobe.enabled = false;
        SetRendererEmission(strobeRenderer, new Color(0.10f, 0.34f, 0.42f) * lightIntensityScale);
        if (pcbLedRenderer != null)
        {
            SetRendererEmission(pcbLedRenderer, interiorLightEnabled ? new Color(0.12f, 0.55f, 0.28f) : Color.black);
        }

        bool allowParticles = showWakeBubbles && !inspectionModeIsolated;
        bool showMasterwork = activeVariant == VisualVariant.EnhancedRestored ||
            activeVariant == VisualVariant.SimplifiedHull ||
            activeVariant == VisualVariant.GhostComparison ||
            activeVariant == VisualVariant.SideBySideComparison;
        if (showMasterwork && sideDuctFansEnabled)
        {
            for (int fi = 0; fi < 4; fi++)
            {
                float rpm = currentSideRpms[fi];
                if (sideImpellers[fi] != null)
                {
                    float degPerSec = Mathf.Clamp(rpm * 1.6f, -2800f, 2800f);
                    sideImpellers[fi].Rotate(Vector3.forward, degPerSec * Time.deltaTime, Space.Self);
                }
                if (fanGlowRenderers[fi] != null)
                {
                    float norm = Mathf.Clamp01(Mathf.Abs(rpm) / 1800f);
                    SetRendererEmission(fanGlowRenderers[fi], new Color(0.1f, 0.75f, 1.0f) * (norm * 1.6f));
                }
                if (sideBubblePs[fi] != null)
                {
                    var em = sideBubblePs[fi].emission;
                    float mag = Mathf.Abs(rpm);
                    float ratio = Mathf.Clamp01(mag / 2100f);
                    float rate = (allowParticles && mag > 45f)
                        ? Mathf.Pow(ratio, 1.35f) * 30f * bubbleIntensityScale
                        : 0f;
                    em.rateOverTime = rate;
                    var sMain = sideBubblePs[fi].main;
                    sMain.startSpeed = new ParticleSystem.MinMaxCurve(0.45f + 1.2f * ratio, 0.95f + 2.2f * ratio);
                }

                float vrpm = currentVertRpms[fi];
                if (vertImpellers[fi] != null)
                {
                    float vDegPerSec = Mathf.Clamp(vrpm * 1.6f, -2800f, 2800f);
                    vertImpellers[fi].Rotate(Vector3.forward, vDegPerSec * Time.deltaTime, Space.Self);
                }
                if (vertFanGlowRenderers[fi] != null)
                {
                    float vNorm = Mathf.Clamp01(Mathf.Abs(vrpm) / 2100f);
                    SetRendererEmission(vertFanGlowRenderers[fi], new Color(0.12f, 0.85f, 0.90f) * (vNorm * 1.6f));
                }
                if (vertBubblePs[fi] != null)
                {
                    var vem = vertBubblePs[fi].emission;
                    float vmag = Mathf.Abs(vrpm);
                    float vRatio = Mathf.Clamp01(vmag / 2100f);
                    float vRate = (allowParticles && vmag > 45f)
                        ? Mathf.Pow(vRatio, 1.35f) * 28f * bubbleIntensityScale
                        : 0f;
                    vem.rateOverTime = vRate;
                    var vMain = vertBubblePs[fi].main;
                    vMain.startSpeed = new ParticleSystem.MinMaxCurve(0.45f + 1.2f * vRatio, 0.95f + 2.2f * vRatio);
                }
            }
        }

        float absAft = Mathf.Abs(currentAftRpm);
        bool propActive = allowParticles && absAft > 30f;
        float aftRatio = Mathf.Clamp01(absAft / 2500f);
        if (fineMistPs != null)
        {
            var mistEm = fineMistPs.emission;
            mistEm.rateOverTime = propActive ? (3f + Mathf.Pow(aftRatio, 1.35f) * 62f) * bubbleIntensityScale : 0f;
            var mMain = fineMistPs.main;
            mMain.startSpeed = new ParticleSystem.MinMaxCurve(0.45f + 1.8f * aftRatio, 1.15f + 3.0f * aftRatio);
        }
        if (wakePs != null)
        {
            var wakeEm = wakePs.emission;
            wakeEm.rateOverTime = propActive ? (4f + Mathf.Pow(aftRatio, 1.4f) * 76f) * bubbleIntensityScale : 0f;
            var wMain = wakePs.main;
            wMain.startSpeed = new ParticleSystem.MinMaxCurve(0.6f + 2.4f * aftRatio, 1.4f + 3.6f * aftRatio);
        }

        if (vbsBladder != null && showMasterwork)
        {
            float factor = Mathf.Clamp(1.0f + currentVbsVolM3 * 165f, 0.66f, 1.38f);
            vbsBladder.localScale = new Vector3(
                vbsBaseScale.x * factor,
                vbsBaseScale.y * factor,
                vbsBaseScale.z * (0.85f + 0.15f * factor));
        }

        for (int i = 0; i < 4; i++)
        {
            if (finBlades[i] != null)
            {
                float deflDeg = Mathf.Clamp(currentFinAnglesRad[i] * Mathf.Rad2Deg, -25f, 25f);
                finBlades[i].localRotation = Quaternion.Euler(0f, deflDeg, 0f);
            }
        }

        if (dvlPodOrigin != null)
        {
            Vector3[] dirs = {
                new Vector3(0.35f, -1f, 0.35f).normalized,
                new Vector3(-0.35f, -1f, 0.35f).normalized,
                new Vector3(0.35f, -1f, -0.35f).normalized,
                new Vector3(-0.35f, -1f, -0.35f).normalized
            };
            Vector3 p0 = dvlPodOrigin.position;
            float dy = Mathf.Max(2f, p0.y - GetSeabedY());
            for (int j = 0; j < 4; j++)
            {
                if (dvlBeams[j] == null) continue;
                bool activeBeam = showDvlBeams && !inspectionModeIsolated;
                dvlBeams[j].enabled = activeBeam;
                if (activeBeam)
                {
                    Vector3 worldDir = dvlPodOrigin.TransformDirection(dirs[j]);
                    float t = worldDir.y < -0.05f ? dy / -worldDir.y : 25f;
                    dvlBeams[j].SetPosition(0, p0);
                    dvlBeams[j].SetPosition(1, p0 + worldDir * Mathf.Min(t, 45f));
                }
            }
        }

        if (sonarPulseRing != null)
        {
            bool showSonar = showMasterwork && !inspectionModeIsolated;
            sonarPulseRing.gameObject.SetActive(showSonar);
            if (showSonar)
            {
                float cyc = Application.isPlaying ? Mathf.Repeat(Time.time * 0.55f, 1f) : 0.2f;
                float scale = Mathf.Lerp(0.18f, 0.48f, cyc);
                sonarPulseRing.localPosition = new Vector3(0f, 0f, 1.26f + cyc * 0.65f);
                sonarPulseRing.localScale = new Vector3(scale, scale, 1f);
                if (sonarPulseLine != null)
                {
                    Color c = new Color(0.15f, 0.95f, 1.0f, (1f - cyc) * 0.20f);
                    sonarPulseLine.startColor = c;
                    sonarPulseLine.endColor = c;
                }
            }
        }

        if (waypointBeacon != null)
        {
            float s = 0.24f + 0.03f * Mathf.Sin(Time.time * 3.2f);
            waypointBeacon.localScale = Vector3.one * s;
            if (plumbLine != null)
            {
                plumbLine.enabled = waypointBeacon.gameObject.activeSelf && !inspectionModeIsolated;
                if (plumbLine.enabled)
                {
                    plumbLine.SetPosition(0, waypointBeacon.position);
                    plumbLine.SetPosition(1, new Vector3(waypointBeacon.position.x, GetSeabedY(), waypointBeacon.position.z));
                }
            }
        }
    }

    private void SetRendererEmission(Renderer target, Color emissionColor)
    {
        if (target == null) return;
        if (emissionMpb == null) emissionMpb = new MaterialPropertyBlock();
        target.GetPropertyBlock(emissionMpb);
        emissionMpb.SetColor(EmissionColorId, emissionColor);
        target.SetPropertyBlock(emissionMpb);
    }

    private float GetSeabedY()
    {
        if (!seabedResolved)
        {
            seabedResolved = true;
            GameObject seabed = GameObject.Find("Seabed") ?? GameObject.Find("SandySeabed") ?? GameObject.Find("Seafloor");
            if (seabed != null)
            {
                Renderer r = seabed.GetComponent<Renderer>();
                cachedSeabedY = r != null ? r.bounds.max.y : seabed.transform.position.y;
            }
        }
        return cachedSeabedY;
    }

    private ParticleSystem CreateWakeBubbleSystem(
        Transform parent, string psName, int maxCount, float minSize, float maxSize, float gravity, float alpha)
    {
        GameObject wakeGo = new GameObject(psName);
        wakeGo.transform.SetParent(parent, false);
        wakeGo.transform.localPosition = new Vector3(0f, 0f, -1.36f);
        wakeGo.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);

        ParticleSystem ps = wakeGo.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startLifetime = new ParticleSystem.MinMaxCurve(1.4f, 2.8f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.55f, 1.75f);
        main.startSize = new ParticleSystem.MinMaxCurve(minSize, maxSize);
        main.gravityModifier = gravity;
        main.startColor = new Color(0.75f, 0.95f, 1.0f, alpha);
        main.maxParticles = maxCount;

        var emission = ps.emission;
        emission.rateOverTime = 20f;

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 13f;
        shape.radius = 0.14f;

        var noise = ps.noise;
        noise.enabled = true;
        noise.strength = 0.24f;
        noise.frequency = 0.65f;
        noise.quality = ParticleSystemNoiseQuality.Medium;

        var sizeOverLifetime = ps.sizeOverLifetime;
        sizeOverLifetime.enabled = true;
        AnimationCurve sc = new AnimationCurve(
            new Keyframe(0f, 0.50f),
            new Keyframe(0.32f, 1.0f),
            new Keyframe(1.0f, 0.10f));
        sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(1f, sc);

        ApplyBubbleParticleMaterial(wakeGo.GetComponent<ParticleSystemRenderer>(), alpha);
        return ps;
    }

    private static void ApplyBubbleParticleMaterial(ParticleSystemRenderer psRenderer, float alpha)
    {
        Shader pShader = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default");
        if (pShader == null) return;
        Material pMat = new Material(pShader);
        pMat.SetFloat("_Surface", 1f);
        pMat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
        pMat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        pMat.SetInt("_ZWrite", 0);
        pMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        pMat.renderQueue = 3000;
        pMat.SetTexture("_BaseMap", CreateSpecularBubbleTexture());
        pMat.SetColor("_BaseColor", new Color(0.82f, 0.96f, 1.0f, alpha));
        psRenderer.sharedMaterial = pMat;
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
            lineOut.sharedMaterial = new Material(unlit) { color = new Color(0.15f, 0.95f, 1.0f, 0.40f) };
        }
        return ringGo.transform;
    }

    private void SetupWaypointAndUkfVisuals(Shader litShader, AUV_Telemetry_Client client)
    {
        GameObject wp = GameObject.Find("Target_Waypoint");
        if (wp != null)
        {
            waypointBeacon = wp.transform;
            Material wpMat = MakeLitMat(litShader, new Color(0.32f, 0.84f, 0.64f), 0.1f, 0.4f);
            wpMat.EnableKeyword("_EMISSION");
            wpMat.SetColor("_EmissionColor", new Color(0.14f, 0.45f, 0.34f));
            var mr = wp.GetComponent<MeshRenderer>();
            if (mr != null) mr.sharedMaterial = wpMat;

            plumbLine = wp.GetComponent<LineRenderer>() ?? wp.AddComponent<LineRenderer>();
            plumbLine.positionCount = 2;
            plumbLine.startWidth = 0.022f;
            plumbLine.endWidth = 0.022f;
            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit");
            if (unlit != null) plumbLine.sharedMaterial = new Material(unlit) { color = new Color(0.32f, 0.84f, 0.64f, 0.38f) };
        }

        if (client != null && client.ukfMarker == null)
        {
            GameObject ukfGo = GameObject.Find("UKF_Estimate_Marker");
            if (ukfGo == null)
            {
                ukfGo = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                ukfGo.name = "UKF_Estimate_Marker";
                SafeDestroy(ukfGo.GetComponent<Collider>());
                ukfGo.transform.localScale = Vector3.one * 0.10f;
                Material ukfMat = MakeLitMat(litShader, new Color(0.65f, 0.86f, 0.78f), 0.0f, 0.3f);
                ukfMat.EnableKeyword("_EMISSION");
                ukfMat.SetColor("_EmissionColor", new Color(0.12f, 0.32f, 0.26f));
                ukfGo.GetComponent<MeshRenderer>().sharedMaterial = ukfMat;
            }
            client.ukfMarker = ukfGo.transform;
        }
    }

    private static Transform BuildSideDuctPod(
        string name, Transform parent, Vector3 localPos, Vector3 localEulerDeg,
        Mesh shroudMesh, Mesh bladeMesh, Material shroudMat, Material bladeMat, Material hubMat, Material glowMat,
        out ParticleSystem sidePsOut)
    {
        GameObject pod = new GameObject(name);
        pod.transform.SetParent(parent, false);
        pod.transform.localPosition = localPos;
        pod.transform.localRotation = Quaternion.Euler(localEulerDeg);

        CreateCustomMeshPart("Duct_Shroud", pod.transform, shroudMesh, shroudMat);

        GameObject ring = CreateCustomMeshPart("Intake_Glow_Ring", pod.transform,
            AUVMasterworkMeshes.BuildBulkheadRingMesh("GlowRing", 0.063f, 0.068f, 0.012f, 24), glowMat);
        ring.transform.localPosition = new Vector3(0f, 0f, 0.036f);

        for (int s = 0; s < 3; s++)
        {
            float a = s * 120f;
            CreatePrimitivePart($"Stator_Strut_{s + 1}", PrimitiveType.Cube, pod.transform,
                Quaternion.Euler(0f, 0f, a) * new Vector3(0f, 0.040f, -0.024f),
                new Vector3(0f, 0f, a), new Vector3(0.006f, 0.054f, 0.014f), shroudMat);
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

        // Per-fan lightweight micro-bubble emitter
        GameObject bGo = new GameObject("Side_Fan_Bubbles");
        bGo.transform.SetParent(pod.transform, false);
        bGo.transform.localPosition = new Vector3(0f, 0f, 0.06f);
        sidePsOut = bGo.AddComponent<ParticleSystem>();
        var main = sidePsOut.main;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1.3f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.5f, 1.1f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.010f, 0.024f);
        main.gravityModifier = -0.14f;
        main.maxParticles = 24;
        var em = sidePsOut.emission;
        em.rateOverTime = 0f;
        var sh = sidePsOut.shape;
        sh.shapeType = ParticleSystemShapeType.Cone;
        sh.angle = 15f;
        sh.radius = 0.055f;
        ApplyBubbleParticleMaterial(bGo.GetComponent<ParticleSystemRenderer>(), 0.42f);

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
                if (r > 1.0f) { tex.SetPixel(px, py, Color.clear); continue; }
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
