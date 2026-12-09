using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

/// <summary>
/// V4.2 Apple-Inspired Dark Frosted Glassmorphism UI Toolkit Dashboard controller managing:
/// - 4 Guidance modes (Pos XYZ, Vel UVW, Orient RPY, Manual 6-DOF) + Patrol / Survey / Waypoint suite
/// - 8-Fan / 4-Fan propulsion selector & gimbal-lock-free Vertical Sonar-Up (+90 deg) mode
/// - Bi-directional Slider <-> FloatField direct numeric entry (without keyboard-hijack)
/// - Polar + Cartesian Ocean Current controls, Waves & CTD properties
/// - 4 Persistent Environment Scenes (Open Ocean, Shallow Sea, Deep Abyss, Inspect Lab)
/// - 6-Zone CAD Hardware Component Inspector, 3D Engineering Vectors, F1 Presentation Mode
/// - Synchronized Reset (clears active path mode -> Waypoint), Live Replay (60s), and 3 Painter2D graphs
/// </summary>
public class AUVDashboardController : MonoBehaviour
{
    public PanelRenderer panelRenderer;
    public AUV_Telemetry_Client telemetryClient;
    public CameraOrbit cameraOrbit;
    public AUVVisualRig visualRig;
    public AUVManualInputController manualInputController;

    public VisualElement Root { get; private set; }
    public bool IsTextInputFocused { get; private set; }

    private int boundVersion = -1;
    private bool drawerVisible = true;
    private bool showcaseMode = false;
    private int activeTabIdx = 0;
    private int qualityTier = 0; // 0=Low (HP EliteBook default), 1=Med, 2=High
    private bool syncingCurrentPolar = false;
    private bool suppressInputPush = false;
    private string currentPathMode = "waypoint";
    private string currentActuatorCfg = "8fan";
    private bool bowLightOn = true;
    private bool intLightOn = true;
    private bool underLightOn = true;
    private bool searchLightOn = false;
    private float lightIntensityScale = 1.0f;
    private AUVVisualRig.VisualVariant currentVariant = AUVVisualRig.VisualVariant.EnhancedRestored;

    private Label lblStatus, lblEnvelope, lblRate, lblInputDevice, lblZoneDesc, valSonarTelem;
    private Button btnPause, btnFossen, btnPinn, btnSideFans, btnRecord, btnReplay, btnUiMode, btnPresMode, btnReset, btnToggleDrawer;
    private VisualElement controlDrawer, telemetryCard;
    private VisualElement vjoyLeftPad, vjoyLeftThumb, vjoyRightPad, vjoyRightThumb, sonarScope;
    private Vector2 vjoyLeftNorm = Vector2.zero;
    private Vector2 vjoyRightNorm = Vector2.zero;

    private readonly Button[] tabButtons = new Button[4];
    private readonly VisualElement[] tabPanes = new VisualElement[4];

    private Button btnGuidPos, btnGuidVel, btnGuidAtt, btnGuidMan;
    private Button btnPathWp, btnPathPatrol, btnPathSurvey, btnActCfg, btnVertSonar;
    private Button btnRstPose, btnRstSurface, btnRstAtt, btnRstStop;
    private Button btnLightBow, btnLightInt, btnLightUnder, btnLightSearch;
    private Button btnLpresetStealth, btnLpresetExplore, btnLpresetInspect;
    private Slider sldLightInt;
    private Label valLightInt;
    private VisualElement panePosSliders, paneVelSliders, paneAttSliders, paneManualSliders;

    private Slider sldTargetX, sldTargetY, sldTargetZ, sldVelX, sldVelY, sldVelZ;
    private Slider sldAttRoll, sldAttPitch, sldAttYaw;
    private Slider sldManSurge, sldManSway, sldManHeave, sldManRoll, sldManPitch, sldManYaw;
    private Slider sldCurrSpd, sldCurrDir, sldCurrVx, sldCurrVy, sldWaveH, sldWaveT, sldWaveDir;
    private Slider sldDistFx, sldDistFy, sldTemp, sldSal;
    private Slider sldDrfmFreq, sldDrfmRange, sldDrfmVel, sldTrailLen;

    private FloatField numTargetX, numTargetY, numTargetZ, numVelX, numVelY, numVelZ;
    private FloatField numAttRoll, numAttPitch, numAttYaw;

    private Label valManSurge, valManSway, valManHeave, valManYaw, valManPitch, valManRoll;
    private Label valCurrPolar, valCurrVx, valWaveH, valWaveDir, valDistFx, valTemp;
    private Label valDrfmFreq, valDrfmRange, valDrfmVel, valTrailLen;

    private Button btnAttLevel, btnAttZero;
    private Button btnManFwd, btnManRev, btnManPort, btnManStbd, btnManYawL, btnManYawR, btnManUp, btnManDown, btnManZero;
    private Button btnWpHover, btnWpPatrol, btnWpShallow;
    private Button btnEnvCalm, btnEnvSwell, btnEnvStorm;
    private Button btnCamOrbit, btnCamChase, btnCamSide, btnCamTop, btnCamRear, btnCamUnder, btnCamCutaway, btnCamBow, btnCamFocus, btnCamReset;
    private Button btnTrailStyle, btnClearTrail, btnToggleBubbles, btnToggleVectors;
    private Button btnToggleVariant, btnToggleDvl, btnToggleUkf, btnToggleRaw, btnQualityTier;
    private Button btnSceneOcean, btnSceneCoastal, btnSceneDeep, btnSceneInspect;
    private Button btnZoneClr;
    private readonly Button[] btnZones = new Button[6];

    private Label tPos, tReq, tVel, tAtt, tRpm, tFans4, tThrust, tNdo, tRho, tModel;

    private VisualElement chartDepth, chartThrust, chartError;
    private const int HistoryCapacity = 90;
    private readonly float[] histDepth = new float[HistoryCapacity];
    private readonly float[] histTargetDepth = new float[HistoryCapacity];
    private readonly float[] histThrustMag = new float[HistoryCapacity];
    private readonly float[] histNdoMag = new float[HistoryCapacity];
    private readonly float[] histPosErr = new float[HistoryCapacity];
    private readonly float[] histUkfErr = new float[HistoryCapacity];
    private int histCount = 0;
    private int histHead = 0;
    private float nextChartSampleTime = 0f;

    private bool savedUrpDefaults;
    private float savedRenderScale = 1.0f;
    private float savedShadowDistance = 45f;
    private int savedShadowCascades = 2;
    private int savedMsaaSamples = 1;

    void Awake()
    {
        if (SimulationSessionManager.IsDuplicateSceneObject(gameObject))
        {
            gameObject.SetActive(false);
            Destroy(gameObject);
            return;
        }
        if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp)
        {
            savedUrpDefaults = true;
            savedRenderScale = urp.renderScale;
            savedShadowDistance = urp.shadowDistance;
            savedShadowCascades = urp.shadowCascadeCount;
            savedMsaaSamples = urp.msaaSampleCount;
        }
    }

    void OnDestroy()
    {
        if (savedUrpDefaults && GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp)
        {
            urp.renderScale = savedRenderScale;
            urp.shadowDistance = savedShadowDistance;
            urp.shadowCascadeCount = savedShadowCascades;
            urp.msaaSampleCount = savedMsaaSamples;
        }
    }

    void OnEnable()
    {
        if (panelRenderer == null) panelRenderer = GetComponent<PanelRenderer>();
        if (panelRenderer != null) panelRenderer.RegisterUIReloadCallback(OnUIReload);
    }

    void OnDisable()
    {
        IsTextInputFocused = false;
        if (panelRenderer != null) panelRenderer.UnregisterUIReloadCallback(OnUIReload);
        boundVersion = -1;
    }

    private void ResolveRuntimeRefs()
    {
        if (telemetryClient == null) telemetryClient = FindAnyObjectByType<AUV_Telemetry_Client>();
        if (cameraOrbit == null) cameraOrbit = FindAnyObjectByType<CameraOrbit>();
        if (visualRig == null) visualRig = FindAnyObjectByType<AUVVisualRig>();
        if (manualInputController == null) manualInputController = FindAnyObjectByType<AUVManualInputController>();
    }

    private void OnUIReload(PanelRenderer pr, VisualElement rootElement, int version)
    {
        if (rootElement == null || version == boundVersion) return;
        boundVersion = version;
        Root = rootElement;
        ResolveRuntimeRefs();
        BindElements(rootElement);
        ApplyQualityTier(qualityTier);
        PushInputsToClient();
    }

    private void BindElements(VisualElement root)
    {
        lblStatus = root.Q<Label>("lbl-status");
        lblEnvelope = root.Q<Label>("lbl-envelope");
        lblRate = root.Q<Label>("lbl-rate");
        lblInputDevice = root.Q<Label>("lbl-input-device");
        lblZoneDesc = root.Q<Label>("lbl-zone-desc");

        btnPause = root.Q<Button>("btn-pause");
        btnFossen = root.Q<Button>("btn-mode-fossen");
        btnPinn = root.Q<Button>("btn-mode-pinn");
        btnSideFans = root.Q<Button>("btn-toggle-sidefans");
        btnRecord = root.Q<Button>("btn-record");
        btnReplay = root.Q<Button>("btn-replay");
        btnUiMode = root.Q<Button>("btn-ui-mode");
        btnPresMode = root.Q<Button>("btn-pres-mode");
        btnReset = root.Q<Button>("btn-reset");
        btnToggleDrawer = root.Q<Button>("btn-toggle-drawer");
        controlDrawer = root.Q<VisualElement>("control-drawer");
        telemetryCard = root.Q<VisualElement>("telemetry-card");

        vjoyLeftPad = root.Q<VisualElement>("vjoy-left-pad");
        vjoyLeftThumb = root.Q<VisualElement>("vjoy-left-thumb");
        vjoyRightPad = root.Q<VisualElement>("vjoy-right-pad");
        vjoyRightThumb = root.Q<VisualElement>("vjoy-right-thumb");
        sonarScope = root.Q<VisualElement>("sonar-scope");
        valSonarTelem = root.Q<Label>("val-sonar-telem");

        tabButtons[0] = root.Q<Button>("tab-btn-guidance");
        tabButtons[1] = root.Q<Button>("tab-btn-ocean");
        tabButtons[2] = root.Q<Button>("tab-btn-acoustics");
        tabButtons[3] = root.Q<Button>("tab-btn-view");
        tabPanes[0] = root.Q<VisualElement>("tab-pane-guidance");
        tabPanes[1] = root.Q<VisualElement>("tab-pane-ocean");
        tabPanes[2] = root.Q<VisualElement>("tab-pane-acoustics");
        tabPanes[3] = root.Q<VisualElement>("tab-pane-view");
        for (int ti = 0; ti < 4; ti++)
        {
            int captured = ti;
            if (tabButtons[ti] != null) tabButtons[ti].clicked += () => SelectTab(captured);
        }

        btnGuidPos = root.Q<Button>("btn-guid-pos");
        btnGuidVel = root.Q<Button>("btn-guid-vel");
        btnGuidAtt = root.Q<Button>("btn-guid-att");
        btnGuidMan = root.Q<Button>("btn-guid-man");
        btnPathWp = root.Q<Button>("btn-path-wp");
        btnPathPatrol = root.Q<Button>("btn-path-patrol");
        btnPathSurvey = root.Q<Button>("btn-path-survey");
        btnActCfg = root.Q<Button>("btn-act-cfg");
        btnVertSonar = root.Q<Button>("btn-vert-sonar");
        btnRstPose = root.Q<Button>("btn-rst-pose");
        btnRstSurface = root.Q<Button>("btn-rst-surface");
        btnRstAtt = root.Q<Button>("btn-rst-att");
        btnRstStop = root.Q<Button>("btn-rst-stop");
        btnLightBow = root.Q<Button>("btn-light-bow");
        btnLightInt = root.Q<Button>("btn-light-int");
        btnLightUnder = root.Q<Button>("btn-light-under");
        btnLightSearch = root.Q<Button>("btn-light-search");
        btnLpresetStealth = root.Q<Button>("btn-lpreset-stealth");
        btnLpresetExplore = root.Q<Button>("btn-lpreset-explore");
        btnLpresetInspect = root.Q<Button>("btn-lpreset-inspect");
        sldLightInt = root.Q<Slider>("sld-light-int");
        valLightInt = root.Q<Label>("val-light-int");
        panePosSliders = root.Q<VisualElement>("pane-pos-sliders");
        paneVelSliders = root.Q<VisualElement>("pane-vel-sliders");
        paneAttSliders = root.Q<VisualElement>("pane-att-sliders");
        paneManualSliders = root.Q<VisualElement>("pane-manual-sliders");

        sldTargetX = root.Q<Slider>("sld-target-x");
        sldTargetY = root.Q<Slider>("sld-target-y");
        sldTargetZ = root.Q<Slider>("sld-target-z");
        numTargetX = root.Q<FloatField>("num-target-x");
        numTargetY = root.Q<FloatField>("num-target-y");
        numTargetZ = root.Q<FloatField>("num-target-z");

        sldVelX = root.Q<Slider>("sld-vel-x");
        sldVelY = root.Q<Slider>("sld-vel-y");
        sldVelZ = root.Q<Slider>("sld-vel-z");
        numVelX = root.Q<FloatField>("num-vel-x");
        numVelY = root.Q<FloatField>("num-vel-y");
        numVelZ = root.Q<FloatField>("num-vel-z");

        sldAttRoll = root.Q<Slider>("sld-att-roll");
        sldAttPitch = root.Q<Slider>("sld-att-pitch");
        sldAttYaw = root.Q<Slider>("sld-att-yaw");
        numAttRoll = root.Q<FloatField>("num-att-roll");
        numAttPitch = root.Q<FloatField>("num-att-pitch");
        numAttYaw = root.Q<FloatField>("num-att-yaw");
        btnAttLevel = root.Q<Button>("btn-att-level");
        btnAttZero = root.Q<Button>("btn-att-zero");

        sldManSurge = root.Q<Slider>("sld-man-surge");
        sldManSway = root.Q<Slider>("sld-man-sway");
        sldManHeave = root.Q<Slider>("sld-man-heave");
        sldManYaw = root.Q<Slider>("sld-man-yaw");
        sldManPitch = root.Q<Slider>("sld-man-pitch");
        sldManRoll = root.Q<Slider>("sld-man-roll");
        valManSurge = root.Q<Label>("val-man-surge");
        valManSway = root.Q<Label>("val-man-sway");
        valManHeave = root.Q<Label>("val-man-heave");
        valManYaw = root.Q<Label>("val-man-yaw");
        valManPitch = root.Q<Label>("val-man-pitch");
        valManRoll = root.Q<Label>("val-man-roll");

        btnManFwd = root.Q<Button>("btn-man-fwd");
        btnManRev = root.Q<Button>("btn-man-rev");
        btnManPort = root.Q<Button>("btn-man-port");
        btnManStbd = root.Q<Button>("btn-man-stbd");
        btnManYawL = root.Q<Button>("btn-man-yawl");
        btnManYawR = root.Q<Button>("btn-man-yawr");
        btnManUp = root.Q<Button>("btn-man-up");
        btnManDown = root.Q<Button>("btn-man-down");
        btnManZero = root.Q<Button>("btn-man-zero");

        sldCurrSpd = root.Q<Slider>("sld-curr-spd");
        sldCurrDir = root.Q<Slider>("sld-curr-dir");
        sldCurrVx = root.Q<Slider>("sld-curr-vx");
        sldCurrVy = root.Q<Slider>("sld-curr-vy");
        sldWaveH = root.Q<Slider>("sld-wave-h");
        sldWaveT = root.Q<Slider>("sld-wave-t");
        sldWaveDir = root.Q<Slider>("sld-wave-dir");
        sldDistFx = root.Q<Slider>("sld-dist-fx");
        sldDistFy = root.Q<Slider>("sld-dist-fy");
        sldTemp = root.Q<Slider>("sld-temp");
        sldSal = root.Q<Slider>("sld-sal");
        sldDrfmFreq = root.Q<Slider>("sld-drfm-freq");
        sldDrfmRange = root.Q<Slider>("sld-drfm-range");
        sldDrfmVel = root.Q<Slider>("sld-drfm-vel");
        sldTrailLen = root.Q<Slider>("sld-trail-len");

        valCurrPolar = root.Q<Label>("val-curr-polar");
        valCurrVx = root.Q<Label>("val-curr-vx");
        valWaveH = root.Q<Label>("val-wave-h");
        valWaveDir = root.Q<Label>("val-wave-dir");
        valDistFx = root.Q<Label>("val-dist-fx");
        valTemp = root.Q<Label>("val-temp");
        valDrfmFreq = root.Q<Label>("val-drfm-freq");
        valDrfmRange = root.Q<Label>("val-drfm-range");
        valDrfmVel = root.Q<Label>("val-drfm-vel");
        valTrailLen = root.Q<Label>("val-trail-len");

        btnWpHover = root.Q<Button>("btn-wp-hover");
        btnWpPatrol = root.Q<Button>("btn-wp-patrol");
        btnWpShallow = root.Q<Button>("btn-wp-shallow");
        btnEnvCalm = root.Q<Button>("btn-env-calm");
        btnEnvSwell = root.Q<Button>("btn-env-swell");
        btnEnvStorm = root.Q<Button>("btn-env-storm");

        btnCamOrbit = root.Q<Button>("btn-cam-orbit");
        btnCamChase = root.Q<Button>("btn-cam-chase");
        btnCamSide = root.Q<Button>("btn-cam-side");
        btnCamTop = root.Q<Button>("btn-cam-top");
        btnCamRear = root.Q<Button>("btn-cam-rear");
        btnCamUnder = root.Q<Button>("btn-cam-under");
        btnCamCutaway = root.Q<Button>("btn-cam-cutaway");
        btnCamBow = root.Q<Button>("btn-cam-bow");
        btnCamFocus = root.Q<Button>("btn-cam-focus");
        btnCamReset = root.Q<Button>("btn-cam-reset");

        btnTrailStyle = root.Q<Button>("btn-trail-style");
        btnClearTrail = root.Q<Button>("btn-clear-trail");
        btnToggleBubbles = root.Q<Button>("btn-toggle-bubbles");
        btnToggleVectors = root.Q<Button>("btn-toggle-vectors");
        btnToggleVariant = root.Q<Button>("btn-toggle-variant");
        btnToggleDvl = root.Q<Button>("btn-toggle-dvl");
        btnToggleUkf = root.Q<Button>("btn-toggle-ukf");
        btnToggleRaw = root.Q<Button>("btn-toggle-raw");
        btnQualityTier = root.Q<Button>("btn-quality-tier");

        btnSceneOcean = root.Q<Button>("btn-scene-ocean");
        btnSceneCoastal = root.Q<Button>("btn-scene-coastal");
        btnSceneDeep = root.Q<Button>("btn-scene-deep");
        btnSceneInspect = root.Q<Button>("btn-scene-inspect");

        btnZoneClr = root.Q<Button>("btn-zone-clr");
        for (int zi = 0; zi < 6; zi++)
        {
            int captured = zi;
            btnZones[zi] = root.Q<Button>($"btn-zone-{zi}");
            if (btnZones[zi] != null) btnZones[zi].clicked += () => SelectInspectZone(captured);
        }
        if (btnZoneClr != null) btnZoneClr.clicked += () => SelectInspectZone(-1);

        tPos = root.Q<Label>("t-pos");
        tReq = root.Q<Label>("t-req");
        tVel = root.Q<Label>("t-vel");
        tAtt = root.Q<Label>("t-att");
        tRpm = root.Q<Label>("t-rpm");
        tFans4 = root.Q<Label>("t-fans4");
        tThrust = root.Q<Label>("t-thrust");
        tNdo = root.Q<Label>("t-ndo");
        tRho = root.Q<Label>("t-rho");
        tModel = root.Q<Label>("t-model");

        chartDepth = root.Q<VisualElement>("chart-depth");
        chartThrust = root.Q<VisualElement>("chart-thrust");
        chartError = root.Q<VisualElement>("chart-error");
        if (chartDepth != null) chartDepth.generateVisualContent += DrawDepthChart;
        if (chartThrust != null) chartThrust.generateVisualContent += DrawThrustChart;
        if (chartError != null) chartError.generateVisualContent += DrawErrorChart;
        if (sonarScope != null) sonarScope.generateVisualContent += DrawSonarScope;

        BindVirtualJoystick(vjoyLeftPad, vjoyLeftThumb, isLeft: true);
        BindVirtualJoystick(vjoyRightPad, vjoyRightThumb, isLeft: false);

        BindSliderAndField(sldTargetX, numTargetX);
        BindSliderAndField(sldTargetY, numTargetY);
        BindSliderAndField(sldTargetZ, numTargetZ);
        BindSliderAndField(sldVelX, numVelX);
        BindSliderAndField(sldVelY, numVelY);
        BindSliderAndField(sldVelZ, numVelZ);
        BindSliderAndField(sldAttRoll, numAttRoll);
        BindSliderAndField(sldAttPitch, numAttPitch);
        BindSliderAndField(sldAttYaw, numAttYaw);

        RegisterSlider(sldManSurge, _ => PushManualSliders());
        RegisterSlider(sldManSway, _ => PushManualSliders());
        RegisterSlider(sldManHeave, _ => PushManualSliders());
        RegisterSlider(sldManRoll, _ => PushManualSliders());
        RegisterSlider(sldManPitch, _ => PushManualSliders());
        RegisterSlider(sldManYaw, _ => PushManualSliders());

        RegisterSlider(sldCurrSpd, _ => UpdateCartesianFromPolar());
        RegisterSlider(sldCurrDir, _ => UpdateCartesianFromPolar());
        RegisterSlider(sldCurrVx, _ => UpdatePolarFromCartesian());
        RegisterSlider(sldCurrVy, _ => UpdatePolarFromCartesian());

        RegisterSlider(sldWaveH, _ => PushInputsToClient());
        RegisterSlider(sldWaveT, _ => PushInputsToClient());
        RegisterSlider(sldWaveDir, _ => PushInputsToClient());
        RegisterSlider(sldDistFx, _ => PushInputsToClient());
        RegisterSlider(sldDistFy, _ => PushInputsToClient());
        RegisterSlider(sldTemp, _ => PushInputsToClient());
        RegisterSlider(sldSal, _ => PushInputsToClient());
        RegisterSlider(sldDrfmFreq, _ => PushInputsToClient());
        RegisterSlider(sldDrfmRange, _ => PushInputsToClient());
        RegisterSlider(sldDrfmVel, _ => PushInputsToClient());
        RegisterSlider(sldTrailLen, v =>
        {
            int len = Mathf.RoundToInt(v);
            if (valTrailLen != null) valTrailLen.text = $"{len} dots";
            if (telemetryClient != null) telemetryClient.SetTrailLength(len);
        });

        if (btnPause != null) btnPause.clicked += TogglePause;
        if (btnFossen != null) btnFossen.clicked += () => SetControllerMode("fossen");
        if (btnPinn != null) btnPinn.clicked += () => SetControllerMode("pinn");
        if (btnSideFans != null) btnSideFans.clicked += ToggleSideFans;
        if (btnRecord != null) btnRecord.clicked += ToggleRecord;
        if (btnReplay != null) btnReplay.clicked += ToggleReplay;
        if (btnUiMode != null) btnUiMode.clicked += ToggleUiShowcaseMode;
        if (btnPresMode != null) btnPresMode.clicked += () => { if (SimulationSessionManager.Instance != null) SimulationSessionManager.Instance.TogglePresentationMode(); };
        if (btnReset != null) btnReset.clicked += ResetSimulation;
        if (btnToggleDrawer != null) btnToggleDrawer.clicked += ToggleDrawer;

        if (btnGuidPos != null) btnGuidPos.clicked += () => SetGuidanceMode("position");
        if (btnGuidVel != null) btnGuidVel.clicked += () => SetGuidanceMode("velocity");
        if (btnGuidAtt != null) btnGuidAtt.clicked += () => SetGuidanceMode("attitude");
        if (btnGuidMan != null) btnGuidMan.clicked += () => SetGuidanceMode("manual");

        if (btnPathWp != null) btnPathWp.clicked += () => SetPathMode("waypoint");
        if (btnPathPatrol != null) btnPathPatrol.clicked += () => SetPathMode("patrol");
        if (btnPathSurvey != null) btnPathSurvey.clicked += () => SetPathMode("survey");
        if (btnActCfg != null) btnActCfg.clicked += ToggleActuatorConfig;
        if (btnVertSonar != null) btnVertSonar.clicked += ToggleVerticalSonarMode;

        if (btnRstPose != null) btnRstPose.clicked += ResetSimulation;
        if (btnRstSurface != null) btnRstSurface.clicked += () => SetWaypointPreset(sldTargetX != null ? sldTargetX.value : 0f, sldTargetY != null ? sldTargetY.value : 0f, 0.0f);
        if (btnRstAtt != null) btnRstAtt.clicked += () => SetAttitudePreset(0f, 0f, 0f);
        if (btnRstStop != null) btnRstStop.clicked += () => { ZeroManualAxes(); if (sldVelX != null) sldVelX.value = 0f; if (sldVelY != null) sldVelY.value = 0f; if (sldVelZ != null) sldVelZ.value = 0f; };

        if (btnLightBow != null) btnLightBow.clicked += () => ToggleLightSwitch(0);
        if (btnLightInt != null) btnLightInt.clicked += () => ToggleLightSwitch(1);
        if (btnLightUnder != null) btnLightUnder.clicked += () => ToggleLightSwitch(2);
        if (btnLightSearch != null) btnLightSearch.clicked += () => ToggleLightSwitch(3);
        if (btnLpresetStealth != null) btnLpresetStealth.clicked += () => ApplyLightingPreset(false, false, false, false, 0.3f);
        if (btnLpresetExplore != null) btnLpresetExplore.clicked += () => ApplyLightingPreset(true, true, true, true, 1.15f);
        if (btnLpresetInspect != null) btnLpresetInspect.clicked += () => ApplyLightingPreset(false, true, false, false, 1.35f);
        RegisterSlider(sldLightInt, v =>
        {
            lightIntensityScale = Mathf.Clamp(v, 0.2f, 2.0f);
            if (valLightInt != null) valLightInt.text = $"{lightIntensityScale:F2} x";
            if (visualRig != null) visualRig.SetLightingToggles(bowLightOn, intLightOn, underLightOn, searchLightOn, lightIntensityScale);
        });

        if (btnAttLevel != null) btnAttLevel.clicked += () => SetAttitudePreset(0f, 0f, sldAttYaw != null ? sldAttYaw.value : 0f);
        if (btnAttZero != null) btnAttZero.clicked += () => SetAttitudePreset(0f, 0f, 0f);

        if (btnManFwd != null) btnManFwd.clicked += () => StepManualAxis(sldManSurge, 0.35f);
        if (btnManRev != null) btnManRev.clicked += () => StepManualAxis(sldManSurge, -0.35f);
        if (btnManPort != null) btnManPort.clicked += () => StepManualAxis(sldManSway, -0.45f);
        if (btnManStbd != null) btnManStbd.clicked += () => StepManualAxis(sldManSway, 0.45f);
        if (btnManYawL != null) btnManYawL.clicked += () => StepManualAxis(sldManYaw, -0.40f);
        if (btnManYawR != null) btnManYawR.clicked += () => StepManualAxis(sldManYaw, 0.40f);
        if (btnManUp != null) btnManUp.clicked += () => StepManualAxis(sldManHeave, -0.45f);
        if (btnManDown != null) btnManDown.clicked += () => StepManualAxis(sldManHeave, 0.45f);
        if (btnManZero != null) btnManZero.clicked += ZeroManualAxes;

        if (btnWpHover != null) btnWpHover.clicked += () => SetWaypointPreset(0f, 0f, sldTargetZ != null && sldTargetZ.highValue < 15f ? 4.5f : 50f);
        if (btnWpPatrol != null) btnWpPatrol.clicked += () => SetWaypointPreset(14f, -8f, sldTargetZ != null && sldTargetZ.highValue < 15f ? 5.2f : 42f);
        if (btnWpShallow != null) btnWpShallow.clicked += () => SetWaypointPreset(6f, 4f, sldTargetZ != null && sldTargetZ.highValue < 15f ? 4.2f : 12f);

        if (btnEnvCalm != null) btnEnvCalm.clicked += () => ApplyEnvironmentPreset(0.05f, 0.0f, 0.25f, 8.0f, 30f);
        if (btnEnvSwell != null) btnEnvSwell.clicked += () => ApplyEnvironmentPreset(0.45f, -0.30f, 1.4f, 6.2f, 55f);
        if (btnEnvStorm != null) btnEnvStorm.clicked += () => ApplyEnvironmentPreset(-1.05f, 0.70f, 3.0f, 5.0f, 120f);

        if (btnCamOrbit != null) btnCamOrbit.clicked += () => SetCameraPreset(CameraOrbit.CameraPreset.FreeOrbit);
        if (btnCamChase != null) btnCamChase.clicked += () => SetCameraPreset(CameraOrbit.CameraPreset.Chase);
        if (btnCamSide != null) btnCamSide.clicked += () => SetCameraPreset(CameraOrbit.CameraPreset.PortSide);
        if (btnCamTop != null) btnCamTop.clicked += () => SetCameraPreset(CameraOrbit.CameraPreset.TopDown);
        if (btnCamRear != null) btnCamRear.clicked += () => SetCameraPreset(CameraOrbit.CameraPreset.Rear);
        if (btnCamUnder != null) btnCamUnder.clicked += () => SetCameraPreset(CameraOrbit.CameraPreset.Underwater);
        if (btnCamCutaway != null) btnCamCutaway.clicked += () => SetCameraPreset(CameraOrbit.CameraPreset.CutawayClose);
        if (btnCamBow != null) btnCamBow.clicked += () => SetCameraPreset(CameraOrbit.CameraPreset.BowSonar);
        if (btnCamFocus != null) btnCamFocus.clicked += () => { if (cameraOrbit != null) cameraOrbit.FocusVehicle(); };
        if (btnCamReset != null) btnCamReset.clicked += () =>
        {
            if (cameraOrbit != null) cameraOrbit.ResetCamera();
            SetCameraPreset(CameraOrbit.CameraPreset.FreeOrbit);
        };

        if (btnTrailStyle != null) btnTrailStyle.clicked += CycleTrailStyle;
        if (btnClearTrail != null) btnClearTrail.clicked += () => { if (telemetryClient != null) telemetryClient.ClearBreadcrumbs(); };
        if (btnToggleBubbles != null) btnToggleBubbles.clicked += ToggleBubbles;
        if (btnToggleVectors != null) btnToggleVectors.clicked += ToggleVectors;
        if (btnToggleVariant != null) btnToggleVariant.clicked += CycleModelVariant;
        if (btnToggleDvl != null) btnToggleDvl.clicked += ToggleDvlBeams;
        if (btnToggleUkf != null) btnToggleUkf.clicked += ToggleUkfMarker;
        if (btnToggleRaw != null) btnToggleRaw.clicked += ToggleRawPose;
        if (btnQualityTier != null) btnQualityTier.clicked += CycleQualityTier;

        if (btnSceneOcean != null) btnSceneOcean.clicked += () => LoadEnvironmentScene("SampleScene");
        if (btnSceneCoastal != null) btnSceneCoastal.clicked += () => LoadEnvironmentScene("CoastalShowcase");
        if (btnSceneDeep != null) btnSceneDeep.clicked += () => LoadEnvironmentScene("DeepUnderwater");
        if (btnSceneInspect != null) btnSceneInspect.clicked += () => LoadEnvironmentScene("EngineeringInspection");

        OnEnvironmentSceneChanged(SceneManager.GetActiveScene().name);
    }

    private void BindSliderAndField(Slider slider, FloatField field)
    {
        if (slider != null)
        {
            slider.RegisterValueChangedCallback(evt =>
            {
                if (field != null) field.SetValueWithoutNotify((float)Math.Round(evt.newValue, 2));
                PushInputsToClient();
            });
        }
        if (field != null)
        {
            field.RegisterCallback<FocusInEvent>(_ => IsTextInputFocused = true);
            field.RegisterCallback<FocusOutEvent>(_ => IsTextInputFocused = false);
            field.RegisterCallback<KeyDownEvent>(evt =>
            {
                if (evt.keyCode == KeyCode.Return || evt.keyCode == KeyCode.KeypadEnter || evt.keyCode == KeyCode.Escape)
                {
                    field.Blur();
                    IsTextInputFocused = false;
                }
            });
            field.RegisterValueChangedCallback(evt =>
            {
                if (slider != null)
                {
                    float clamped = Mathf.Clamp(evt.newValue, slider.lowValue, slider.highValue);
                    slider.SetValueWithoutNotify(clamped);
                }
                PushInputsToClient();
            });
        }
    }

    private void UpdateCartesianFromPolar()
    {
        if (syncingCurrentPolar) return;
        syncingCurrentPolar = true;
        float spd = sldCurrSpd != null ? sldCurrSpd.value : 0f;
        float rad = (sldCurrDir != null ? sldCurrDir.value : 0f) * Mathf.Deg2Rad;
        float vx = spd * Mathf.Cos(rad);
        float vy = spd * Mathf.Sin(rad);
        if (sldCurrVx != null) sldCurrVx.SetValueWithoutNotify(vx);
        if (sldCurrVy != null) sldCurrVy.SetValueWithoutNotify(vy);
        syncingCurrentPolar = false;
        PushInputsToClient();
    }

    private void UpdatePolarFromCartesian()
    {
        if (syncingCurrentPolar) return;
        syncingCurrentPolar = true;
        float vx = sldCurrVx != null ? sldCurrVx.value : 0f;
        float vy = sldCurrVy != null ? sldCurrVy.value : 0f;
        float spd = Mathf.Sqrt(vx * vx + vy * vy);
        float dir = Mathf.Repeat(Mathf.Atan2(vy, vx) * Mathf.Rad2Deg, 360f);
        if (sldCurrSpd != null) sldCurrSpd.SetValueWithoutNotify(Mathf.Min(spd, 2.2f));
        if (sldCurrDir != null) sldCurrDir.SetValueWithoutNotify(dir);
        syncingCurrentPolar = false;
        PushInputsToClient();
    }

    public void SelectTab(int index)
    {
        activeTabIdx = index;
        for (int i = 0; i < 4; i++)
        {
            if (tabPanes[i] != null) tabPanes[i].EnableInClassList("hidden", i != index);
            if (tabButtons[i] != null) tabButtons[i].EnableInClassList("tab-btn--active", i == index);
        }
    }

    public void SyncGuidanceModeButtons(string mode)
    {
        SetButtonActive(btnGuidPos, mode == "position");
        SetButtonActive(btnGuidVel, mode == "velocity");
        SetButtonActive(btnGuidAtt, mode == "attitude");
        SetButtonActive(btnGuidMan, mode == "manual");
        if (panePosSliders != null) panePosSliders.EnableInClassList("hidden", mode != "position");
        if (paneVelSliders != null) paneVelSliders.EnableInClassList("hidden", mode != "velocity");
        if (paneAttSliders != null) paneAttSliders.EnableInClassList("hidden", mode != "attitude");
        if (paneManualSliders != null) paneManualSliders.EnableInClassList("hidden", mode != "manual");
    }

    public void SetGuidanceMode(string mode)
    {
        if (mode != "manual") ZeroManualAxes();
        if (telemetryClient != null) telemetryClient.SetGuidanceMode(mode);
        SyncGuidanceModeButtons(mode);
        PushInputsToClient();
    }

    public void SetPathMode(string pMode)
    {
        currentPathMode = pMode;
        if (pMode != "waypoint") SetGuidanceMode("position");
        if (telemetryClient != null) telemetryClient.SetPathMode(pMode);
        SetButtonActive(btnPathWp, pMode == "waypoint");
        SetButtonActive(btnPathPatrol, pMode == "patrol");
        SetButtonActive(btnPathSurvey, pMode == "survey");
    }

    private void ToggleActuatorConfig()
    {
        currentActuatorCfg = currentActuatorCfg == "8fan" ? "4fan" : "8fan";
        if (telemetryClient != null) telemetryClient.SetActuatorConfig(currentActuatorCfg);
        if (btnActCfg != null)
        {
            btnActCfg.text = currentActuatorCfg == "8fan" ? "CFG: 8-FAN" : "CFG: 4-FAN";
            SetButtonActive(btnActCfg, currentActuatorCfg == "8fan");
        }
    }

    private void ToggleVerticalSonarMode()
    {
        if (telemetryClient == null) return;
        bool next = !telemetryClient.VerticalSonarMode;
        telemetryClient.SetVerticalSonarMode(next);
        if (btnVertSonar != null)
        {
            btnVertSonar.text = next ? "SONAR-UP VERT: ON" : "SONAR-UP VERT: OFF";
            SetButtonActive(btnVertSonar, next);
        }
    }

    private void ToggleUiShowcaseMode()
    {
        showcaseMode = !showcaseMode;
        if (telemetryCard != null) telemetryCard.EnableInClassList("hidden", showcaseMode);
        if (btnUiMode != null)
        {
            btnUiMode.text = showcaseMode ? "MODE: SHOW" : "MODE: ENG";
            SetButtonActive(btnUiMode, !showcaseMode);
        }
    }

    private void ToggleLightSwitch(int lightIdx)
    {
        if (lightIdx == 0) bowLightOn = !bowLightOn;
        else if (lightIdx == 1) intLightOn = !intLightOn;
        else if (lightIdx == 2) underLightOn = !underLightOn;
        else if (lightIdx == 3) searchLightOn = !searchLightOn;

        SyncLightingUi();
    }

    private void ApplyLightingPreset(bool bow, bool interior, bool under, bool search, float scale)
    {
        bowLightOn = bow;
        intLightOn = interior;
        underLightOn = under;
        searchLightOn = search;
        lightIntensityScale = Mathf.Clamp(scale, 0.2f, 2.0f);
        if (sldLightInt != null) sldLightInt.SetValueWithoutNotify(lightIntensityScale);
        SyncLightingUi();
    }

    private void SyncLightingUi()
    {
        if (visualRig != null) visualRig.SetLightingToggles(bowLightOn, intLightOn, underLightOn, searchLightOn, lightIntensityScale);
        if (btnLightBow != null) { btnLightBow.text = bowLightOn ? "BOW SPOT: ON" : "BOW SPOT: OFF"; SetButtonActive(btnLightBow, bowLightOn); }
        if (btnLightInt != null) { btnLightInt.text = intLightOn ? "INTERIOR: ON" : "INTERIOR: OFF"; SetButtonActive(btnLightInt, intLightOn); }
        if (btnLightUnder != null) { btnLightUnder.text = underLightOn ? "UNDERSIDE: ON" : "UNDERSIDE: OFF"; SetButtonActive(btnLightUnder, underLightOn); }
        if (btnLightSearch != null) { btnLightSearch.text = searchLightOn ? "SEARCH: ON" : "SEARCH: OFF"; SetButtonActive(btnLightSearch, searchLightOn); }
        if (valLightInt != null) valLightInt.text = $"{lightIntensityScale:F2} x";
    }

    private void SetAttitudePreset(float rDeg, float pDeg, float yDeg)
    {
        SetGuidanceMode("attitude");
        if (sldAttRoll != null) sldAttRoll.value = rDeg;
        if (sldAttPitch != null) sldAttPitch.value = pDeg;
        if (sldAttYaw != null) sldAttYaw.value = yDeg;
        PushInputsToClient();
    }

    private void StepManualAxis(Slider slider, float delta)
    {
        if (slider == null) return;
        SetGuidanceMode("manual");
        slider.value = Mathf.Clamp(slider.value + delta, -1f, 1f);
        PushManualSliders();
    }

    private void ZeroManualAxes()
    {
        vjoyLeftNorm = Vector2.zero;
        vjoyRightNorm = Vector2.zero;
        UpdateJoystickThumb(vjoyLeftThumb, Vector2.zero);
        UpdateJoystickThumb(vjoyRightThumb, Vector2.zero);
        if (sldManSurge != null) sldManSurge.SetValueWithoutNotify(0f);
        if (sldManSway != null) sldManSway.SetValueWithoutNotify(0f);
        if (sldManHeave != null) sldManHeave.SetValueWithoutNotify(0f);
        if (sldManRoll != null) sldManRoll.SetValueWithoutNotify(0f);
        if (sldManPitch != null) sldManPitch.SetValueWithoutNotify(0f);
        if (sldManYaw != null) sldManYaw.SetValueWithoutNotify(0f);
        PushManualSliders();
    }

    private void PushManualSliders()
    {
        float su = Mathf.Clamp((sldManSurge != null ? sldManSurge.value : 0f) + vjoyLeftNorm.y, -1f, 1f);
        float sw = Mathf.Clamp((sldManSway != null ? sldManSway.value : 0f) + vjoyLeftNorm.x, -1f, 1f);
        float hv = Mathf.Clamp((sldManHeave != null ? sldManHeave.value : 0f) + vjoyRightNorm.y, -1f, 1f);
        float rl = sldManRoll != null ? sldManRoll.value : 0f;
        float pt = sldManPitch != null ? sldManPitch.value : 0f;
        float yw = Mathf.Clamp((sldManYaw != null ? sldManYaw.value : 0f) + vjoyRightNorm.x, -1f, 1f);

        if (valManSurge != null) valManSurge.text = $"{su:F2}";
        if (valManSway != null) valManSway.text = $"{sw:F2}";
        if (valManHeave != null) valManHeave.text = $"{hv:F2}";
        if (valManRoll != null) valManRoll.text = $"{rl:F2}";
        if (valManPitch != null) valManPitch.text = $"{pt:F2}";
        if (valManYaw != null) valManYaw.text = $"{yw:F2}";

        if (manualInputController != null)
        {
            manualInputController.SetHudManualAxes(su, sw, hv, rl, pt, yw);
        }
        else if (telemetryClient != null)
        {
            telemetryClient.SetManualControl(su, sw, hv, rl, pt, yw);
        }
    }

    public void ApplyEnvironmentPreset(float cvx, float cvy, float wh, float wt, float wd)
    {
        if (sldCurrVx != null) sldCurrVx.SetValueWithoutNotify(cvx);
        if (sldCurrVy != null) sldCurrVy.SetValueWithoutNotify(cvy);
        UpdatePolarFromCartesian();
        if (sldWaveH != null) sldWaveH.SetValueWithoutNotify(wh);
        if (sldWaveT != null) sldWaveT.SetValueWithoutNotify(wt);
        if (sldWaveDir != null) sldWaveDir.SetValueWithoutNotify(wd);
        PushInputsToClient();
    }

    public void TogglePause()
    {
        if (telemetryClient == null) return;
        bool next = !telemetryClient.IsPaused;
        telemetryClient.SetPaused(next);
        if (btnPause != null)
        {
            btnPause.text = next ? "RESUME" : "PAUSE";
            btnPause.EnableInClassList("hud-btn--warn", next);
            btnPause.EnableInClassList("hud-btn--active", !next);
        }
    }

    private void ToggleRecord()
    {
        if (telemetryClient == null) return;
        if (telemetryClient.IsRecording) telemetryClient.StopRecording();
        else telemetryClient.StartRecording();
    }

    private void ToggleReplay()
    {
        if (telemetryClient == null) return;
        if (telemetryClient.IsReplaying) telemetryClient.StopReplay();
        else telemetryClient.StartReplay();
    }

    public void SetPresentationOverlayHidden(bool hidden)
    {
        if (controlDrawer != null) controlDrawer.EnableInClassList("hidden", hidden || !drawerVisible);
        if (telemetryCard != null) telemetryCard.EnableInClassList("hidden", hidden);
        if (btnPresMode != null)
        {
            btnPresMode.text = hidden ? "F1: ENG" : "F1: PRES";
            SetButtonActive(btnPresMode, hidden);
        }
    }

    public void SetWaypointPreset(float x, float y, float z)
    {
        SetGuidanceMode("position");
        if (sldTargetX != null) sldTargetX.value = x;
        if (sldTargetY != null) sldTargetY.value = y;
        if (sldTargetZ != null) sldTargetZ.value = Mathf.Clamp(z, sldTargetZ.lowValue, sldTargetZ.highValue);
        PushInputsToClient();
    }

    public void LoadEnvironmentScene(string sceneName)
    {
        if (SimulationSessionManager.Instance != null)
        {
            SimulationSessionManager.Instance.SwitchEnvironmentScene(sceneName);
        }
        else if (SceneManager.GetActiveScene().name != sceneName && Application.CanStreamedLevelBeLoaded(sceneName))
        {
            SceneManager.LoadScene(sceneName);
        }
    }

    public void OnEnvironmentSceneChanged(string curScene)
    {
        SetButtonActive(btnSceneOcean, curScene == "SampleScene");
        SetButtonActive(btnSceneCoastal, curScene == "CoastalShowcase");
        SetButtonActive(btnSceneDeep, curScene == "DeepUnderwater");
        SetButtonActive(btnSceneInspect, curScene == "EngineeringInspection");

        if (sldTargetZ != null)
        {
            suppressInputPush = true;
            try
            {
                float low = 0.55f, high = 73.5f, defZ = 50f;
                if (curScene == "CoastalShowcase") { low = 0.55f; high = 9.75f; defZ = 4.5f; }
                else if (curScene == "DeepUnderwater") { low = 0.55f; high = 118.5f; defZ = 68f; }
                else if (curScene == "EngineeringInspection") { low = 0f; high = 3.8f; defZ = 2.2f; SelectTab(3); }

                // Expand bounds first so narrowing highValue never triggers a stale clamp callback
                sldTargetZ.lowValue = Mathf.Min(sldTargetZ.lowValue, low);
                sldTargetZ.highValue = Mathf.Max(sldTargetZ.highValue, high);
                sldTargetZ.SetValueWithoutNotify(defZ);
                sldTargetZ.lowValue = low;
                sldTargetZ.highValue = high;
                sldTargetZ.SetValueWithoutNotify(defZ);
                if (numTargetZ != null) numTargetZ.SetValueWithoutNotify(defZ);

                if (sldTargetX != null) sldTargetX.SetValueWithoutNotify(0f);
                if (sldTargetY != null) sldTargetY.SetValueWithoutNotify(0f);
                if (numTargetX != null) numTargetX.SetValueWithoutNotify(0f);
                if (numTargetY != null) numTargetY.SetValueWithoutNotify(0f);
            }
            finally
            {
                suppressInputPush = false;
            }
        }
    }

    private void SelectInspectZone(int zoneIdx)
    {
        if (SimulationSessionManager.Instance != null)
        {
            SimulationSessionManager.Instance.InspectZone(zoneIdx);
            if (lblZoneDesc != null) lblZoneDesc.text = SimulationSessionManager.Instance.ActiveZoneDescription;
        }
        SetButtonActive(btnZoneClr, zoneIdx < 0);
        for (int i = 0; i < 6; i++) SetButtonActive(btnZones[i], i == zoneIdx);
    }

    private static void RegisterSlider(Slider slider, Action<float> onChanged)
    {
        if (slider != null) slider.RegisterValueChangedCallback(evt => onChanged(evt.newValue));
    }

    public void SetControllerMode(string mode)
    {
        if (telemetryClient != null) telemetryClient.SetControllerMode(mode);
        SetButtonActive(btnFossen, mode == "fossen");
        SetButtonActive(btnPinn, mode == "pinn");
    }

    public void ToggleSideFans()
    {
        if (telemetryClient == null) return;
        bool next = !telemetryClient.EnableSideFans;
        telemetryClient.SetSideFansEnabled(next);
        if (btnSideFans != null)
        {
            btnSideFans.text = next ? "4 FANS: ON" : "4 FANS: OFF";
            SetButtonActive(btnSideFans, next);
        }
    }

    public void ResetSimulation()
    {
        histCount = 0;
        histHead = 0;
        SetPathMode("waypoint");
        if (telemetryClient != null) telemetryClient.RequestReset();
    }

    public void ToggleDrawer()
    {
        drawerVisible = !drawerVisible;
        if (controlDrawer != null) controlDrawer.EnableInClassList("hidden", !drawerVisible);
        if (btnToggleDrawer != null) btnToggleDrawer.text = drawerVisible ? "HIDE" : "CONTROLS";
    }

    public void SetCameraPreset(CameraOrbit.CameraPreset preset)
    {
        if (cameraOrbit != null) cameraOrbit.SetPreset(preset);
        SetButtonActive(btnCamOrbit, preset == CameraOrbit.CameraPreset.FreeOrbit);
        SetButtonActive(btnCamChase, preset == CameraOrbit.CameraPreset.Chase);
        SetButtonActive(btnCamSide, preset == CameraOrbit.CameraPreset.PortSide);
        SetButtonActive(btnCamTop, preset == CameraOrbit.CameraPreset.TopDown);
        SetButtonActive(btnCamRear, preset == CameraOrbit.CameraPreset.Rear);
        SetButtonActive(btnCamUnder, preset == CameraOrbit.CameraPreset.Underwater);
        SetButtonActive(btnCamCutaway, preset == CameraOrbit.CameraPreset.CutawayClose);
        SetButtonActive(btnCamBow, preset == CameraOrbit.CameraPreset.BowSonar);
    }

    public void CycleModelVariant()
    {
        currentVariant = (AUVVisualRig.VisualVariant)(((int)currentVariant + 1) % 5);
        if (visualRig != null) visualRig.SetVariant(currentVariant);
        if (btnToggleVariant != null)
        {
            btnToggleVariant.text = currentVariant switch
            {
                AUVVisualRig.VisualVariant.EnhancedRestored => "HULL: CUTAWAY",
                AUVVisualRig.VisualVariant.OriginalCutaway => "HULL: ORIG REF",
                AUVVisualRig.VisualVariant.SimplifiedHull => "HULL: CLOSED",
                AUVVisualRig.VisualVariant.GhostComparison => "HULL: ORIG+GHOST",
                _ => "HULL: SIDE x2"
            };
        }
    }

    private void CycleTrailStyle()
    {
        if (telemetryClient == null) return;
        var next = (AUV_Telemetry_Client.TrailStyle)(((int)telemetryClient.trailStyle + 1) % 3);
        telemetryClient.SetTrailStyle(next);
        if (btnTrailStyle != null)
        {
            btnTrailStyle.text = next == AUV_Telemetry_Client.TrailStyle.Engineering
                ? "TRAIL: ENG"
                : (next == AUV_Telemetry_Client.TrailStyle.Cinematic ? "TRAIL: CINE" : "TRAIL: OFF");
            SetButtonActive(btnTrailStyle, next != AUV_Telemetry_Client.TrailStyle.Hidden);
        }
    }

    private void ToggleBubbles()
    {
        if (visualRig == null) return;
        visualRig.showWakeBubbles = !visualRig.showWakeBubbles;
        if (btnToggleBubbles != null)
        {
            btnToggleBubbles.text = visualRig.showWakeBubbles ? "BUBBLES: ON" : "BUBBLES: OFF";
            SetButtonActive(btnToggleBubbles, visualRig.showWakeBubbles);
        }
    }

    private void ToggleVectors()
    {
        if (SimulationSessionManager.Instance == null) return;
        bool next = !SimulationSessionManager.Instance.showEngineeringVectors;
        SimulationSessionManager.Instance.showEngineeringVectors = next;
        if (btnToggleVectors != null)
        {
            btnToggleVectors.text = next ? "VECTORS: ON" : "VECTORS: OFF";
            SetButtonActive(btnToggleVectors, next);
        }
    }

    private void CycleQualityTier()
    {
        qualityTier = (qualityTier + 1) % 3;
        ApplyQualityTier(qualityTier);
    }

    private void ApplyQualityTier(int tier)
    {
        OceanWaveSurface ows = UnityEngine.Object.FindAnyObjectByType<OceanWaveSurface>();
        if (ows != null) ows.SetQualityTier(tier);
        if (visualRig != null) visualRig.bubbleIntensityScale = tier == 0 ? 0.65f : (tier == 1 ? 1.0f : 1.45f);

        if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp)
        {
            urp.renderScale = tier == 0 ? 0.85f : 1.0f;
            urp.shadowDistance = tier == 0 ? 30f : (tier == 1 ? 45f : 60f);
            urp.shadowCascadeCount = tier == 2 ? 4 : 2;
            urp.msaaSampleCount = tier == 2 ? 2 : 1;
        }

        if (btnQualityTier != null)
        {
            btnQualityTier.text = tier == 0 ? "QUAL: LOW" : (tier == 1 ? "QUAL: MED" : "QUAL: HIGH");
        }
    }

    private void ToggleDvlBeams()
    {
        if (visualRig == null) return;
        visualRig.showDvlBeams = !visualRig.showDvlBeams;
        if (btnToggleDvl != null)
        {
            btnToggleDvl.text = visualRig.showDvlBeams ? "DVL: ON" : "DVL: OFF";
            SetButtonActive(btnToggleDvl, visualRig.showDvlBeams);
        }
    }

    private void ToggleRawPose()
    {
        if (telemetryClient == null) return;
        telemetryClient.useRawPose = !telemetryClient.useRawPose;
        if (btnToggleRaw != null)
        {
            btnToggleRaw.text = telemetryClient.useRawPose ? "POSE: RAW 20Hz" : "POSE: INTERP";
            SetButtonActive(btnToggleRaw, !telemetryClient.useRawPose);
        }
    }

    private void ToggleUkfMarker()
    {
        if (telemetryClient == null) return;
        telemetryClient.showUkfMarker = !telemetryClient.showUkfMarker;
        if (btnToggleUkf != null)
        {
            btnToggleUkf.text = telemetryClient.showUkfMarker ? "UKF: ON" : "UKF: OFF";
            SetButtonActive(btnToggleUkf, telemetryClient.showUkfMarker);
        }
    }

    private void PushInputsToClient()
    {
        if (suppressInputPush) return;
        float tx = sldTargetX != null ? sldTargetX.value : 0f;
        float ty = sldTargetY != null ? sldTargetY.value : 0f;
        float tz = sldTargetZ != null ? sldTargetZ.value : 50f;
        float vx = sldVelX != null ? sldVelX.value : 0f;
        float vy = sldVelY != null ? sldVelY.value : 0f;
        float vz = sldVelZ != null ? sldVelZ.value : 0f;
        float ar = sldAttRoll != null ? sldAttRoll.value : 0f;
        float ap = sldAttPitch != null ? sldAttPitch.value : 0f;
        float ay = sldAttYaw != null ? sldAttYaw.value : 0f;

        float cvx = sldCurrVx != null ? sldCurrVx.value : 0f;
        float cvy = sldCurrVy != null ? sldCurrVy.value : 0f;
        float spd = sldCurrSpd != null ? sldCurrSpd.value : Mathf.Sqrt(cvx * cvx + cvy * cvy);
        float cdir = sldCurrDir != null ? sldCurrDir.value : 0f;
        float wh = sldWaveH != null ? sldWaveH.value : 0.6f;
        float wt = sldWaveT != null ? sldWaveT.value : 6.5f;
        float wd = sldWaveDir != null ? sldWaveDir.value : 45f;
        float dfx = sldDistFx != null ? sldDistFx.value : 0f;
        float dfy = sldDistFy != null ? sldDistFy.value : 0f;
        float temp = sldTemp != null ? sldTemp.value : 15f;
        float sal = sldSal != null ? sldSal.value : 35f;
        float freq = sldDrfmFreq != null ? sldDrfmFreq.value : 25f;
        float rng = sldDrfmRange != null ? sldDrfmRange.value : 1500f;
        float vel = sldDrfmVel != null ? sldDrfmVel.value : 5f;

        if (valCurrPolar != null) valCurrPolar.text = $"{spd:F2} m/s @ {cdir:F0} deg";
        if (valCurrVx != null) valCurrVx.text = $"{cvx:F2} / {cvy:F2}";
        if (valWaveH != null) valWaveH.text = $"{wh:F1} m | {wt:F1} s";
        if (valWaveDir != null) valWaveDir.text = $"{wd:F0} deg";
        if (valDistFx != null) valDistFx.text = $"{dfx:F0} / {dfy:F0} N";
        if (valTemp != null) valTemp.text = $"{temp:F1} C | {sal:F1} PSU";
        if (valDrfmFreq != null) valDrfmFreq.text = $"{freq:F1} kHz";
        if (valDrfmRange != null) valDrfmRange.text = $"{rng:F0} m";
        if (valDrfmVel != null) valDrfmVel.text = $"{vel:F1} m/s";

        if (telemetryClient != null)
        {
            telemetryClient.SetGuidanceTarget(tx, ty, tz);
            telemetryClient.SetGuidanceVelocity(vx, vy, vz);
            telemetryClient.SetAttitudeTarget(ar, ap, ay);
            telemetryClient.SetEnvironment(cvx, cvy, dfx, dfy, temp, sal);
            telemetryClient.SetWaves(wh, wt, wd);
            telemetryClient.SetDrfmParams(freq, rng, vel);
        }
    }

    void Update()
    {
        if (Root == null || telemetryClient == null) return;

        AUV_Telemetry_Client.TelemetrySnapshot snap = telemetryClient.GetSnapshot();
        if (lblStatus != null)
        {
            lblStatus.text = telemetryClient.IsReplaying
                ? $"REPLAY ({telemetryClient.RecordedCount} frames)"
                : (snap.connected ? "UDP 5005/5006 LOCKED" : "WAITING (UDP 5006)");
            lblStatus.EnableInClassList("status-pill--connected", snap.connected || telemetryClient.IsReplaying);
        }

        if (btnRecord != null)
        {
            btnRecord.text = telemetryClient.IsRecording ? $"STOP ({telemetryClient.RecordedCount})" : "REC";
            btnRecord.EnableInClassList("hud-btn--rec", telemetryClient.IsRecording);
        }
        if (btnReplay != null)
        {
            btnReplay.text = telemetryClient.IsReplaying ? "STOP REP" : "REPLAY";
            SetButtonActive(btnReplay, telemetryClient.IsReplaying);
        }
        if (lblInputDevice != null && manualInputController != null)
        {
            lblInputDevice.text = manualInputController.DeviceStatusLabel;
        }

        if (lblEnvelope != null)
        {
            bool exceeded = (snap.envelopeFlags & 2) != 0;
            bool weathervane = (snap.envelopeFlags & 4) != 0;
            if (snap.inspectionMode)
                lblEnvelope.text = "INSPECT LAB";
            else if (snap.verticalSonarMode)
                lblEnvelope.text = $"VERT SONAR | {snap.missionState}";
            else if (snap.seabedContact)
                lblEnvelope.text = "SEABED CONTACT";
            else if (snap.surfaceContact)
                lblEnvelope.text = "SURFACE FLOAT";
            else if (snap.waypointClampedSafe)
                lblEnvelope.text = $"SAFE CLR | {snap.missionState}";
            else if (snap.paused)
                lblEnvelope.text = "PAUSED";
            else if (exceeded)
                lblEnvelope.text = "EXCEEDED";
            else if (weathervane)
                lblEnvelope.text = "WEATHERVANE";
            else
                lblEnvelope.text = string.IsNullOrEmpty(snap.missionState) ? "NOMINAL" : snap.missionState;
            lblEnvelope.EnableInClassList("status-pill--connected", !exceeded && !snap.paused && !snap.seabedContact);
        }

        if (lblRate != null)
        {
            lblRate.text = snap.connected
                ? $"{snap.packetRateHz:F0} Hz | {snap.backendStepMs:F2} ms"
                : "-- Hz | -- ms";
        }

        float posErr = Vector3.Distance(snap.nedPosition, snap.targetNedPosition);
        float ukfErr = Vector3.Distance(snap.nedPosition, snap.ukfNedPosition);
        if (tPos != null) tPos.text = $"{snap.nedPosition.x:F2}, {snap.nedPosition.y:F2}, {snap.nedPosition.z:F2} m";
        if (tReq != null)
        {
            string gMode = telemetryClient.GuidanceMode;
            if (gMode == "velocity")
                tReq.text = $"VEL({snap.targetVelocity.x:F1},{snap.targetVelocity.y:F1},{snap.targetVelocity.z:F1})";
            else if (gMode == "attitude")
                tReq.text = $"RPY({telemetryClient.TargetRollDeg:F0},{telemetryClient.TargetPitchDeg:F0},{telemetryClient.TargetYawDeg:F0})";
            else if (gMode == "manual")
                tReq.text = manualInputController != null
                    ? $"MAN S:{manualInputController.CurrentSurge:F1} Y:{manualInputController.CurrentYaw:F1}"
                    : "MANUAL 6-DOF";
            else
                tReq.text = $"{snap.targetNedPosition.x:F1},{snap.targetNedPosition.y:F1},{snap.targetNedPosition.z:F1} | {posErr:F2}m";
        }
        if (tVel != null) tVel.text = $"{snap.bodyVelocity.x:F2},{snap.bodyVelocity.y:F2},{snap.bodyVelocity.z:F2} | {snap.surgeAcceleration:F2}";
        float rD = snap.nedEulerRad.x * Mathf.Rad2Deg;
        float pD = snap.nedEulerRad.y * Mathf.Rad2Deg;
        float yD = snap.nedEulerRad.z * Mathf.Rad2Deg;
        float rRate = snap.angularVelocityRad.z * Mathf.Rad2Deg;
        if (tAtt != null) tAtt.text = $"{rD:F0},{pD:F0},{yD:F0} | r={rRate:F1} d/s";

        if (tRpm != null) tRpm.text = $"{snap.aftRpm:F0} RPM | {snap.saturationRatio * 100f:F0}%";
        if (tFans4 != null)
        {
            tFans4.text = snap.actuatorConfig == "8fan"
                ? $"H:{snap.sideFanRpms.x:F0}/{snap.sideFanRpms.y:F0}/{snap.sideFanRpms.z:F0}/{snap.sideFanRpms.w:F0} V:{snap.vertFanRpms.x:F0}/{snap.vertFanRpms.y:F0}/{snap.vertFanRpms.z:F0}/{snap.vertFanRpms.w:F0}"
                : $"{snap.sideFanRpms.x:F0}/{snap.sideFanRpms.y:F0}/{snap.sideFanRpms.z:F0}/{snap.sideFanRpms.w:F0}";
        }
        if (tThrust != null) tThrust.text = $"{snap.vbsVolumeM3 * 1000f:F2} L | {snap.thrustCmd.x:F0}/{snap.thrustCmd.y:F0}/{snap.thrustCmd.z:F0} N";
        if (tNdo != null) tNdo.text = $"{snap.ndoDisturbance.x:F1}, {snap.ndoDisturbance.y:F1}, {snap.ndoDisturbance.z:F1} N";

        float alt = Mathf.Max(0f, snap.seabedDepthM - snap.nedPosition.z);
        if (tRho != null) tRho.text = $"{snap.densityRho:F1} | {snap.soundSpeed:F1} | {alt:F1}m";
        if (tModel != null) tModel.text = $"{snap.spoofDelay * 1000f:F1} ms | {snap.onnxInferenceMs:F2}ms/{snap.pinnResidualNorm:F3}";

        if (activeTabIdx == 2 && sonarScope != null)
        {
            sonarScope.MarkDirtyRepaint();
            if (valSonarTelem != null)
            {
                valSonarTelem.text = $"Ping: {drfmFreqKhzValue():F1} kHz | Delay: {snap.spoofDelay * 1000f:F1} ms | Dop: {snap.spoofDoppler:F0} Hz | XTE: {snap.crossTrackErrorM:F2}m";
            }
        }

        if (!snap.paused && Time.unscaledTime >= nextChartSampleTime)
        {
            nextChartSampleTime = Time.unscaledTime + 0.08f;
            histDepth[histHead] = snap.nedPosition.z;
            histTargetDepth[histHead] = snap.targetNedPosition.z;
            histThrustMag[histHead] = snap.thrustCmd.magnitude;
            histNdoMag[histHead] = snap.ndoDisturbance.magnitude;
            histPosErr[histHead] = Mathf.Clamp(posErr, 0f, 25f);
            histUkfErr[histHead] = Mathf.Clamp(ukfErr * 10f, 0f, 25f);
            histHead = (histHead + 1) % HistoryCapacity;
            if (histCount < HistoryCapacity) histCount++;

            if (chartDepth != null) chartDepth.MarkDirtyRepaint();
            if (chartThrust != null) chartThrust.MarkDirtyRepaint();
            if (chartError != null) chartError.MarkDirtyRepaint();
        }
    }

    private void DrawDepthChart(MeshGenerationContext ctx) =>
        DrawDualSeries(ctx, histDepth, histTargetDepth, 0f, 115f,
            new Color(0.95f, 0.96f, 0.98f, 0.95f), new Color(0.35f, 0.83f, 0.60f, 0.72f));

    private void DrawThrustChart(MeshGenerationContext ctx) =>
        DrawDualSeries(ctx, histThrustMag, histNdoMag, 0f, 250f,
            new Color(0.35f, 0.83f, 0.60f, 0.95f), new Color(0.68f, 0.72f, 0.78f, 0.85f));

    private void DrawErrorChart(MeshGenerationContext ctx) =>
        DrawDualSeries(ctx, histPosErr, histUkfErr, 0f, 25f,
            new Color(0.90f, 0.42f, 0.46f, 0.95f), new Color(0.76f, 0.80f, 0.86f, 0.85f));

    private void DrawDualSeries(
        MeshGenerationContext ctx, float[] primary, float[] secondary,
        float minVal, float maxVal, Color colPrimary, Color colSecondary)
    {
        Rect r = ctx.visualElement.contentRect;
        if (r.width < 10f || r.height < 10f) return;

        var painter = ctx.painter2D;
        painter.lineCap = LineCap.Butt;
        painter.lineWidth = 1f;
        painter.strokeColor = new Color(0.35f, 0.65f, 0.85f, 0.16f);
        painter.BeginPath();
        painter.MoveTo(new Vector2(r.x + 2f, r.y + r.height * 0.5f));
        painter.LineTo(new Vector2(r.x + r.width - 2f, r.y + r.height * 0.5f));
        painter.Stroke();

        if (histCount < 2) return;
        float span = Mathf.Max(1f, maxVal - minVal);

        void PlotSeries(float[] buf, Color col, float width)
        {
            painter.strokeColor = col;
            painter.lineWidth = width;
            painter.BeginPath();
            int start = (histHead - histCount + HistoryCapacity) % HistoryCapacity;
            for (int i = 0; i < histCount; i++)
            {
                int idx = (start + i) % HistoryCapacity;
                float nx = (float)i / (HistoryCapacity - 1);
                float ny = Mathf.Clamp01((buf[idx] - minVal) / span);
                float px = r.x + 3f + nx * (r.width - 6f);
                float py = r.y + r.height - 3f - ny * (r.height - 6f);
                if (i == 0) painter.MoveTo(new Vector2(px, py));
                else painter.LineTo(new Vector2(px, py));
            }
            painter.Stroke();
        }

        PlotSeries(secondary, colSecondary, 1.3f);
        PlotSeries(primary, colPrimary, 1.8f);
    }

    private float drfmFreqKhzValue() => sldDrfmFreq != null ? sldDrfmFreq.value : 25f;

    private static void UpdateJoystickThumb(VisualElement thumb, Vector2 norm)
    {
        if (thumb == null) return;
        float maxPx = 42f;
        thumb.style.translate = new StyleTranslate(new Translate(norm.x * maxPx, -norm.y * maxPx, 0f));
    }

    private void BindVirtualJoystick(VisualElement pad, VisualElement thumb, bool isLeft)
    {
        if (pad == null) return;
        bool dragging = false;

        void UpdateFromLocal(Vector2 localPos)
        {
            Rect rect = pad.contentRect;
            float cx = rect.width * 0.5f;
            float cy = rect.height * 0.5f;
            float radius = Mathf.Max(20f, Mathf.Min(cx, cy) - 14f);
            Vector2 delta = new Vector2(localPos.x - cx, -(localPos.y - cy)) / radius;
            if (delta.magnitude > 1f) delta.Normalize();
            if (delta.magnitude < 0.08f) delta = Vector2.zero;

            if (isLeft) vjoyLeftNorm = delta;
            else vjoyRightNorm = delta;
            UpdateJoystickThumb(thumb, delta);

            if (telemetryClient != null && telemetryClient.GuidanceMode != "manual")
            {
                telemetryClient.SetGuidanceMode("manual");
                SyncGuidanceModeButtons("manual");
            }
            PushManualSliders();
        }

        void ReleaseStick()
        {
            dragging = false;
            if (isLeft) vjoyLeftNorm = Vector2.zero;
            else vjoyRightNorm = Vector2.zero;
            UpdateJoystickThumb(thumb, Vector2.zero);
            PushManualSliders();
        }

        pad.RegisterCallback<PointerDownEvent>(evt =>
        {
            dragging = true;
            pad.CapturePointer(evt.pointerId);
            UpdateFromLocal(evt.localPosition);
            evt.StopPropagation();
        });
        pad.RegisterCallback<PointerMoveEvent>(evt =>
        {
            if (!dragging) return;
            UpdateFromLocal(evt.localPosition);
            evt.StopPropagation();
        });
        pad.RegisterCallback<PointerUpEvent>(evt =>
        {
            if (pad.HasPointerCapture(evt.pointerId)) pad.ReleasePointer(evt.pointerId);
            ReleaseStick();
        });
        pad.RegisterCallback<PointerCaptureOutEvent>(_ => ReleaseStick());
    }

    private void DrawSonarScope(MeshGenerationContext ctx)
    {
        Rect r = ctx.visualElement.contentRect;
        if (r.width < 20f || r.height < 20f || telemetryClient == null) return;

        var painter = ctx.painter2D;
        Vector2 c = r.center;
        float rad = Mathf.Min(r.width, r.height) * 0.44f;

        // Concentric Sonar Range Rings (1..4) — neutral sage-mint glass palette
        painter.lineWidth = 1f;
        painter.strokeColor = new Color(0.45f, 0.82f, 0.64f, 0.24f);
        for (int i = 1; i <= 4; i++)
        {
            float ringR = rad * (i * 0.25f);
            painter.BeginPath();
            painter.Arc(c, ringR, 0f, 360f);
            painter.Stroke();
        }

        // Crosshairs
        painter.strokeColor = new Color(1f, 1f, 1f, 0.12f);
        painter.BeginPath();
        painter.MoveTo(new Vector2(c.x - rad, c.y));
        painter.LineTo(new Vector2(c.x + rad, c.y));
        painter.MoveTo(new Vector2(c.x, c.y - rad));
        painter.LineTo(new Vector2(c.x, c.y + rad));
        painter.Stroke();

        // Rotating Active Sonar Sweep Ray
        float sweepAng = Mathf.Repeat(Time.unscaledTime * 1.45f, Mathf.PI * 2f);
        painter.lineWidth = 1.8f;
        painter.strokeColor = new Color(0.35f, 0.83f, 0.60f, 0.62f);
        painter.BeginPath();
        painter.MoveTo(c);
        painter.LineTo(c + new Vector2(Mathf.Sin(sweepAng), -Mathf.Cos(sweepAng)) * rad);
        painter.Stroke();

        AUV_Telemetry_Client.TelemetrySnapshot snap = telemetryClient.GetSnapshot();
        float hdgRad = snap.nedEulerRad.z;
        float desRad = snap.desiredHeadingDeg * Mathf.Deg2Rad;

        // Desired ILOS Heading (Sage)
        painter.lineWidth = 2.0f;
        painter.strokeColor = new Color(0.35f, 0.83f, 0.60f, 0.80f);
        painter.BeginPath();
        painter.MoveTo(c);
        painter.LineTo(c + new Vector2(Mathf.Sin(desRad), -Mathf.Cos(desRad)) * (rad * 0.85f));
        painter.Stroke();

        // True AUV Heading (Pearl White)
        painter.lineWidth = 2.4f;
        painter.strokeColor = new Color(0.96f, 0.96f, 0.98f, 0.95f);
        painter.BeginPath();
        painter.MoveTo(c);
        painter.LineTo(c + new Vector2(Mathf.Sin(hdgRad), -Mathf.Cos(hdgRad)) * (rad * 0.68f));
        painter.Stroke();

        // Target Waypoint Relative Blip (Sage Dot)
        Vector2 relWp = new Vector2(snap.targetNedPosition.y - snap.nedPosition.y, snap.targetNedPosition.x - snap.nedPosition.x);
        Vector2 wpPlot = c + Vector2.ClampMagnitude(relWp / 35f, 0.92f) * new Vector2(rad, -rad);
        painter.fillColor = new Color(0.35f, 0.83f, 0.60f, 0.95f);
        painter.BeginPath();
        painter.Arc(wpPlot, 4.5f, 0f, 360f);
        painter.Fill();

        // DRFM Spoofed Echo Return Blip (Soft Rose Dot)
        float echoAng = hdgRad + 0.35f * Mathf.Sin(Time.unscaledTime * 0.7f);
        float normRange = Mathf.Clamp(snap.spoofDelay * snap.soundSpeed / (2f * 2500f), 0.20f, 0.94f);
        Vector2 echoPos = c + new Vector2(Mathf.Sin(echoAng), -Mathf.Cos(echoAng)) * (rad * normRange);
        painter.fillColor = new Color(0.90f, 0.42f, 0.46f, 0.92f);
        painter.BeginPath();
        painter.Arc(echoPos, 4.0f, 0f, 360f);
        painter.Fill();
    }

    private static void SetButtonActive(Button btn, bool active)
    {
        if (btn != null) btn.EnableInClassList("hud-btn--active", active);
    }
}
