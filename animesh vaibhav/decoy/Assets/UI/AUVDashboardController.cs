using System;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

/// <summary>
/// V3.4 UI Toolkit Dashboard controller managing 4 tabs, Pos/Vel guidance modes,
/// environmental presets, 8 camera modes + Focus/Reset, trail style/length/clear,
/// bubble toggle, Quality tiers, Requested vs Actual telemetry, and 3 Painter2D graphs.
/// </summary>
public class AUVDashboardController : MonoBehaviour
{
    public PanelRenderer panelRenderer;
    public AUV_Telemetry_Client telemetryClient;
    public CameraOrbit cameraOrbit;
    public AUVVisualRig visualRig;

    public VisualElement Root { get; private set; }

    private int boundVersion = -1;
    private bool drawerVisible = true;
    private int qualityTier = 1; // 0=Low, 1=Med, 2=High
    private AUVVisualRig.VisualVariant currentVariant = AUVVisualRig.VisualVariant.EnhancedRestored;

    private Label lblStatus, lblEnvelope, lblRate;
    private Button btnPause, btnFossen, btnPinn, btnSideFans, btnReset, btnToggleDrawer;
    private VisualElement controlDrawer;

    private readonly Button[] tabButtons = new Button[4];
    private readonly VisualElement[] tabPanes = new VisualElement[4];

    private Button btnGuidPos, btnGuidVel;
    private VisualElement panePosSliders, paneVelSliders;

    private Slider sldTargetX, sldTargetY, sldTargetZ, sldVelX, sldVelY, sldVelZ;
    private Slider sldCurrVx, sldCurrVy, sldWaveH, sldWaveT, sldWaveDir;
    private Slider sldDistFx, sldDistFy, sldTemp, sldSal;
    private Slider sldDrfmFreq, sldDrfmRange, sldDrfmVel, sldTrailLen;

    private Label valTargetX, valTargetY, valTargetZ, valVelX, valVelY, valVelZ;
    private Label valCurrVx, valWaveH, valWaveDir, valDistFx, valTemp;
    private Label valDrfmFreq, valDrfmRange, valDrfmVel, valTrailLen;

    private Button btnWpHover, btnWpPatrol, btnWpShallow;
    private Button btnEnvCalm, btnEnvSwell, btnEnvStorm;
    private Button btnCamOrbit, btnCamChase, btnCamSide, btnCamTop, btnCamRear, btnCamUnder, btnCamCutaway, btnCamBow, btnCamFocus, btnCamReset;
    private Button btnTrailStyle, btnClearTrail, btnToggleBubbles;
    private Button btnToggleVariant, btnToggleDvl, btnToggleUkf, btnToggleRaw, btnQualityTier;
    private Button btnSceneOcean, btnSceneCoastal;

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

    void OnEnable()
    {
        if (panelRenderer == null) panelRenderer = GetComponent<PanelRenderer>();
        if (panelRenderer != null) panelRenderer.RegisterUIReloadCallback(OnUIReload);
    }

    void OnDisable()
    {
        if (panelRenderer != null) panelRenderer.UnregisterUIReloadCallback(OnUIReload);
        boundVersion = -1;
    }

    private void OnUIReload(PanelRenderer pr, VisualElement rootElement, int version)
    {
        if (rootElement == null || version == boundVersion) return;
        boundVersion = version;
        Root = rootElement;
        BindElements(rootElement);
        PushInputsToClient();
    }

    private void BindElements(VisualElement root)
    {
        lblStatus = root.Q<Label>("lbl-status");
        lblEnvelope = root.Q<Label>("lbl-envelope");
        lblRate = root.Q<Label>("lbl-rate");
        btnPause = root.Q<Button>("btn-pause");
        btnFossen = root.Q<Button>("btn-mode-fossen");
        btnPinn = root.Q<Button>("btn-mode-pinn");
        btnSideFans = root.Q<Button>("btn-toggle-sidefans");
        btnReset = root.Q<Button>("btn-reset");
        btnToggleDrawer = root.Q<Button>("btn-toggle-drawer");
        controlDrawer = root.Q<VisualElement>("control-drawer");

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
        panePosSliders = root.Q<VisualElement>("pane-pos-sliders");
        paneVelSliders = root.Q<VisualElement>("pane-vel-sliders");

        sldTargetX = root.Q<Slider>("sld-target-x");
        sldTargetY = root.Q<Slider>("sld-target-y");
        sldTargetZ = root.Q<Slider>("sld-target-z");
        sldVelX = root.Q<Slider>("sld-vel-x");
        sldVelY = root.Q<Slider>("sld-vel-y");
        sldVelZ = root.Q<Slider>("sld-vel-z");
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

        valTargetX = root.Q<Label>("val-target-x");
        valTargetY = root.Q<Label>("val-target-y");
        valTargetZ = root.Q<Label>("val-target-z");
        valVelX = root.Q<Label>("val-vel-x");
        valVelY = root.Q<Label>("val-vel-y");
        valVelZ = root.Q<Label>("val-vel-z");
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
        btnToggleVariant = root.Q<Button>("btn-toggle-variant");
        btnToggleDvl = root.Q<Button>("btn-toggle-dvl");
        btnToggleUkf = root.Q<Button>("btn-toggle-ukf");
        btnToggleRaw = root.Q<Button>("btn-toggle-raw");
        btnQualityTier = root.Q<Button>("btn-quality-tier");
        btnSceneOcean = root.Q<Button>("btn-scene-ocean");
        btnSceneCoastal = root.Q<Button>("btn-scene-coastal");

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

        RegisterSlider(sldTargetX, _ => PushInputsToClient());
        RegisterSlider(sldTargetY, _ => PushInputsToClient());
        RegisterSlider(sldTargetZ, _ => PushInputsToClient());
        RegisterSlider(sldVelX, _ => PushInputsToClient());
        RegisterSlider(sldVelY, _ => PushInputsToClient());
        RegisterSlider(sldVelZ, _ => PushInputsToClient());
        RegisterSlider(sldCurrVx, _ => PushInputsToClient());
        RegisterSlider(sldCurrVy, _ => PushInputsToClient());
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
        if (btnReset != null) btnReset.clicked += ResetSimulation;
        if (btnToggleDrawer != null) btnToggleDrawer.clicked += ToggleDrawer;

        if (btnGuidPos != null) btnGuidPos.clicked += () => SetGuidanceMode("position");
        if (btnGuidVel != null) btnGuidVel.clicked += () => SetGuidanceMode("velocity");

        if (btnWpHover != null) btnWpHover.clicked += () => SetWaypointPreset(0f, 0f, 50f);
        if (btnWpPatrol != null) btnWpPatrol.clicked += () => SetWaypointPreset(14f, -8f, 42f);
        if (btnWpShallow != null) btnWpShallow.clicked += () => SetWaypointPreset(6f, 4f, 12f);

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
        if (btnToggleVariant != null) btnToggleVariant.clicked += CycleModelVariant;
        if (btnToggleDvl != null) btnToggleDvl.clicked += ToggleDvlBeams;
        if (btnToggleUkf != null) btnToggleUkf.clicked += ToggleUkfMarker;
        if (btnToggleRaw != null) btnToggleRaw.clicked += ToggleRawPose;
        if (btnQualityTier != null) btnQualityTier.clicked += CycleQualityTier;
        if (btnSceneOcean != null) btnSceneOcean.clicked += () => LoadEnvironmentScene("SampleScene");
        if (btnSceneCoastal != null) btnSceneCoastal.clicked += () => LoadEnvironmentScene("CoastalShowcase");

        string curScene = SceneManager.GetActiveScene().name;
        SetButtonActive(btnSceneOcean, curScene == "SampleScene");
        SetButtonActive(btnSceneCoastal, curScene == "CoastalShowcase");
        if (curScene == "CoastalShowcase" && sldTargetZ != null)
        {
            sldTargetZ.highValue = 12f;
            sldTargetZ.SetValueWithoutNotify(4.5f);
        }
    }

    public void SelectTab(int index)
    {
        for (int i = 0; i < 4; i++)
        {
            if (tabPanes[i] != null) tabPanes[i].EnableInClassList("hidden", i != index);
            if (tabButtons[i] != null) tabButtons[i].EnableInClassList("tab-btn--active", i == index);
        }
    }

    public void SetGuidanceMode(string mode)
    {
        if (telemetryClient != null) telemetryClient.SetGuidanceMode(mode);
        bool isVel = mode == "velocity";
        SetButtonActive(btnGuidPos, !isVel);
        SetButtonActive(btnGuidVel, isVel);
        if (panePosSliders != null) panePosSliders.EnableInClassList("hidden", isVel);
        if (paneVelSliders != null) paneVelSliders.EnableInClassList("hidden", !isVel);
    }

    public void ApplyEnvironmentPreset(float cvx, float cvy, float wh, float wt, float wd)
    {
        if (sldCurrVx != null) sldCurrVx.SetValueWithoutNotify(cvx);
        if (sldCurrVy != null) sldCurrVy.SetValueWithoutNotify(cvy);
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
        if (SceneManager.GetActiveScene().name == sceneName) return;
        if (Application.CanStreamedLevelBeLoaded(sceneName))
        {
            SceneManager.LoadScene(sceneName);
        }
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
        currentVariant = (AUVVisualRig.VisualVariant)(((int)currentVariant + 1) % 3);
        if (visualRig != null) visualRig.SetVariant(currentVariant);
        if (btnToggleVariant != null)
        {
            btnToggleVariant.text = currentVariant == AUVVisualRig.VisualVariant.EnhancedRestored
                ? "HULL: CUTAWAY"
                : (currentVariant == AUVVisualRig.VisualVariant.SimplifiedHull ? "HULL: CLOSED" : "HULL: TRIPO REF");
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

    private void CycleQualityTier()
    {
        qualityTier = (qualityTier + 1) % 3;
        OceanWaveSurface ows = UnityEngine.Object.FindAnyObjectByType<OceanWaveSurface>();
        if (ows != null) ows.SetQualityTier(qualityTier);
        if (visualRig != null) visualRig.bubbleIntensityScale = qualityTier == 0 ? 0.55f : (qualityTier == 1 ? 1.0f : 1.45f);
        if (btnQualityTier != null)
        {
            btnQualityTier.text = qualityTier == 0 ? "QUAL: LOW" : (qualityTier == 1 ? "QUAL: MED" : "QUAL: HIGH");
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
            btnToggleRaw.text = telemetryClient.useRawPose ? "RAW" : "SMOOTH";
            SetButtonActive(btnToggleRaw, telemetryClient.useRawPose);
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
        float tx = sldTargetX != null ? sldTargetX.value : 0f;
        float ty = sldTargetY != null ? sldTargetY.value : 0f;
        float tz = sldTargetZ != null ? sldTargetZ.value : 50f;
        float vx = sldVelX != null ? sldVelX.value : 0f;
        float vy = sldVelY != null ? sldVelY.value : 0f;
        float vz = sldVelZ != null ? sldVelZ.value : 0f;
        float cvx = sldCurrVx != null ? sldCurrVx.value : 0f;
        float cvy = sldCurrVy != null ? sldCurrVy.value : 0f;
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

        if (valTargetX != null) valTargetX.text = $"{tx:F1} m";
        if (valTargetY != null) valTargetY.text = $"{ty:F1} m";
        if (valTargetZ != null) valTargetZ.text = $"{tz:F1} m";
        if (valVelX != null) valVelX.text = $"{vx:F2} m/s";
        if (valVelY != null) valVelY.text = $"{vy:F2} m/s";
        if (valVelZ != null) valVelZ.text = $"{vz:F2} m/s";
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
            lblStatus.text = snap.connected ? "UDP 5005/5006 LOCKED" : "WAITING (UDP 5006)";
            lblStatus.EnableInClassList("status-pill--connected", snap.connected);
        }

        if (lblEnvelope != null)
        {
            bool exceeded = (snap.envelopeFlags & 2) != 0;
            bool weathervane = (snap.envelopeFlags & 4) != 0;
            lblEnvelope.text = snap.paused ? "PAUSED" : (exceeded ? "EXCEEDED" : (weathervane ? "WEATHERVANE" : "NOMINAL"));
            lblEnvelope.EnableInClassList("status-pill--connected", !exceeded && !snap.paused);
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
            tReq.text = telemetryClient.GuidanceMode == "velocity"
                ? $"VEL({snap.targetVelocity.x:F1},{snap.targetVelocity.y:F1},{snap.targetVelocity.z:F1})"
                : $"{snap.targetNedPosition.x:F1},{snap.targetNedPosition.y:F1},{snap.targetNedPosition.z:F1} | {posErr:F2}m";
        }
        if (tVel != null) tVel.text = $"{snap.bodyVelocity.x:F2},{snap.bodyVelocity.y:F2},{snap.bodyVelocity.z:F2} | {snap.surgeAcceleration:F2}";
        float rD = snap.nedEulerRad.x * Mathf.Rad2Deg;
        float pD = snap.nedEulerRad.y * Mathf.Rad2Deg;
        float yD = snap.nedEulerRad.z * Mathf.Rad2Deg;
        float rRate = snap.angularVelocityRad.z * Mathf.Rad2Deg;
        if (tAtt != null) tAtt.text = $"{rD:F0},{pD:F0},{yD:F0} | r={rRate:F1} d/s";

        if (tRpm != null) tRpm.text = $"{snap.aftRpm:F0} RPM | {snap.saturationRatio * 100f:F0}%";
        if (tFans4 != null) tFans4.text = $"{snap.sideFanRpms.x:F0}/{snap.sideFanRpms.y:F0}/{snap.sideFanRpms.z:F0}/{snap.sideFanRpms.w:F0}";
        if (tThrust != null) tThrust.text = $"{snap.vbsVolumeM3 * 1000f:F2} L | {snap.thrustCmd.x:F0}/{snap.thrustCmd.y:F0}/{snap.thrustCmd.z:F0} N";
        if (tNdo != null) tNdo.text = $"{snap.ndoDisturbance.x:F1}, {snap.ndoDisturbance.y:F1}, {snap.ndoDisturbance.z:F1} N";

        float alt = Mathf.Max(0f, 75f - snap.nedPosition.z);
        if (tRho != null) tRho.text = $"{snap.densityRho:F1} | {snap.soundSpeed:F1} | {alt:F0}m";
        if (tModel != null) tModel.text = $"{snap.spoofDelay * 1000f:F1} ms | {snap.onnxInferenceMs:F2}ms/{snap.pinnResidualNorm:F3}";

        if (!snap.paused && Time.unscaledTime >= nextChartSampleTime)
        {
            nextChartSampleTime = Time.unscaledTime + 0.08f;
            histDepth[histHead] = snap.nedPosition.z;
            histTargetDepth[histHead] = snap.targetNedPosition.z;
            histThrustMag[histHead] = snap.thrustCmd.magnitude;
            histNdoMag[histHead] = snap.ndoDisturbance.magnitude;
            histPosErr[histHead] = Mathf.Clamp(posErr, 0f, 25f);
            histUkfErr[histHead] = Mathf.Clamp(ukfErr * 10f, 0f, 25f); // Scaled x10 (0.1 m/div) for readability
            histHead = (histHead + 1) % HistoryCapacity;
            if (histCount < HistoryCapacity) histCount++;

            if (chartDepth != null) chartDepth.MarkDirtyRepaint();
            if (chartThrust != null) chartThrust.MarkDirtyRepaint();
            if (chartError != null) chartError.MarkDirtyRepaint();
        }
    }

    private void DrawDepthChart(MeshGenerationContext ctx) =>
        DrawDualSeries(ctx, histDepth, histTargetDepth, 0f, 75f,
            new Color(0.13f, 0.85f, 1.0f, 0.95f), new Color(0.45f, 0.95f, 0.65f, 0.55f));

    private void DrawThrustChart(MeshGenerationContext ctx) =>
        DrawDualSeries(ctx, histThrustMag, histNdoMag, 0f, 250f,
            new Color(0.15f, 0.92f, 0.72f, 0.95f), new Color(0.96f, 0.65f, 0.14f, 0.90f));

    private void DrawErrorChart(MeshGenerationContext ctx) =>
        DrawDualSeries(ctx, histPosErr, histUkfErr, 0f, 25f,
            new Color(1.0f, 0.45f, 0.40f, 0.95f), new Color(0.42f, 0.98f, 0.78f, 0.85f));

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

    private static void SetButtonActive(Button btn, bool active)
    {
        if (btn != null) btn.EnableInClassList("hud-btn--active", active);
    }
}
