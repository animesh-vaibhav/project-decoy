using System;
using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using UnityEngine;

/// <summary>
/// Stage 2/5 V3.4 bidirectional UDP bridge (ports 5005/5006) decoding 42-float (168-byte)
/// telemetry packets: 12-DOF state, angular rates (p,q,r), 4 side fan RPMs, VBS, NDO,
/// UKF, ONNX inference latency & residual, packet Hz, position/velocity guidance modes,
/// and configurable real-coordinate breadcrumb trajectory + predicted target arc.
/// </summary>
public class AUV_Telemetry_Client : MonoBehaviour
{
    public enum TrailStyle
    {
        Engineering = 0,
        Cinematic = 1,
        Hidden = 2
    }

    public struct TelemetrySnapshot
    {
        public bool connected;
        public bool paused;
        public float packetRateHz;
        public Vector3 nedPosition;
        public Vector3 targetNedPosition;
        public Vector3 nedEulerRad;
        public float targetHeadingDeg;
        public Vector3 bodyVelocity;
        public Vector3 targetVelocity;
        public Vector3 angularVelocityRad;
        public float surgeAcceleration;
        public Vector3 thrustCmd;
        public Vector3 ukfNedPosition;
        public Vector3 ndoDisturbance;
        public float densityRho;
        public float soundSpeed;
        public float spoofDelay;
        public float spoofDoppler;
        public float aftRpm;
        public float simTime;
        public Vector4 finAnglesRad;
        public float sideFanRpm;
        public Vector4 sideFanRpms; // PF, PA, SF, SA
        public float vbsVolumeM3;
        public float saturationRatio;
        public int envelopeFlags;
        public float backendStepMs;
        public float onnxInferenceMs;
        public float pinnResidualNorm;
        public string controllerMode;
        public string guidanceMode;
        public string missionState;
        public string pathMode;
        public string actuatorConfig;
        public float seabedDepthM;
        public bool inspectionMode;
        public bool verticalSonarMode;
        public bool waypointClampedSafe;
        public bool seabedContact;
        public bool surfaceContact;
        public Vector4 vertFanRpms;
        public float desiredHeadingDeg;
        public float crossTrackErrorM;
        public float headingErrorDeg;
        public int pathWaypointIndex;
        public int pathWaypointCount;
        public Vector3 activeWaypointNed;
        public Vector3 unityRawPosition;
        public Vector3 unityUkfPosition;
        public long packetsSent;
        public long packetsReceived;
        public long invalidPackets;
        public long parseErrors;
        public long sendErrors;
        public float lastPacketAgeSec;
        public int lastPacketBytes;
        public int lastSentBytes;
    }

    [Header("Scene References")]
    public Transform mainPropeller;
    public Transform waypointMarker;
    public Transform ukfMarker;
    public ParticleSystem wakeParticles;
    public AUVVisualRig visualRig;

    [Header("Visualization")]
    public bool useRawPose = false;
    public bool showUkfMarker = true;
    public TrailStyle trailStyle = TrailStyle.Engineering;
    [Range(12, 84)]
    public int trailLength = 56;
    public float smoothTime = 0.08f;

    // Guidance, Environment, Wave & Propulsion command state (NED coordinates)
    private string guidanceMode = "position"; // "position", "velocity", "attitude", or "manual"
    private string pathMode = "waypoint";     // "waypoint", "patrol", or "survey"
    private string actuatorConfig = "8fan";   // "8fan" (4x90-deg x 2 full-rank) or "4fan"
    private string terrainMode = "flat";      // "flat", "sloping", "uneven"
    private float seabedDepthM = 75f;
    private bool inspectionMode = false;
    private bool verticalSonarMode = false;
    public bool VerticalSonarMode => verticalSonarMode;
    private float targetX = 0f;
    private float targetY = 0f;
    private float targetDepthZ = 50f;
    private float targetVx = 0f;
    private float targetVy = 0f;
    private float targetVz = 0f;
    private float targetRollDeg = 0f;
    private float targetPitchDeg = 0f;
    private float targetYawDeg = 0f;
    private float manualSurge = 0f;
    private float manualSway = 0f;
    private float manualHeave = 0f;
    private float manualRoll = 0f;
    private float manualPitch = 0f;
    private float manualYaw = 0f;

    private float currentVx = 0f;
    private float currentVy = 0f;
    private float distForceX = 0f;
    private float distForceY = 0f;
    private float waterTemperature = 15f;
    private float waterSalinity = 35f;
    private float waveHeight = 0.6f;
    private float wavePeriod = 6.5f;
    private float waveDirectionDeg = 45f;
    private float drfmFreqKhz = 25f;
    private float drfmPhantomRange = 1500f;
    private float drfmPhantomSpeed = 5f;
    private string controllerMode = "fossen";
    private bool enableSideFans = true;
    private bool simPaused = false;
    private bool pendingReset = false;
    private float pendingInitZ = -1f;
    private bool commandDirty = true;
    private float nextSendTime = 0f;
    private const float SendIntervalSec = 0.05f;

    private Vector3 positionVelocity = Vector3.zero;
    private TrailRenderer trajectoryTrail;

    // Pooled 3D Breadcrumb Dots strictly using actual recorded positions
    private const int MaxBreadcrumbPool = 84;
    private Transform breadcrumbRoot;
    private Transform[] breadcrumbPool;
    private Material[] breadcrumbMats;
    private int breadcrumbHead = 0;
    private Vector3 lastDotPos = Vector3.positiveInfinity;
    private LineRenderer targetArcLine;

    private UdpClient udpClient;
    private UdpClient udpExtClient;
    private IPEndPoint pythonEndpoint;
    private Thread receiveThread;
    private Thread extReceiveThread;
    private volatile bool isRunning;

    private readonly object telemetryLock = new object();
    private Vector3 physicalPosition = new Vector3(0f, -50f, 0f);
    private Quaternion physicalRotation = Quaternion.identity;
    private Vector3 prevPhysicalPosition = new Vector3(0f, -50f, 0f);
    private Quaternion prevPhysicalRotation = Quaternion.identity;
    private long prevPacketUtcTicks = 0;
    private Vector3 ukfUnityPosition = new Vector3(0f, -50f, 0f);

    private Vector3 rawNedPosition = new Vector3(0f, 0f, 50f);
    private Vector3 rawNedEulerRad = Vector3.zero;
    private Vector3 rawBodyVelocity = Vector3.zero;
    private Vector3 rawAngularVelRad = Vector3.zero;
    private float rawSurgeAccel = 0f;
    private float prevSurgeU = 0f;
    private float prevSimTimeForAccel = -1f;
    private Vector3 rawThrustCmd = Vector3.zero;
    private Vector3 rawUkfNedPos = new Vector3(0f, 0f, 50f);
    private Vector3 rawNdoDist = Vector3.zero;
    private float rawDensityRho = 1025f;
    private float rawSoundSpeed = 1500f;
    private float rawSpoofDelay = 0f;
    private float rawSpoofDoppler = 0f;
    private float rawAftRpm = 0f;
    private float rawSimTime = 0f;
    private Vector4 rawFinAnglesRad = Vector4.zero;
    private float rawSideFanRpm = 0f;
    private Vector4 rawSideFanRpms = Vector4.zero;
    private Vector4 rawVertFanRpms = Vector4.zero;
    private float rawDesiredHeadingDeg = 0f;
    private float rawCrossTrackM = 0f;
    private float rawHeadingErrDeg = 0f;
    private float rawExtSeabedDepthM = 75f;
    private int rawPathModeId = 0;
    private int rawPathWpIdx = 0;
    private int rawPathWpCount = 0;
    private Vector3 rawActiveWpNed = Vector3.zero;
    private float rawVbsVolM3 = 0f;
    private float rawSaturationRatio = 0f;
    private int rawEnvelopeFlags = 1;
    private float rawBackendStepMs = 0f;
    private float rawOnnxMs = 0f;
    private float rawPinnRes = 0f;
    private bool hasExtQuat = false;
    private Quaternion rawExtUnityQuat = Quaternion.identity;
    private long lastExtQuatTicks = 0;
    private float rawPacketHz = 0f;
    private long lastPacketUtcTicks = 0;
    private long packetsSentCount = 0;
    private long packetsReceivedCount = 0;
    private long invalidPacketCount = 0;
    private long parseErrorCount = 0;
    private long sendErrorCount = 0;
    private int lastPacketBytes = 0;
    private int lastSentBytes = 0;
    private bool clearTrailOnNextFrame = true;

    private struct RecordedSample
    {
        public float simTime;
        public Vector3 nedPos;
        public Vector3 nedEulerRad;
        public Vector3 bodyVel;
        public Vector3 angVelRad;
        public float aftRpm;
        public Vector4 sideFanRpms;
        public Vector4 finAnglesRad;
        public float vbsVolM3;
        public Vector3 thrustCmd;
        public Vector3 ndoDist;
    }

    private const int MaxRecordSamples = 1200; // ~60s at 20 Hz
    private readonly System.Collections.Generic.List<RecordedSample> recordedSamples =
        new System.Collections.Generic.List<RecordedSample>(MaxRecordSamples);
    private bool isRecording = false;
    private bool isReplaying = false;
    private float replayCursor = 0f;
    private float lastRecordStamp = -1f;

    public float TargetX => targetX;
    public float TargetY => targetY;
    public float TargetDepthZ => targetDepthZ;
    public float TargetRollDeg => targetRollDeg;
    public float TargetPitchDeg => targetPitchDeg;
    public float TargetYawDeg => targetYawDeg;
    public float WaveHeight => waveHeight;
    public float WavePeriod => wavePeriod;
    public float WaveDirectionDeg => waveDirectionDeg;
    public string ControllerMode => controllerMode;
    public string GuidanceMode => guidanceMode;
    public bool EnableSideFans => enableSideFans;
    public bool IsPaused => simPaused;
    public bool IsRecording => isRecording;
    public bool IsReplaying => isReplaying;
    public int RecordedCount => recordedSamples.Count;

    void Awake()
    {
        if (SimulationSessionManager.IsDuplicateSceneObject(gameObject))
        {
            gameObject.SetActive(false);
            Destroy(gameObject);
            return;
        }
        if (transform.position.y > -20f)
        {
            float zInit = Mathf.Clamp(-transform.position.y, 1.5f, 20f);
            targetDepthZ = zInit;
            pendingReset = true;
            pendingInitZ = zInit;
            commandDirty = true;
            physicalPosition = new Vector3(0f, -zInit, 0f);
            rawNedPosition = new Vector3(0f, 0f, zInit);
            rawUkfNedPos = rawNedPosition;
            ukfUnityPosition = physicalPosition;
        }
        else
        {
            transform.position = new Vector3(0f, -50f, 0f);
            physicalPosition = transform.position;
        }
        useRawPose = false;
        transform.rotation = Quaternion.identity;
        if (visualRig == null) visualRig = GetComponent<AUVVisualRig>();
    }

    void Start()
    {
        SetupTrajectoryTrail();
        SetupBreadcrumbPoolAndArc();

        pythonEndpoint = new IPEndPoint(IPAddress.Parse("127.0.0.1"), 5005);
        try
        {
            udpClient = new UdpClient();
            udpClient.ExclusiveAddressUse = false;
            udpClient.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
            udpClient.Client.Bind(new IPEndPoint(IPAddress.Any, 5006));
            udpClient.Client.ReceiveTimeout = 250;

            isRunning = true;
            receiveThread = new Thread(ReceiveData)
            {
                IsBackground = true,
                Name = "AUV_UDP_Receive"
            };
            receiveThread.Start();

            try
            {
                udpExtClient = new UdpClient();
                udpExtClient.ExclusiveAddressUse = false;
                udpExtClient.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
                udpExtClient.Client.Bind(new IPEndPoint(IPAddress.Any, 5007));
                udpExtClient.Client.ReceiveTimeout = 250;
                extReceiveThread = new Thread(ReceiveExtData)
                {
                    IsBackground = true,
                    Name = "AUV_UDP_Ext_Receive"
                };
                extReceiveThread.Start();
            }
            catch (SocketException)
            {
                try { udpExtClient?.Close(); } catch (Exception) { }
                udpExtClient = null;
            }
        }
        catch (SocketException ex)
        {
            Debug.LogWarning($"[AUV_Telemetry_Client] UDP 5006 bind deferred ({ex.Message}); running stand-alone visuals.");
            try { udpClient?.Close(); } catch (Exception) { }
            udpClient = null;
        }
    }

    private void SetupTrajectoryTrail()
    {
        trajectoryTrail = GetComponent<TrailRenderer>();
        if (trajectoryTrail == null)
        {
            trajectoryTrail = gameObject.AddComponent<TrailRenderer>();
        }
        trajectoryTrail.time = 20f;
        trajectoryTrail.minVertexDistance = 0.22f;
        trajectoryTrail.startWidth = 0.055f;
        trajectoryTrail.endWidth = 0.008f;
        Shader shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
        if (shader != null)
        {
            Material trailMat = new Material(shader);
            trailMat.color = new Color(0.14f, 0.88f, 1.0f, 0.72f);
            trajectoryTrail.material = trailMat;
        }
        Gradient grad = new Gradient();
        grad.SetKeys(
            new[] { new GradientColorKey(new Color(0.15f, 0.94f, 1.0f), 0f), new GradientColorKey(new Color(0.05f, 0.45f, 0.9f), 1f) },
            new[] { new GradientAlphaKey(0.75f, 0f), new GradientAlphaKey(0.0f, 1f) }
        );
        trajectoryTrail.colorGradient = grad;
        trajectoryTrail.Clear();
    }

    private void SetupBreadcrumbPoolAndArc()
    {
        GameObject rootGo = new GameObject("Trajectory_Breadcrumbs_And_Arc");
        DontDestroyOnLoad(rootGo);
        breadcrumbRoot = rootGo.transform;

        Shader unlit = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
        breadcrumbPool = new Transform[MaxBreadcrumbPool];
        breadcrumbMats = new Material[MaxBreadcrumbPool];
        for (int i = 0; i < MaxBreadcrumbPool; i++)
        {
            GameObject dot = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            dot.name = $"Trail_Dot_{i:D2}";
            Destroy(dot.GetComponent<Collider>());
            dot.transform.SetParent(breadcrumbRoot, false);
            dot.transform.localScale = Vector3.one * 0.06f;
            if (unlit != null)
            {
                Material dm = new Material(unlit);
                dm.color = new Color(0.20f, 0.92f, 1.0f, 0.85f);
                dot.GetComponent<MeshRenderer>().sharedMaterial = dm;
                breadcrumbMats[i] = dm;
            }
            dot.SetActive(false);
            breadcrumbPool[i] = dot.transform;
        }

        GameObject arcGo = new GameObject("Predicted_Guidance_Arc");
        arcGo.transform.SetParent(breadcrumbRoot, false);
        targetArcLine = arcGo.AddComponent<LineRenderer>();
        targetArcLine.useWorldSpace = true;
        targetArcLine.positionCount = 20;
        targetArcLine.startWidth = 0.022f;
        targetArcLine.endWidth = 0.010f;
        if (unlit != null)
        {
            targetArcLine.sharedMaterial = new Material(unlit) { color = new Color(0.25f, 1.0f, 0.72f, 0.48f) };
        }
    }

    public void SetTrailStyle(TrailStyle style)
    {
        trailStyle = style;
        ApplyTrailStyle();
    }

    public void SetTrailLength(int length)
    {
        trailLength = Mathf.Clamp(length, 12, MaxBreadcrumbPool);
        if (trajectoryTrail != null)
        {
            trajectoryTrail.time = Mathf.Lerp(8f, 34f, (float)trailLength / MaxBreadcrumbPool);
        }
    }

    private void ApplyTrailStyle()
    {
        if (trajectoryTrail != null)
        {
            trajectoryTrail.enabled = trailStyle != TrailStyle.Hidden;
            trajectoryTrail.startWidth = trailStyle == TrailStyle.Cinematic ? 0.11f : 0.045f;
        }
        if (breadcrumbRoot != null)
        {
            breadcrumbRoot.gameObject.SetActive(trailStyle != TrailStyle.Hidden);
        }
    }

    public void ClearBreadcrumbs()
    {
        if (trajectoryTrail != null) trajectoryTrail.Clear();
        if (breadcrumbPool != null)
        {
            for (int i = 0; i < breadcrumbPool.Length; i++)
            {
                if (breadcrumbPool[i] != null) breadcrumbPool[i].gameObject.SetActive(false);
            }
        }
        breadcrumbHead = 0;
        lastDotPos = Vector3.positiveInfinity;
    }

    /// <summary>
    /// Map right-handed NED world position [x_North, y_East, z_Down] (m)
    /// into left-handed Unity world space [X=East, Y=-Down (Up), Z=North] (m).
    /// Note: Sea surface lies at Y = 0 and seabeds lie at negative Y.
    /// </summary>
    public static Vector3 NedToUnityPosition(float xNorth, float yEast, float zDown)
    {
        return new Vector3(yEast, -zDown, xNorth);
    }

    /// <summary>
    /// Map ZYX NED Euler attitude (roll phi, pitch theta, yaw psi in rad) to a Unity Quaternion.
    /// Aligns Unity +Z forward with body-X surge and Unity +Y up with body-up (-Z_body).
    /// Note: For near-vertical (+90 deg) sonar pitch maneuvers, prefer NedQuatToUnityRotation.
    /// </summary>
    public static Quaternion NedToUnityRotation(float phi, float theta, float psi)
    {
        float cPhi = Mathf.Cos(phi);
        float sPhi = Mathf.Sin(phi);
        float cTh = Mathf.Cos(theta);
        float sTh = Mathf.Sin(theta);
        float cPs = Mathf.Cos(psi);
        float sPs = Mathf.Sin(psi);

        Vector3 forwardUnity = new Vector3(sPs * cTh, sTh, cPs * cTh);
        Vector3 upUnity = new Vector3(
            -sPs * sTh * cPhi + cPs * sPhi,
            cTh * cPhi,
            -cPs * sTh * cPhi - sPs * sPhi
        );
        if (forwardUnity.sqrMagnitude < 1e-6f || upUnity.sqrMagnitude < 1e-6f)
        {
            return Quaternion.identity;
        }
        return Quaternion.LookRotation(forwardUnity.normalized, upUnity.normalized);
    }

    public static Quaternion NedQuatToUnityRotation(float qw, float qx, float qy, float qz)
    {
        float n = Mathf.Sqrt(qw * qw + qx * qx + qy * qy + qz * qz);
        if (n < 1e-6f) return Quaternion.identity;
        float inv = 1f / n;
        qw *= inv; qx *= inv; qy *= inv; qz *= inv;

        // Body +X (forward) in NED & Body -Z (dorsal up) in NED mapped into Unity (E, -D, N)
        float r00 = 1f - 2f * (qy * qy + qz * qz);
        float r10 = 2f * (qx * qy + qw * qz);
        float r20 = 2f * (qx * qz - qw * qy);
        float r02 = 2f * (qx * qz + qw * qy);
        float r12 = 2f * (qy * qz - qw * qx);
        float r22 = 1f - 2f * (qx * qx + qy * qy);

        Vector3 forwardUnity = new Vector3(r10, -r20, r00);
        Vector3 upUnity = new Vector3(-r12, r22, -r02);
        if (forwardUnity.sqrMagnitude < 1e-6f || upUnity.sqrMagnitude < 1e-6f)
        {
            return Quaternion.identity;
        }
        return Quaternion.LookRotation(forwardUnity.normalized, upUnity.normalized);
    }

    public void SetGuidanceMode(string mode)
    {
        if ((mode == "position" || mode == "velocity" || mode == "attitude" || mode == "manual") && guidanceMode != mode)
        {
            guidanceMode = mode;
            commandDirty = true;
        }
    }

    public void SetPathMode(string mode)
    {
        if ((mode == "waypoint" || mode == "patrol" || mode == "survey") && pathMode != mode)
        {
            pathMode = mode;
            commandDirty = true;
        }
    }

    public void SetActuatorConfig(string cfg)
    {
        if ((cfg == "8fan" || cfg == "4fan") && actuatorConfig != cfg)
        {
            actuatorConfig = cfg;
            commandDirty = true;
        }
    }

    public void SetVerticalSonarMode(bool enabled)
    {
        if (verticalSonarMode != enabled)
        {
            verticalSonarMode = enabled;
            commandDirty = true;
        }
    }

    public void SetTerrainMode(string mode)
    {
        if ((mode == "flat" || mode == "sloping" || mode == "uneven") && terrainMode != mode)
        {
            terrainMode = mode;
            commandDirty = true;
        }
    }

    public void SetSceneBoundaries(float seabedDepthMeters, bool isInspection)
    {
        seabedDepthM = Mathf.Clamp(seabedDepthMeters, 2.5f, 250f);
        inspectionMode = isInspection;
        if (visualRig != null) visualRig.SetSeabedDepth(seabedDepthM);
        commandDirty = true;
    }

    public void SetRawPose(bool raw)
    {
        useRawPose = raw;
    }

    public void SetGuidanceTarget(float xNorth, float yEast, float zDown)
    {
        if (Mathf.Abs(targetX - xNorth) > 1e-4f || Mathf.Abs(targetY - yEast) > 1e-4f || Mathf.Abs(targetDepthZ - zDown) > 1e-4f)
        {
            targetX = xNorth;
            targetY = yEast;
            targetDepthZ = zDown;
            commandDirty = true;
        }
    }

    public void SetGuidanceVelocity(float uRef, float vRef, float wRef)
    {
        if (Mathf.Abs(targetVx - uRef) > 1e-4f || Mathf.Abs(targetVy - vRef) > 1e-4f || Mathf.Abs(targetVz - wRef) > 1e-4f)
        {
            targetVx = uRef;
            targetVy = vRef;
            targetVz = wRef;
            commandDirty = true;
        }
    }

    public void SetAttitudeTarget(float rollDeg, float pitchDeg, float yawDeg)
    {
        float r = Mathf.Clamp(rollDeg, -85f, 85f);
        float p = Mathf.Clamp(pitchDeg, -90f, 90f);
        float y = Mathf.Repeat(yawDeg + 180f, 360f) - 180f;
        if (Mathf.Abs(targetRollDeg - r) > 1e-4f || Mathf.Abs(targetPitchDeg - p) > 1e-4f || Mathf.Abs(targetYawDeg - y) > 1e-4f)
        {
            targetRollDeg = r;
            targetPitchDeg = p;
            targetYawDeg = y;
            commandDirty = true;
        }
    }

    public void SetManualControl(float surge, float sway, float heave, float roll, float pitch, float yaw)
    {
        float su = Mathf.Clamp(surge, -1f, 1f);
        float sw = Mathf.Clamp(sway, -1f, 1f);
        float hv = Mathf.Clamp(heave, -1f, 1f);
        float rl = Mathf.Clamp(roll, -1f, 1f);
        float pt = Mathf.Clamp(pitch, -1f, 1f);
        float yw = Mathf.Clamp(yaw, -1f, 1f);
        if (Mathf.Abs(manualSurge - su) > 1e-4f || Mathf.Abs(manualSway - sw) > 1e-4f || Mathf.Abs(manualHeave - hv) > 1e-4f ||
            Mathf.Abs(manualRoll - rl) > 1e-4f || Mathf.Abs(manualPitch - pt) > 1e-4f || Mathf.Abs(manualYaw - yw) > 1e-4f)
        {
            manualSurge = su;
            manualSway = sw;
            manualHeave = hv;
            manualRoll = rl;
            manualPitch = pt;
            manualYaw = yw;
            commandDirty = true;
        }
    }

    public void SyncDepthForSceneSwitch(float defaultZ, float minZ, float maxZ)
    {
        float nextZ = Mathf.Clamp(defaultZ, minZ, maxZ);
        targetX = 0f;
        targetY = 0f;
        targetDepthZ = nextZ;
        pendingReset = true;
        pendingInitZ = nextZ;
        commandDirty = true;
        clearTrailOnNextFrame = true;
        lock (telemetryLock)
        {
            physicalPosition = new Vector3(0f, -nextZ, 0f);
            physicalRotation = Quaternion.identity;
            rawNedPosition = new Vector3(0f, 0f, nextZ);
            rawUkfNedPos = rawNedPosition;
            ukfUnityPosition = physicalPosition;
        }
    }

    public void StartRecording()
    {
        isReplaying = false;
        recordedSamples.Clear();
        lastRecordStamp = -1f;
        isRecording = true;
    }

    public void StopRecording()
    {
        isRecording = false;
    }

    public void StartReplay()
    {
        if (recordedSamples.Count < 2) return;
        isRecording = false;
        isReplaying = true;
        replayCursor = 0f;
        clearTrailOnNextFrame = true;
    }

    public void StopReplay()
    {
        isReplaying = false;
    }

    public void SetEnvironment(float cVx, float cVy, float dFx, float dFy, float tempC, float salPsu)
    {
        if (Mathf.Abs(currentVx - cVx) > 1e-4f || Mathf.Abs(currentVy - cVy) > 1e-4f ||
            Mathf.Abs(distForceX - dFx) > 1e-4f || Mathf.Abs(distForceY - dFy) > 1e-4f ||
            Mathf.Abs(waterTemperature - tempC) > 1e-4f || Mathf.Abs(waterSalinity - salPsu) > 1e-4f)
        {
            currentVx = cVx;
            currentVy = cVy;
            distForceX = dFx;
            distForceY = dFy;
            waterTemperature = tempC;
            waterSalinity = salPsu;
            commandDirty = true;
        }
    }

    public void SetWaves(float heightM, float periodS, float dirDeg)
    {
        if (Mathf.Abs(waveHeight - heightM) > 1e-4f || Mathf.Abs(wavePeriod - periodS) > 1e-4f || Mathf.Abs(waveDirectionDeg - dirDeg) > 1e-4f)
        {
            waveHeight = heightM;
            wavePeriod = periodS;
            waveDirectionDeg = dirDeg;
            commandDirty = true;
        }
    }

    public void SetDrfmParams(float freqKhz, float rangeM, float speedMps)
    {
        if (Mathf.Abs(drfmFreqKhz - freqKhz) > 1e-4f || Mathf.Abs(drfmPhantomRange - rangeM) > 1e-4f || Mathf.Abs(drfmPhantomSpeed - speedMps) > 1e-4f)
        {
            drfmFreqKhz = freqKhz;
            drfmPhantomRange = rangeM;
            drfmPhantomSpeed = speedMps;
            commandDirty = true;
        }
    }

    public void SetControllerMode(string mode)
    {
        if ((mode == "fossen" || mode == "pinn") && controllerMode != mode)
        {
            controllerMode = mode;
            commandDirty = true;
        }
    }

    public void SetSideFansEnabled(bool enabled)
    {
        enableSideFans = enabled;
        if (visualRig != null) visualRig.SetSideFansEnabled(enabled);
        commandDirty = true;
    }

    public void SetPaused(bool paused)
    {
        simPaused = paused;
        commandDirty = true;
    }

    public void RequestReset()
    {
        pendingReset = true;
        commandDirty = true;
        clearTrailOnNextFrame = true;
    }

    public TelemetrySnapshot GetSnapshot()
    {
        lock (telemetryLock)
        {
            bool connected = lastPacketUtcTicks > 0 &&
                (DateTime.UtcNow.Ticks - lastPacketUtcTicks) < TimeSpan.FromSeconds(1.5).Ticks;
            float effTargetX = (pathMode != "waypoint" && rawPathWpCount > 0) ? rawActiveWpNed.x : targetX;
            float effTargetY = (pathMode != "waypoint" && rawPathWpCount > 0) ? rawActiveWpNed.y : targetY;
            float effTargetZ = (pathMode != "waypoint" && rawPathWpCount > 0) ? rawActiveWpNed.z : targetDepthZ;
            float dx = effTargetX - rawNedPosition.x;
            float dy = effTargetY - rawNedPosition.y;
            float tgtHdg = (dx * dx + dy * dy) > 0.04f ? Mathf.Atan2(dy, dx) * Mathf.Rad2Deg : rawDesiredHeadingDeg;

            return new TelemetrySnapshot
            {
                connected = connected,
                paused = simPaused || ((rawEnvelopeFlags & 8) != 0),
                packetRateHz = connected ? rawPacketHz : 0f,
                nedPosition = rawNedPosition,
                targetNedPosition = new Vector3(effTargetX, effTargetY, effTargetZ),
                nedEulerRad = rawNedEulerRad,
                targetHeadingDeg = tgtHdg,
                bodyVelocity = rawBodyVelocity,
                targetVelocity = new Vector3(targetVx, targetVy, targetVz),
                angularVelocityRad = rawAngularVelRad,
                surgeAcceleration = rawSurgeAccel,
                thrustCmd = rawThrustCmd,
                ukfNedPosition = rawUkfNedPos,
                ndoDisturbance = rawNdoDist,
                densityRho = rawDensityRho,
                soundSpeed = rawSoundSpeed,
                spoofDelay = rawSpoofDelay,
                spoofDoppler = rawSpoofDoppler,
                aftRpm = rawAftRpm,
                simTime = rawSimTime,
                finAnglesRad = rawFinAnglesRad,
                sideFanRpm = rawSideFanRpm,
                sideFanRpms = rawSideFanRpms,
                vertFanRpms = rawVertFanRpms,
                vbsVolumeM3 = rawVbsVolM3,
                saturationRatio = rawSaturationRatio,
                envelopeFlags = rawEnvelopeFlags,
                backendStepMs = rawBackendStepMs,
                onnxInferenceMs = rawOnnxMs,
                pinnResidualNorm = rawPinnRes,
                controllerMode = controllerMode,
                guidanceMode = guidanceMode,
                missionState = ((rawEnvelopeFlags >> 8) & 7) switch
                {
                    1 => "PATH_FOLLOWING",
                    2 => "APPROACH",
                    3 => "CAPTURE",
                    4 => "HOLD",
                    5 => "RECOVERY",
                    _ => "IDLE"
                },
                pathMode = pathMode,
                actuatorConfig = (rawEnvelopeFlags & 128) != 0 ? "8fan" : actuatorConfig,
                seabedDepthM = seabedDepthM,
                inspectionMode = inspectionMode || ((rawEnvelopeFlags & 64) != 0),
                verticalSonarMode = verticalSonarMode || ((rawEnvelopeFlags & 2048) != 0),
                waypointClampedSafe = (rawEnvelopeFlags & 4096) != 0,
                seabedContact = (rawEnvelopeFlags & 16) != 0,
                surfaceContact = (rawEnvelopeFlags & 32) != 0,
                desiredHeadingDeg = rawDesiredHeadingDeg,
                crossTrackErrorM = rawCrossTrackM,
                headingErrorDeg = rawHeadingErrDeg,
                pathWaypointIndex = rawPathWpIdx,
                pathWaypointCount = rawPathWpCount,
                activeWaypointNed = new Vector3(effTargetX, effTargetY, effTargetZ),
                unityRawPosition = physicalPosition,
                unityUkfPosition = ukfUnityPosition,
                packetsSent = Interlocked.Read(ref packetsSentCount),
                packetsReceived = Interlocked.Read(ref packetsReceivedCount),
                invalidPackets = Interlocked.Read(ref invalidPacketCount),
                parseErrors = Interlocked.Read(ref parseErrorCount),
                sendErrors = Interlocked.Read(ref sendErrorCount),
                lastPacketAgeSec = lastPacketUtcTicks > 0 ? (float)(DateTime.UtcNow.Ticks - lastPacketUtcTicks) / TimeSpan.TicksPerSecond : -1f,
                lastPacketBytes = lastPacketBytes,
                lastSentBytes = lastSentBytes
            };
        }
    }

    void Update()
    {
        Vector3 targetPos;
        Quaternion targetRot;
        Vector3 ukfPos;
        float rpmSnapshot;
        Vector4 sideRpmsSnapshot;
        Vector4 vertRpmsSnapshot;
        Vector4 finsSnapshot;
        float vbsVolSnapshot;

        if (isReplaying && recordedSamples.Count > 1)
        {
            replayCursor += Time.deltaTime * 20f;
            if (replayCursor >= recordedSamples.Count) replayCursor = 0f;
            RecordedSample sample = recordedSamples[Mathf.FloorToInt(replayCursor)];
            targetPos = NedToUnityPosition(sample.nedPos.x, sample.nedPos.y, sample.nedPos.z);
            targetRot = NedToUnityRotation(sample.nedEulerRad.x, sample.nedEulerRad.y, sample.nedEulerRad.z);
            ukfPos = targetPos;
            rpmSnapshot = sample.aftRpm;
            sideRpmsSnapshot = sample.sideFanRpms;
            vertRpmsSnapshot = Vector4.zero;
            finsSnapshot = sample.finAnglesRad;
            vbsVolSnapshot = sample.vbsVolM3;
            lock (telemetryLock)
            {
                rawNedPosition = sample.nedPos;
                rawNedEulerRad = sample.nedEulerRad;
                rawBodyVelocity = sample.bodyVel;
                rawAngularVelRad = sample.angVelRad;
                rawAftRpm = sample.aftRpm;
                rawSideFanRpms = sample.sideFanRpms;
                rawFinAnglesRad = sample.finAnglesRad;
                rawVbsVolM3 = sample.vbsVolM3;
                rawThrustCmd = sample.thrustCmd;
                rawNdoDist = sample.ndoDist;
                rawSimTime = sample.simTime;
            }
        }
        else
        {
            Vector3 pPrev;
            Quaternion rPrev;
            long tCurrTicks, tPrevTicks;
            lock (telemetryLock)
            {
                targetPos = physicalPosition;
                targetRot = physicalRotation;
                pPrev = prevPhysicalPosition;
                rPrev = prevPhysicalRotation;
                tCurrTicks = lastPacketUtcTicks;
                tPrevTicks = prevPacketUtcTicks;
                ukfPos = ukfUnityPosition;
                rpmSnapshot = rawAftRpm;
                sideRpmsSnapshot = rawSideFanRpms;
                vertRpmsSnapshot = rawVertFanRpms;
                finsSnapshot = rawFinAnglesRad;
                vbsVolSnapshot = rawVbsVolM3;

                if (isRecording && rawSimTime > lastRecordStamp + 0.045f)
                {
                    lastRecordStamp = rawSimTime;
                    if (recordedSamples.Count >= MaxRecordSamples) recordedSamples.RemoveAt(0);
                    recordedSamples.Add(new RecordedSample
                    {
                        simTime = rawSimTime,
                        nedPos = rawNedPosition,
                        nedEulerRad = rawNedEulerRad,
                        bodyVel = rawBodyVelocity,
                        angVelRad = rawAngularVelRad,
                        aftRpm = rawAftRpm,
                        sideFanRpms = rawSideFanRpms,
                        finAnglesRad = rawFinAnglesRad,
                        vbsVolM3 = rawVbsVolM3,
                        thrustCmd = rawThrustCmd,
                        ndoDist = rawNdoDist
                    });
                }
            }

            if (clearTrailOnNextFrame)
            {
                transform.position = targetPos;
                transform.rotation = targetRot;
                positionVelocity = Vector3.zero;
                ClearBreadcrumbs();
                clearTrailOnNextFrame = false;
            }
            else if (useRawPose)
            {
                transform.position = targetPos;
                transform.rotation = targetRot;
            }
            else
            {
                // Timestamp-aware 20Hz->60Hz interval progression eliminates discrete stepping while preserving raw dynamics
                if (tCurrTicks > tPrevTicks && tPrevTicks > 0)
                {
                    float pktInterval = Mathf.Clamp((float)(tCurrTicks - tPrevTicks) / TimeSpan.TicksPerSecond, 0.02f, 0.12f);
                    float elapsed = (float)(DateTime.UtcNow.Ticks - tCurrTicks) / TimeSpan.TicksPerSecond;
                    float alpha = Mathf.Clamp01(elapsed / pktInterval);
                    Vector3 interpPos = Vector3.Lerp(pPrev, targetPos, alpha);
                    Quaternion interpRot = Quaternion.Slerp(rPrev, targetRot, alpha);
                    transform.position = Vector3.Lerp(transform.position, interpPos, 0.55f);
                    transform.rotation = Quaternion.Slerp(transform.rotation, interpRot, 0.55f);
                }
                else
                {
                    transform.position = Vector3.SmoothDamp(transform.position, targetPos, ref positionVelocity, smoothTime);
                    transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, Time.deltaTime * 16f);
                }
            }
        }

        if (isReplaying)
        {
            if (clearTrailOnNextFrame)
            {
                transform.position = targetPos;
                transform.rotation = targetRot;
                ClearBreadcrumbs();
                clearTrailOnNextFrame = false;
            }
            else
            {
                transform.position = targetPos;
                transform.rotation = targetRot;
            }
        }

        if (mainPropeller != null)
        {
            float degPerSec = Mathf.Clamp(rpmSnapshot * 1.2f, -2400f, 2400f);
            mainPropeller.Rotate(Vector3.forward, degPerSec * Time.deltaTime, Space.Self);
        }

        if (visualRig != null)
        {
            visualRig.SetTelemetryActuators(rpmSnapshot, sideRpmsSnapshot, vertRpmsSnapshot, finsSnapshot, vbsVolSnapshot);
        }

        Vector3 unityWaypointPos = (pathMode != "waypoint" && rawPathWpCount > 0)
            ? NedToUnityPosition(rawActiveWpNed.x, rawActiveWpNed.y, rawActiveWpNed.z)
            : NedToUnityPosition(targetX, targetY, targetDepthZ);
        if (commandDirty || Time.unscaledTime >= nextSendTime)
        {
            SendInteractiveData();
            commandDirty = false;
            nextSendTime = Time.unscaledTime + SendIntervalSec;
        }

        if (waypointMarker != null)
        {
            bool showWp = !isReplaying && !inspectionMode && (guidanceMode == "position" || guidanceMode == "attitude")
                          && Vector3.Distance(unityWaypointPos, transform.position) > 0.72f;
            waypointMarker.gameObject.SetActive(showWp);
            waypointMarker.position = unityWaypointPos;
        }

        if (ukfMarker != null)
        {
            bool showUkf = showUkfMarker && !inspectionMode && Vector3.Distance(ukfPos, transform.position) > 0.72f;
            ukfMarker.gameObject.SetActive(showUkf);
            if (showUkf) ukfMarker.position = ukfPos;
        }

        UpdateBreadcrumbsAndTargetArc(targetPos, unityWaypointPos);
    }

    private void UpdateBreadcrumbsAndTargetArc(Vector3 recordedWorldPos, Vector3 unityWaypointPos)
    {
        if (breadcrumbRoot == null || breadcrumbPool == null)
        {
            SetupBreadcrumbPoolAndArc();
        }
        ApplyTrailStyle();
        if (trailStyle == TrailStyle.Hidden || breadcrumbPool == null) return;

        // Place dots strictly at real recorded stern coordinates from the backend pose
        Vector3 tailOrigin = recordedWorldPos - transform.forward * 1.15f;
        if (float.IsInfinity(lastDotPos.x) || Vector3.Distance(tailOrigin, lastDotPos) >= 0.48f)
        {
            Transform dot = breadcrumbPool[breadcrumbHead];
            if (dot != null)
            {
                dot.position = tailOrigin;
                dot.gameObject.SetActive(true);
            }
            lastDotPos = tailOrigin;
            breadcrumbHead = (breadcrumbHead + 1) % MaxBreadcrumbPool;
        }

        int activeCap = Mathf.Clamp(trailLength, 12, MaxBreadcrumbPool);
        float maxScale = trailStyle == TrailStyle.Cinematic ? 0.062f : 0.044f;
        for (int age = 0; age < MaxBreadcrumbPool; age++)
        {
            int idx = (breadcrumbHead - 1 - age + MaxBreadcrumbPool) % MaxBreadcrumbPool;
            Transform dot = breadcrumbPool[idx];
            if (dot == null) continue;
            if (age >= activeCap)
            {
                dot.gameObject.SetActive(false);
                continue;
            }
            if (!dot.gameObject.activeSelf) continue;

            float norm = 1f - (float)age / activeCap;
            float s = Mathf.Lerp(0.015f, maxScale, norm * norm);
            dot.localScale = Vector3.one * s;
            if (breadcrumbMats[idx] != null)
            {
                Color c = trailStyle == TrailStyle.Cinematic
                    ? new Color(0.28f, 0.96f, 1.0f, 0.92f * norm)
                    : new Color(0.16f, 0.85f, 0.95f, 0.72f * norm);
                breadcrumbMats[idx].color = c;
            }
        }

        if (targetArcLine != null)
        {
            bool showArc = guidanceMode == "position";
            Vector3 p0 = transform.position + transform.forward * 1.25f;
            float dist = Vector3.Distance(p0, unityWaypointPos);
            targetArcLine.enabled = showArc && dist > 0.6f;
            if (targetArcLine.enabled)
            {
                Vector3 p1 = p0 + transform.forward * Mathf.Min(dist * 0.45f, 8.0f);
                int count = targetArcLine.positionCount;
                for (int i = 0; i < count; i++)
                {
                    float t = (float)i / (count - 1);
                    float u = 1f - t;
                    targetArcLine.SetPosition(i, (u * u) * p0 + (2f * u * t) * p1 + (t * t) * unityWaypointPos);
                }
            }
        }
    }

    private void ReceiveData()
    {
        IPEndPoint anyIP = new IPEndPoint(IPAddress.Any, 0);
        while (isRunning)
        {
            try
            {
                byte[] data = udpClient.Receive(ref anyIP);
                if (data == null || data.Length < 52)
                {
                    if (data != null && data.Length > 0) Interlocked.Increment(ref invalidPacketCount);
                    continue;
                }
                Interlocked.Increment(ref packetsReceivedCount);
                lastPacketBytes = data.Length;

                float x = BitConverter.ToSingle(data, 0);
                float y = BitConverter.ToSingle(data, 4);
                float z = BitConverter.ToSingle(data, 8);
                float roll = BitConverter.ToSingle(data, 12);
                float pitch = BitConverter.ToSingle(data, 16);
                float yaw = BitConverter.ToSingle(data, 20);
                float u = BitConverter.ToSingle(data, 24);
                float v = BitConverter.ToSingle(data, 28);
                float delay = BitConverter.ToSingle(data, 32);
                float doppler = BitConverter.ToSingle(data, 36);
                float tx = BitConverter.ToSingle(data, 40);
                float ty = BitConverter.ToSingle(data, 44);
                float tz = BitConverter.ToSingle(data, 48);

                float ukfX = x, ukfY = y, ukfZ = z;
                float ndoX = 0f, ndoY = 0f, ndoZ = 0f;
                float rho = 1025f, cSound = 1500f, wVel = 0f, rpm = u * 800f, simT = 0f;
                Vector4 fins = Vector4.zero;
                float sideRpm = 0f, vbsVol = 0f, sat = 0f, stepMs = 0f;
                float pRate = 0f, qRate = 0f, rRate = 0f, onnxMs = 0f, pinnRes = 0f;
                Vector4 sideRpms = Vector4.zero;
                int envFlags = 1;

                if (data.Length >= 96)
                {
                    ukfX = BitConverter.ToSingle(data, 52);
                    ukfY = BitConverter.ToSingle(data, 56);
                    ukfZ = BitConverter.ToSingle(data, 60);
                    ndoX = BitConverter.ToSingle(data, 64);
                    ndoY = BitConverter.ToSingle(data, 68);
                    ndoZ = BitConverter.ToSingle(data, 72);
                    rho = BitConverter.ToSingle(data, 76);
                    cSound = BitConverter.ToSingle(data, 80);
                    wVel = BitConverter.ToSingle(data, 84);
                    rpm = BitConverter.ToSingle(data, 88);
                    simT = BitConverter.ToSingle(data, 92);
                }

                if (data.Length >= 128)
                {
                    fins = new Vector4(
                        BitConverter.ToSingle(data, 96),
                        BitConverter.ToSingle(data, 100),
                        BitConverter.ToSingle(data, 104),
                        BitConverter.ToSingle(data, 108)
                    );
                    sideRpm = BitConverter.ToSingle(data, 112);
                    sideRpms = new Vector4(sideRpm, -sideRpm, sideRpm, -sideRpm);
                    vbsVol = BitConverter.ToSingle(data, 116);
                    sat = BitConverter.ToSingle(data, 120);
                    envFlags = Mathf.RoundToInt(BitConverter.ToSingle(data, 124));
                }

                if (data.Length >= 148)
                {
                    sideRpms = new Vector4(
                        BitConverter.ToSingle(data, 128),
                        BitConverter.ToSingle(data, 132),
                        BitConverter.ToSingle(data, 136),
                        BitConverter.ToSingle(data, 140)
                    );
                    stepMs = BitConverter.ToSingle(data, 144);
                }

                if (data.Length >= 168)
                {
                    pRate = BitConverter.ToSingle(data, 148);
                    qRate = BitConverter.ToSingle(data, 152);
                    rRate = BitConverter.ToSingle(data, 156);
                    onnxMs = BitConverter.ToSingle(data, 160);
                    pinnRes = BitConverter.ToSingle(data, 164);
                }

                lock (telemetryLock)
                {
                    long nowTicks = DateTime.UtcNow.Ticks;
                    bool firstPacket = lastPacketUtcTicks == 0;
                    if (!firstPacket && nowTicks > lastPacketUtcTicks)
                    {
                        float dtWall = (float)(nowTicks - lastPacketUtcTicks) / TimeSpan.TicksPerSecond;
                        float instHz = 1f / Mathf.Max(0.005f, dtWall);
                        rawPacketHz = rawPacketHz > 0.1f ? Mathf.Lerp(rawPacketHz, instHz, 0.25f) : instHz;
                    }

                    if (prevSimTimeForAccel >= 0f && simT > prevSimTimeForAccel + 0.001f)
                    {
                        float dtPacket = simT - prevSimTimeForAccel;
                        float instAcc = (u - prevSurgeU) / dtPacket;
                        rawSurgeAccel = Mathf.Lerp(rawSurgeAccel, instAcc, 0.35f);
                    }
                    prevSurgeU = u;
                    prevSimTimeForAccel = simT;

                    prevPhysicalPosition = physicalPosition;
                    prevPhysicalRotation = physicalRotation;
                    prevPacketUtcTicks = lastPacketUtcTicks;
                    physicalPosition = NedToUnityPosition(x, y, z);
                    bool freshExtQuat = hasExtQuat && (nowTicks - lastExtQuatTicks) < TimeSpan.FromSeconds(0.4).Ticks;
                    physicalRotation = freshExtQuat ? rawExtUnityQuat : NedToUnityRotation(roll, pitch, yaw);
                    ukfUnityPosition = NedToUnityPosition(ukfX, ukfY, ukfZ);

                    rawNedPosition = new Vector3(x, y, z);
                    rawNedEulerRad = new Vector3(roll, pitch, yaw);
                    rawBodyVelocity = new Vector3(u, v, wVel);
                    rawAngularVelRad = new Vector3(pRate, qRate, rRate);
                    rawThrustCmd = new Vector3(tx, ty, tz);
                    rawUkfNedPos = new Vector3(ukfX, ukfY, ukfZ);
                    rawNdoDist = new Vector3(ndoX, ndoY, ndoZ);
                    rawDensityRho = rho;
                    rawSoundSpeed = cSound;
                    rawSpoofDelay = delay;
                    rawSpoofDoppler = doppler;
                    rawAftRpm = rpm;
                    rawSimTime = simT;
                    rawFinAnglesRad = fins;
                    rawSideFanRpm = sideRpm;
                    rawSideFanRpms = sideRpms;
                    rawVbsVolM3 = vbsVol;
                    rawSaturationRatio = sat;
                    rawEnvelopeFlags = envFlags;
                    rawBackendStepMs = stepMs;
                    rawOnnxMs = onnxMs;
                    rawPinnRes = pinnRes;
                    lastPacketUtcTicks = nowTicks;
                    if (firstPacket) clearTrailOnNextFrame = true;
                }
            }
            catch (SocketException ex) when (ex.SocketErrorCode == SocketError.TimedOut || ex.SocketErrorCode == SocketError.ConnectionReset) { }
            catch (ObjectDisposedException) { break; }
            catch (Exception)
            {
                if (!isRunning) break;
                Interlocked.Increment(ref parseErrorCount);
            }
        }
    }

    private void ReceiveExtData()
    {
        IPEndPoint anyIP = new IPEndPoint(IPAddress.Any, 0);
        while (isRunning)
        {
            try
            {
                byte[] data = udpExtClient.Receive(ref anyIP);
                if (data == null || data.Length < 56) continue;
                Vector4 vRpms = new Vector4(
                    BitConverter.ToSingle(data, 0),
                    BitConverter.ToSingle(data, 4),
                    BitConverter.ToSingle(data, 8),
                    BitConverter.ToSingle(data, 12)
                );
                float dHdg = BitConverter.ToSingle(data, 16);
                float cte = BitConverter.ToSingle(data, 20);
                float hErr = BitConverter.ToSingle(data, 24);
                float sbDepth = BitConverter.ToSingle(data, 28);
                int pModeId = Mathf.RoundToInt(BitConverter.ToSingle(data, 32));
                int wpIdx = Mathf.RoundToInt(BitConverter.ToSingle(data, 36));
                int wpCount = Mathf.RoundToInt(BitConverter.ToSingle(data, 40));
                Vector3 wpNed = new Vector3(
                    BitConverter.ToSingle(data, 44),
                    BitConverter.ToSingle(data, 48),
                    BitConverter.ToSingle(data, 52)
                );
                bool hasQ = data.Length >= 72;
                Quaternion qUnity = Quaternion.identity;
                if (hasQ)
                {
                    qUnity = NedQuatToUnityRotation(
                        BitConverter.ToSingle(data, 56),
                        BitConverter.ToSingle(data, 60),
                        BitConverter.ToSingle(data, 64),
                        BitConverter.ToSingle(data, 68)
                    );
                }
                lock (telemetryLock)
                {
                    rawVertFanRpms = vRpms;
                    rawDesiredHeadingDeg = dHdg;
                    rawCrossTrackM = cte;
                    rawHeadingErrDeg = hErr;
                    rawExtSeabedDepthM = sbDepth;
                    rawPathModeId = pModeId;
                    rawPathWpIdx = wpIdx;
                    rawPathWpCount = wpCount;
                    rawActiveWpNed = wpNed;
                    if (hasQ)
                    {
                        hasExtQuat = true;
                        rawExtUnityQuat = qUnity;
                        lastExtQuatTicks = DateTime.UtcNow.Ticks;
                    }
                }
            }
            catch (SocketException ex) when (ex.SocketErrorCode == SocketError.TimedOut || ex.SocketErrorCode == SocketError.ConnectionReset) { }
            catch (ObjectDisposedException) { break; }
            catch (Exception)
            {
                if (!isRunning) break;
            }
        }
    }

    private void SendInteractiveData()
    {
        if (udpClient == null || pythonEndpoint == null) return;

        string resetStr = pendingReset ? "true" : "false";
        string sideFansStr = enableSideFans ? "true" : "false";
        string pausedStr = simPaused ? "true" : "false";
        string inspStr = inspectionMode ? "true" : "false";
        string vertStr = verticalSonarMode ? "true" : "false";
        string initZField = pendingInitZ > 0f
            ? FormattableString.Invariant($", \"init_z\": {pendingInitZ}")
            : "";
        pendingReset = false;
        pendingInitZ = -1f;

        string jsonPayload = FormattableString.Invariant(
            $"{{\"guidance_mode\": \"{guidanceMode}\", \"path_mode\": \"{pathMode}\", \"actuator_config\": \"{actuatorConfig}\", \"terrain_mode\": \"{terrainMode}\", \"vertical_sonar_mode\": {vertStr}, \"seabed_depth_m\": {seabedDepthM}, \"inspection_mode\": {inspStr}, \"target_x\": {targetX}, \"target_y\": {targetY}, \"target_z\": {targetDepthZ}, \"target_vx\": {targetVx}, \"target_vy\": {targetVy}, \"target_vz\": {targetVz}, \"target_roll_deg\": {targetRollDeg}, \"target_pitch_deg\": {targetPitchDeg}, \"target_yaw_deg\": {targetYawDeg}, \"manual_surge\": {manualSurge}, \"manual_sway\": {manualSway}, \"manual_heave\": {manualHeave}, \"manual_roll\": {manualRoll}, \"manual_pitch\": {manualPitch}, \"manual_yaw\": {manualYaw}, \"current_vx\": {currentVx}, \"current_vy\": {currentVy}, \"dist_force_x\": {distForceX}, \"dist_force_y\": {distForceY}, \"temperature\": {waterTemperature}, \"salinity\": {waterSalinity}, \"wave_height\": {waveHeight}, \"wave_period\": {wavePeriod}, \"wave_direction_deg\": {waveDirectionDeg}, \"drfm_freq_hz\": {drfmFreqKhz * 1000f}, \"drfm_dist_m\": {drfmPhantomRange}, \"drfm_vel_mps\": {drfmPhantomSpeed}, \"controller_mode\": \"{controllerMode}\", \"enable_side_fans\": {sideFansStr}, \"paused\": {pausedStr}, \"reset_sim\": {resetStr}{initZField}}}"
        );
        byte[] payloadBytes = Encoding.UTF8.GetBytes(jsonPayload);
        try
        {
            udpClient.Send(payloadBytes, payloadBytes.Length, pythonEndpoint);
            Interlocked.Increment(ref packetsSentCount);
            lastSentBytes = payloadBytes.Length;
        }
        catch (SocketException) { Interlocked.Increment(ref sendErrorCount); }
        catch (ObjectDisposedException) { }
    }

    void OnDestroy()
    {
        ShutdownNetwork();
        if (breadcrumbRoot != null)
        {
            Destroy(breadcrumbRoot.gameObject);
            breadcrumbRoot = null;
        }
    }

    void OnDisable() => ShutdownNetwork();
    void OnApplicationQuit() => ShutdownNetwork();

    private void ShutdownNetwork()
    {
        isRunning = false;
        if (udpClient != null)
        {
            try { udpClient.Close(); } catch (Exception) { }
            udpClient = null;
        }
        if (udpExtClient != null)
        {
            try { udpExtClient.Close(); } catch (Exception) { }
            udpExtClient = null;
        }
        if (receiveThread != null && receiveThread.IsAlive)
        {
            receiveThread.Join(500);
            receiveThread = null;
        }
        if (extReceiveThread != null && extReceiveThread.IsAlive)
        {
            extReceiveThread.Join(500);
            extReceiveThread = null;
        }
    }
}
