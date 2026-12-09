using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// V3.5 persistent multi-scene coordinator (DontDestroyOnLoad).
/// Preserves the primary AUV rig, UDP telemetry client, CameraOrbit, and HUD PanelRenderer
/// across Open Ocean, Coastal Bay, Deep Underwater, and Engineering Inspection scenes,
/// deduplicates newly loaded scene rigs before Start(), manages 3D engineering overlays
/// (axes, velocity/NDO vectors, zone callout ring), and handles F1 Presentation Mode.
/// </summary>
[DisallowMultipleComponent]
public class SimulationSessionManager : MonoBehaviour
{
    public static SimulationSessionManager Instance { get; private set; }

    [Header("Persistent References")]
    public AUV_Telemetry_Client telemetryClient;
    public AUVVisualRig visualRig;
    public CameraOrbit cameraOrbit;
    public AUVDashboardController dashboardController;
    public GameObject hudRootObject;
    public GameObject waypointObject;
    public GameObject ukfMarkerObject;

    [Header("V3.5 Overlays & Modes")]
    public bool showEngineeringVectors = true;
    public bool presentationMode = false;
    public int inspectedZoneIndex = -1; // -1 = None, 0..5 = 6 Zones

    private static readonly string[] PersistentRootNames =
    {
        "AUV_Digital_Twin",
        "AUV_HUD",
        "Main Camera",
        "Target_Waypoint",
        "UKF_Marker"
    };

    private static readonly Vector3[] ZoneLocalOffsets =
    {
        new Vector3(0f, 0f, 1.05f),   // Zone 0: Bow Acoustic Cone & Strobe
        new Vector3(0f, 0f, 0.48f),   // Zone 1: VBS Bladder & DVL Assembly
        new Vector3(-0.305f, 0f, 0.42f), // Zone 2: Side Ducted Fans (x4)
        new Vector3(-0.08f, 0f, -0.10f), // Zone 3: Cutaway Bay & PCM-D50
        new Vector3(0f, 0f, -1.04f),  // Zone 4: X-Stern Control Fins
        new Vector3(0f, 0f, -1.24f)   // Zone 5: Kort Shroud & Main Prop
    };

    private static readonly string[] ZoneDescriptions =
    {
        "Zone 1 (Bow): 25 kHz DRFM acoustic transducer nose cone & dorsal strobe.",
        "Zone 2 (Control): Forward titanium VBS bladder tank (+/-5 L) & gimbaled 4-beam DVL.",
        "Zone 3 (Lateral): 8x symmetrical ducted fans (4x90-deg circumferential bays x 2 axial) for full 6-DOF hover & control.",
        "Zone 4 (Avionics): Port cutaway electronics rack, Sony PCM-D50 recorder & 6-DOF CNC IMU.",
        "Zone 5 (Stern Fins): 4x swept NACA-0012 X-stern planes with Hadamard differential mixing.",
        "Zone 6 (Propulsion): Main aft 6-blade skewed bronze rotor inside hydro Kort nozzle (+/-2200 RPM)."
    };

    private Transform overlayRoot;
    private LineRenderer axisNorthLine, axisEastLine, axisDownLine, velVectorLine, ndoVectorLine;
    private LineRenderer inspectRingLine;
    private Vector3 ndoDisplayVec;

    private bool prePresUkfState = true;
    private bool prePresDvlState = true;

    public string ActiveZoneDescription =>
        inspectedZoneIndex >= 0 && inspectedZoneIndex < ZoneDescriptions.Length
            ? ZoneDescriptions[inspectedZoneIndex]
            : "Select a vehicle zone (Bow / VBS / Fans / Avionics / Fins / Prop) to inspect.";

    /// <summary>
    /// Guard called by Awake() of persistent components so freshly loaded scene duplicates
    /// terminate cleanly before binding UDP ports or registering duplicate HUD panels.
    /// </summary>
    public static bool IsDuplicateSceneObject(GameObject candidate)
    {
        if (Instance == null || candidate == null) return false;
        GameObject root = candidate.transform.root.gameObject;
        if (root == Instance.gameObject ||
            root == Instance.hudRootObject ||
            (Instance.cameraOrbit != null && root == Instance.cameraOrbit.transform.root.gameObject) ||
            root == Instance.waypointObject ||
            root == Instance.ukfMarkerObject)
        {
            return false;
        }
        foreach (string n in PersistentRootNames)
        {
            if (root.name == n) return true;
        }
        return false;
    }

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            gameObject.SetActive(false);
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(transform.root.gameObject);
        ResolveAndPersistCoreObjects();
        BuildEngineeringOverlays();
        if (GetComponent<V38DiagnosticHUD>() == null) gameObject.AddComponent<V38DiagnosticHUD>();
        ApplySceneEnvironmentSettings(SceneManager.GetActiveScene().name);
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    void OnEnable()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    void OnDisable()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    private void ResolveAndPersistCoreObjects()
    {
        if (telemetryClient == null) telemetryClient = GetComponent<AUV_Telemetry_Client>();
        if (visualRig == null) visualRig = GetComponent<AUVVisualRig>();

        if (cameraOrbit == null)
        {
            Camera cam = Camera.main;
            if (cam != null) cameraOrbit = cam.GetComponent<CameraOrbit>();
            if (cameraOrbit == null) cameraOrbit = FindAnyObjectByType<CameraOrbit>();
        }
        if (cameraOrbit != null)
        {
            DontDestroyOnLoad(cameraOrbit.transform.root.gameObject);
            if (cameraOrbit.target == null) cameraOrbit.target = transform;
        }

        if (hudRootObject == null) hudRootObject = GameObject.Find("AUV_HUD");
        if (hudRootObject != null)
        {
            DontDestroyOnLoad(hudRootObject);
            if (dashboardController == null) dashboardController = hudRootObject.GetComponent<AUVDashboardController>();
        }

        if (waypointObject == null) waypointObject = GameObject.Find("Target_Waypoint");
        if (waypointObject != null) DontDestroyOnLoad(waypointObject);

        if (ukfMarkerObject == null) ukfMarkerObject = GameObject.Find("UKF_Marker");
        if (ukfMarkerObject != null) DontDestroyOnLoad(ukfMarkerObject);

        if (telemetryClient != null)
        {
            if (waypointObject != null && telemetryClient.waypointMarker == null)
                telemetryClient.waypointMarker = waypointObject.transform;
            if (ukfMarkerObject != null && telemetryClient.ukfMarker == null)
                telemetryClient.ukfMarker = ukfMarkerObject.transform;
        }
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (Instance != this) return;

        // Destroy any non-persistent copies brought in by the newly loaded scene asset
        List<GameObject> roots = new List<GameObject>();
        scene.GetRootGameObjects(roots);
        foreach (GameObject go in roots)
        {
            if (IsDuplicateSceneObject(go))
            {
                go.SetActive(false);
                Destroy(go);
            }
        }

        // Bind newly loaded OceanWaveSurface to our persistent telemetry client
        OceanWaveSurface waveSurf = FindAnyObjectByType<OceanWaveSurface>();
        if (waveSurf != null && telemetryClient != null)
        {
            waveSurf.telemetryClient = telemetryClient;
        }

        // Adapt camera clear color and depth envelope for the loaded environment cleanly
        ApplySceneEnvironmentSettings(scene.name);

        if (dashboardController != null)
        {
            dashboardController.OnEnvironmentSceneChanged(scene.name);
        }
    }

    private void ApplySceneEnvironmentSettings(string sceneName)
    {
        Camera cam = cameraOrbit != null ? cameraOrbit.GetComponent<Camera>() : Camera.main;
        if (telemetryClient == null) return;

        if (sceneName == "CoastalShowcase")
        {
            if (cam != null) { cam.backgroundColor = new Color(0.08f, 0.48f, 0.62f); cam.clearFlags = CameraClearFlags.SolidColor; }
            RenderSettings.ambientSkyColor = new Color(0.28f, 0.64f, 0.76f);
            RenderSettings.ambientEquatorColor = new Color(0.14f, 0.44f, 0.56f);
            RenderSettings.fogColor = new Color(0.06f, 0.38f, 0.50f);
            RenderSettings.fogDensity = 0.012f;
            telemetryClient.SetSceneBoundaries(11f, false);
            telemetryClient.SyncDepthForSceneSwitch(4.5f, 0.55f, 9.75f);
            if (visualRig != null) visualRig.SetInspectionIsolation(false);
            EnsureCoastalEnvironmentLife();
            InspectZone(-1);
        }
        else if (sceneName == "DeepUnderwater")
        {
            if (cam != null) { cam.backgroundColor = new Color(0.014f, 0.062f, 0.125f); cam.clearFlags = CameraClearFlags.SolidColor; }
            RenderSettings.ambientSkyColor = new Color(0.10f, 0.22f, 0.34f);
            RenderSettings.ambientEquatorColor = new Color(0.04f, 0.12f, 0.20f);
            RenderSettings.fogColor = new Color(0.012f, 0.055f, 0.11f);
            RenderSettings.fogDensity = 0.018f;
            telemetryClient.SetSceneBoundaries(120f, false);
            telemetryClient.SyncDepthForSceneSwitch(68f, 0.55f, 118.5f);
            if (visualRig != null) visualRig.SetInspectionIsolation(false);
            EnsureDeepEnvironmentLife();
            InspectZone(-1);
        }
        else if (sceneName == "EngineeringInspection")
        {
            if (cam != null) { cam.backgroundColor = new Color(0.56f, 0.76f, 0.90f); cam.clearFlags = CameraClearFlags.SolidColor; }
            RenderSettings.ambientSkyColor = new Color(0.68f, 0.80f, 0.92f);
            RenderSettings.ambientEquatorColor = new Color(0.45f, 0.54f, 0.62f);
            RenderSettings.ambientGroundColor = new Color(0.22f, 0.26f, 0.30f);
            RenderSettings.fogColor = new Color(0.68f, 0.82f, 0.92f);
            RenderSettings.fogDensity = 0.0025f;
            telemetryClient.SetSceneBoundaries(4f, true);
            telemetryClient.SyncDepthForSceneSwitch(2.2f, 0.5f, 3.8f);
            if (visualRig != null)
            {
                visualRig.SetVariant(AUVVisualRig.VisualVariant.EnhancedRestored);
                visualRig.SetInspectionIsolation(true);
            }
            EnsureInspectionDaytimeBackdrop();
            InspectZone(3);
        }
        else // SampleScene (Normal / Open Ocean)
        {
            if (cam != null) { cam.backgroundColor = new Color(0.032f, 0.19f, 0.32f); cam.clearFlags = CameraClearFlags.SolidColor; }
            RenderSettings.ambientSkyColor = new Color(0.28f, 0.54f, 0.68f);
            RenderSettings.ambientEquatorColor = new Color(0.11f, 0.30f, 0.42f);
            RenderSettings.ambientGroundColor = new Color(0.04f, 0.12f, 0.20f);
            RenderSettings.fogColor = new Color(0.028f, 0.17f, 0.28f);
            RenderSettings.fogDensity = 0.0095f;
            telemetryClient.SetSceneBoundaries(75f, false);
            telemetryClient.SyncDepthForSceneSwitch(50f, 0.55f, 73.5f);
            if (visualRig != null) visualRig.SetInspectionIsolation(false);
            EnsureNormalSeaLife();
            InspectZone(-1);
        }

        // Ensure physical collider exists on loaded seabed / deck plane so meshes maintain solid ground contract
        string[] groundNames = { "Plane", "Seabed", "SandySeabed", "Coastal_Sandy_Seabed", "Sandy_Coastal_Seabed", "Deep_Abyssal_Seabed", "Inspection_Calibration_Deck" };
        foreach (string gName in groundNames)
        {
            GameObject gObj = GameObject.Find(gName);
            if (gObj != null && gObj.activeInHierarchy && gObj.GetComponent<Collider>() == null)
            {
                gObj.AddComponent<MeshCollider>();
            }
        }
    }

    private void EnsureCoastalEnvironmentLife()
    {
        if (GameObject.Find("V41_Coastal_Life") != null) return;
        GameObject root = new GameObject("V41_Coastal_Life");
        Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        Material kelpMat = new Material(lit); kelpMat.SetColor("_BaseColor", new Color(0.14f, 0.52f, 0.28f)); kelpMat.SetFloat("_Smoothness", 0.30f);
        Material coralMat = new Material(lit); coralMat.SetColor("_BaseColor", new Color(0.86f, 0.42f, 0.34f)); coralMat.SetFloat("_Smoothness", 0.25f);
        Material shellMat = new Material(lit); shellMat.SetColor("_BaseColor", new Color(0.90f, 0.84f, 0.72f)); shellMat.SetFloat("_Smoothness", 0.38f);
        for (int i = 0; i < 18; i++)
        {
            float ang = i * 0.38f;
            float rad = 3.2f + (i % 5) * 2.4f;
            float x = Mathf.Cos(ang) * rad;
            float z = Mathf.Sin(ang) * rad;
            if (i % 3 == 0)
            {
                var kelp = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                kelp.name = $"SeaPlant_{i}";
                Destroy(kelp.GetComponent<Collider>());
                kelp.transform.SetParent(root.transform, false);
                kelp.transform.position = new Vector3(x, -10.35f, z);
                kelp.transform.localScale = new Vector3(0.14f, 0.75f + (i % 2) * 0.4f, 0.08f);
                kelp.transform.rotation = Quaternion.Euler(8f * Mathf.Sin(i), i * 35f, 6f);
                kelp.GetComponent<Renderer>().sharedMaterial = kelpMat;
            }
            else if (i % 3 == 1)
            {
                var coral = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                coral.name = $"CoralCluster_{i}";
                Destroy(coral.GetComponent<Collider>());
                coral.transform.SetParent(root.transform, false);
                coral.transform.position = new Vector3(x, -10.78f, z);
                coral.transform.localScale = new Vector3(0.55f, 0.32f, 0.48f);
                coral.GetComponent<Renderer>().sharedMaterial = coralMat;
            }
            else
            {
                var shell = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                shell.name = $"Clamshell_{i}";
                Destroy(shell.GetComponent<Collider>());
                shell.transform.SetParent(root.transform, false);
                shell.transform.position = new Vector3(x, -10.94f, z);
                shell.transform.localScale = new Vector3(0.28f, 0.04f, 0.24f);
                shell.transform.rotation = Quaternion.Euler(0f, i * 42f, 12f);
                shell.GetComponent<Renderer>().sharedMaterial = shellMat;
            }
        }
    }

    private void EnsureNormalSeaLife()
    {
        if (GameObject.Find("V41_NormalSea_Details") != null) return;
        GameObject root = new GameObject("V41_NormalSea_Details");
        Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        Material stoneMat = new Material(lit); stoneMat.SetColor("_BaseColor", new Color(0.22f, 0.28f, 0.32f)); stoneMat.SetFloat("_Smoothness", 0.16f);
        for (int i = 0; i < 8; i++)
        {
            float ang = i * 0.78f;
            float rad = 6f + (i % 4) * 4.5f;
            var boulder = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            boulder.name = $"Pelagic_Seabed_Rock_{i}";
            Destroy(boulder.GetComponent<Collider>());
            boulder.transform.SetParent(root.transform, false);
            boulder.transform.position = new Vector3(Mathf.Cos(ang) * rad, -74.3f, Mathf.Sin(ang) * rad);
            boulder.transform.localScale = new Vector3(2.2f, 1.1f, 1.8f);
            boulder.GetComponent<Renderer>().sharedMaterial = stoneMat;
        }
    }

    private void EnsureDeepEnvironmentLife()
    {
        if (GameObject.Find("V41_Deep_Vents") != null) return;
        GameObject root = new GameObject("V41_Deep_Vents");
        Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        Material basalt = new Material(lit); basalt.SetColor("_BaseColor", new Color(0.14f, 0.18f, 0.23f)); basalt.SetFloat("_Smoothness", 0.20f);
        Material tubeGlow = new Material(lit); tubeGlow.SetColor("_BaseColor", new Color(0.18f, 0.62f, 0.68f)); tubeGlow.EnableKeyword("_EMISSION"); tubeGlow.SetColor("_EmissionColor", new Color(0.08f, 0.36f, 0.42f));
        for (int i = 0; i < 6; i++)
        {
            float a = i * 1.05f;
            var vent = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            vent.name = $"Abyssal_Vent_{i}";
            Destroy(vent.GetComponent<Collider>());
            vent.transform.SetParent(root.transform, false);
            vent.transform.position = new Vector3(Mathf.Cos(a) * 9f, -118.5f, Mathf.Sin(a) * 9f);
            vent.transform.localScale = new Vector3(0.85f, 1.8f, 0.85f);
            vent.GetComponent<Renderer>().sharedMaterial = basalt;

            var lip = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            lip.name = $"Vent_BioGlow_{i}";
            Destroy(lip.GetComponent<Collider>());
            lip.transform.SetParent(vent.transform, false);
            lip.transform.localPosition = new Vector3(0f, 0.95f, 0f);
            lip.transform.localScale = new Vector3(0.55f, 0.25f, 0.55f);
            lip.GetComponent<Renderer>().sharedMaterial = tubeGlow;
        }
    }

    private void EnsureInspectionDaytimeBackdrop()
    {
        if (GameObject.Find("V41_Inspection_Daytime_Backdrop") != null) return;
        // Built purely inside active EngineeringInspection scene -> auto-destroyed upon loading underwater scenes!
        GameObject root = new GameObject("V41_Inspection_Daytime_Backdrop");
        Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        Shader unlit = Shader.Find("Universal Render Pipeline/Unlit") ?? lit;

        GameObject seaPlane = GameObject.CreatePrimitive(PrimitiveType.Plane);
        seaPlane.name = "Inspection_Calm_Bay_Water";
        Destroy(seaPlane.GetComponent<Collider>());
        seaPlane.transform.SetParent(root.transform, false);
        seaPlane.transform.position = new Vector3(0f, -4.05f, 0f);
        seaPlane.transform.localScale = new Vector3(30f, 1f, 30f);
        Material bayMat = new Material(lit);
        bayMat.SetColor("_BaseColor", new Color(0.18f, 0.46f, 0.58f));
        bayMat.SetFloat("_Smoothness", 0.72f);
        seaPlane.GetComponent<Renderer>().sharedMaterial = bayMat;

        // Distant daytime coastal ridge silhouettes on horizon (pure lightweight static low-poly hills)
        Material ridgeMat = new Material(unlit) { color = new Color(0.32f, 0.44f, 0.48f, 1f) };
        for (int i = 0; i < 10; i++)
        {
            float a = (i / 10f) * Mathf.PI * 2f;
            float r = 105f;
            var hill = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            hill.name = $"Distant_Coast_Hill_{i}";
            Destroy(hill.GetComponent<Collider>());
            hill.transform.SetParent(root.transform, false);
            hill.transform.position = new Vector3(Mathf.Cos(a) * r, -4.6f, Mathf.Sin(a) * r);
            hill.transform.localScale = new Vector3(72f, 8.5f + (i % 3) * 3.5f, 26f);
            hill.transform.LookAt(Vector3.zero);
            hill.GetComponent<Renderer>().sharedMaterial = ridgeMat;
        }
        GameObject oldKey = GameObject.Find("Inspection_Cutaway_KeyLight");
        if (oldKey != null) { Light okl = oldKey.GetComponent<Light>(); if (okl != null) okl.intensity = 0.85f; }

        GameObject sunGo = GameObject.Find("Directional Light");
        if (sunGo != null)
        {
            sunGo.transform.rotation = Quaternion.Euler(46f, 165f, 0f);
            Light sun = sunGo.GetComponent<Light>();
            if (sun != null) { sun.color = new Color(1.0f, 0.96f, 0.90f); sun.intensity = 1.95f; }
        }
    }

    public void SwitchEnvironmentScene(string sceneName)
    {
        if (SceneManager.GetActiveScene().name == sceneName) return;
        if (Application.CanStreamedLevelBeLoaded(sceneName))
        {
            SceneManager.LoadScene(sceneName);
        }
        else
        {
            Debug.LogWarning($"[SimulationSessionManager] Scene '{sceneName}' is not registered in Build Settings. Run MarineDigitalTwin -> V3.3 Build All Presentation Assets.");
        }
    }

    public void TogglePresentationMode()
    {
        SetPresentationMode(!presentationMode);
    }

    public void SetPresentationMode(bool enabled)
    {
        presentationMode = enabled;
        if (enabled)
        {
            if (telemetryClient != null)
            {
                prePresUkfState = telemetryClient.showUkfMarker;
                telemetryClient.showUkfMarker = false;
            }
            if (visualRig != null)
            {
                prePresDvlState = visualRig.showDvlBeams;
                visualRig.showDvlBeams = false;
            }
        }
        else
        {
            if (telemetryClient != null) telemetryClient.showUkfMarker = prePresUkfState;
            if (visualRig != null) visualRig.showDvlBeams = prePresDvlState;
        }
        if (hudRootObject != null && dashboardController != null)
        {
            dashboardController.SetPresentationOverlayHidden(enabled);
        }
    }

    public void InspectZone(int zoneIndex)
    {
        inspectedZoneIndex = zoneIndex;
        if (zoneIndex >= 0 && zoneIndex < ZoneLocalOffsets.Length && cameraOrbit != null)
        {
            cameraOrbit.SetPreset(zoneIndex == 3 || zoneIndex == 1
                ? CameraOrbit.CameraPreset.CutawayClose
                : (zoneIndex == 0 ? CameraOrbit.CameraPreset.BowSonar : CameraOrbit.CameraPreset.PortSide));
        }
    }

    private void BuildEngineeringOverlays()
    {
        GameObject root = new GameObject("V35_Engineering_Overlays");
        root.transform.SetParent(transform, false);
        overlayRoot = root.transform;

        Shader unlit = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
        axisNorthLine = CreateVectorLine("Axis_North", new Color(0.98f, 0.30f, 0.28f, 0.85f), 0.022f, unlit);
        axisEastLine = CreateVectorLine("Axis_East", new Color(0.28f, 0.96f, 0.45f, 0.85f), 0.022f, unlit);
        axisDownLine = CreateVectorLine("Axis_Down", new Color(0.30f, 0.62f, 1.0f, 0.85f), 0.022f, unlit);
        velVectorLine = CreateVectorLine("Vec_Velocity", new Color(0.14f, 0.94f, 1.0f, 0.95f), 0.032f, unlit);
        ndoVectorLine = CreateVectorLine("Vec_NDO_Dist", new Color(0.98f, 0.68f, 0.16f, 0.95f), 0.030f, unlit);

        GameObject ringGo = new GameObject("Zone_Inspect_Ring");
        ringGo.transform.SetParent(overlayRoot, false);
        inspectRingLine = ringGo.AddComponent<LineRenderer>();
        inspectRingLine.useWorldSpace = false;
        inspectRingLine.loop = true;
        inspectRingLine.positionCount = 28;
        inspectRingLine.startWidth = 0.016f;
        inspectRingLine.endWidth = 0.016f;
        if (unlit != null)
            inspectRingLine.sharedMaterial = new Material(unlit) { color = new Color(0.22f, 0.96f, 0.86f, 0.92f) };
        for (int i = 0; i < 28; i++)
        {
            float ang = (i / 28f) * Mathf.PI * 2f;
            inspectRingLine.SetPosition(i, new Vector3(0f, Mathf.Cos(ang) * 0.28f, Mathf.Sin(ang) * 0.28f));
        }
        ringGo.SetActive(false);
    }

    private LineRenderer CreateVectorLine(string name, Color col, float width, Shader unlit)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(overlayRoot, false);
        LineRenderer lr = go.AddComponent<LineRenderer>();
        lr.useWorldSpace = true;
        lr.positionCount = 2;
        lr.startWidth = width;
        lr.endWidth = width * 0.45f;
        if (unlit != null) lr.sharedMaterial = new Material(unlit) { color = col };
        return lr;
    }

    void LateUpdate()
    {
#if ENABLE_INPUT_SYSTEM
        if (Keyboard.current != null && Keyboard.current.f1Key.wasPressedThisFrame)
        {
            TogglePresentationMode();
        }
#endif
        UpdateEngineeringOverlays();
    }

    private void UpdateEngineeringOverlays()
    {
        if (overlayRoot == null) return;
        bool showVec = showEngineeringVectors && !presentationMode;
        bool showRing = inspectedZoneIndex >= 0 && inspectedZoneIndex < ZoneLocalOffsets.Length && !presentationMode;

        axisNorthLine.enabled = showVec;
        axisEastLine.enabled = showVec;
        axisDownLine.enabled = showVec;
        velVectorLine.enabled = showVec;
        ndoVectorLine.enabled = showVec;
        inspectRingLine.gameObject.SetActive(showRing);

        if (showRing)
        {
            inspectRingLine.transform.localPosition = ZoneLocalOffsets[inspectedZoneIndex];
            inspectRingLine.transform.localRotation = Quaternion.Euler(0f, Mathf.Sin(Time.time * 2.4f) * 14f, 0f);
        }

        if (!showVec || telemetryClient == null) return;

        Vector3 center = transform.position;
        Vector3 triadOrigin = center + Vector3.up * 0.58f;
        axisNorthLine.SetPosition(0, triadOrigin); axisNorthLine.SetPosition(1, triadOrigin + Vector3.forward * 0.58f);
        axisEastLine.SetPosition(0, triadOrigin); axisEastLine.SetPosition(1, triadOrigin + Vector3.right * 0.52f);
        axisDownLine.SetPosition(0, triadOrigin); axisDownLine.SetPosition(1, triadOrigin + Vector3.down * 0.36f);

        AUV_Telemetry_Client.TelemetrySnapshot snap = telemetryClient.GetSnapshot();
        // Body velocity (u=forward, v=right, w=down) mapped to Unity world direction
        Vector3 bodyVelUnity = transform.TransformDirection(new Vector3(snap.bodyVelocity.y, -snap.bodyVelocity.z, snap.bodyVelocity.x));
        if (bodyVelUnity.magnitude > 0.05f)
        {
            Vector3 vDir = bodyVelUnity.normalized;
            velVectorLine.SetPosition(0, center + vDir * 0.34f);
            velVectorLine.SetPosition(1, center + vDir * Mathf.Clamp(0.45f + bodyVelUnity.magnitude * 0.80f, 0.55f, 2.5f));
        }
        else
        {
            velVectorLine.enabled = false;
        }

        Vector3 ndoUnity = transform.TransformDirection(new Vector3(snap.ndoDisturbance.y, -snap.ndoDisturbance.z, snap.ndoDisturbance.x));
        ndoDisplayVec = Vector3.Lerp(ndoDisplayVec, ndoUnity, Mathf.Clamp01(Time.deltaTime * 4.5f));
        if (ndoDisplayVec.magnitude > 5.0f)
        {
            Vector3 nDir = ndoDisplayVec.normalized;
            ndoVectorLine.SetPosition(0, center + nDir * 0.36f);
            ndoVectorLine.SetPosition(1, center + nDir * Mathf.Clamp(0.42f + ndoDisplayVec.magnitude * 0.022f, 0.52f, 2.2f));
        }
        else
        {
            ndoVectorLine.enabled = false;
        }
    }
}
