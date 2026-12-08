using System;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

/// <summary>
/// V3.3 UI Toolkit Dashboard controller: manages the 4-tab drawer, Pause/Resume,
/// Fossen/PINN switching, 4-fan toggle, quick waypoints, camera presets,
/// scene switching, Requested vs Actual telemetry, and live Painter2D sparkline graphs.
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
    private AUVVisualRig.VisualVariant currentVariant = AUVVisualRig.VisualVariant.EnhancedRestored;

    private Label lblStatus, lblEnvelope, lblLatency;
    private Button btnPause, btnFossen, btnPinn, btnSideFans, btnReset, btnToggleDrawer;
    private VisualElement controlDrawer;

    private Button[] tabButtons = new Button[4];
    private VisualElement[] tabPanes = new VisualElement[4];

    private Slider sldTargetX, sldTargetY, sldTargetZ;
    private Slider sldCurrVx, sldCurrVy, sldWaveH, sldWaveT, sldWaveDir;
    private Slider sldDistFx, sldDistFy, sldTemp, sldSal;
    private Slider sldDrfmFreq, sldDrfmRange, sldDrfmVel;

    private Label valTargetX, valTargetY, valTargetZ;
    private Label valCurrVx, valCurrVy, valWaveH, valWaveT, valWaveDir;
    private Label valDistFx, valTemp;
    private Label valDrfmFreq, valDrfmRange, valDrfmVel;

    private Button btnWpHover, btnWpPatrol, btnWpShallow;
    private Button btnCamChase, btnCamCutaway, btnCamSide, btnCamBow, btnCamTop, btnCamOrbit, btnCamReset;
    private Button btnToggleVariant, btnToggleDvl, btnToggleUkf, btnToggleDots, btnToggleRaw;
    private Button btnSceneOcean, btnSceneCoastal;

    private Label tPos, tReq, tAtt, tVel, tRpm, tFans4, tThrust, tNdo, tRho, tDelay;

    private VisualElement chartDepth, chartThrust;
    private const int HistoryCapacity = 90;
    private readonly float[] histDepth = new float[HistoryCapacity];
    private readonly float[] histTargetDepth = new float[HistoryCapacity];
    private readonly float[] histThrustMag = new float[HistoryCapacity];
    private readonly float[] histNdoMag = new float[HistoryCapacity];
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
        lblLatency = root.Q<Label>("lbl-latency");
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

        sldTargetX = root.Q<Slider>("sld-target-x");
        sldTargetY = root.Q<Slider>("sld-target-y");
        sldTargetZ = root.Q<Slider>("sld-target-z");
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

        valTargetX = root.Q<Label>("val-target-x");
        valTargetY = root.Q<Label>("val-target-y");
        valTargetZ = root.Q<Label>("val-target-z");
        valCurrVx = root.Q<Label>("val-curr-vx");
        valCurrVy = root.Q<Label>("val-curr-vy");
        valWaveH = root.Q<Label>("val-wave-h");
        valWaveT = root.Q<Label>("val-wave-t");
        valWaveDir = root.Q<Label>("val-wave-dir");
        valDistFx = root.Q<Label>("val-dist-fx");
        valTemp = root.Q<Label>("val-temp");
        valDrfmFreq = root.Q<Label>("val-drfm-freq");
        valDrfmRange = root.Q<Label>("val-drfm-range");
        valDrfmVel = root.Q<Label>("val-drfm-vel");

        btnWpHover = root.Q<Button>("btn-wp-hover");
        btnWpPatrol = root.Q<Button>("btn-wp-patrol");
        btnWpShallow = root.Q<Button>("btn-wp-shallow");

        btnCamChase = root.Q<Button>("btn-cam-chase");
        btnCamCutaway = root.Q<Button>("btn-cam-cutaway");
        btnCamSide = root.Q<Button>("btn-cam-side");
        btnCamBow = root.Q<Button>("btn-cam-bow");
        btnCamTop = root.Q<Button>("btn-cam-top");
        btnCamOrbit = root.Q<Button>("btn-cam-orbit");
        btnCamReset = root.Q<Button>("btn-cam-reset");

        btnToggleVariant = root.Q<Button>("btn-toggle-variant");
        btnToggleDvl = root.Q<Button>("btn-toggle-dvl");
        btnToggleUkf = root.Q<Button>("btn-toggle-ukf");
        btnToggleDots = root.Q<Button>("btn-toggle-dots");
        btnToggleRaw = root.Q<Button>("btn-toggle-raw");
        btnSceneOcean = root.Q<Button>("btn-scene-ocean");
        btnSceneCoastal = root.Q<Button>("btn-scene-coastal");

        tPos = root.Q<Label>("t-pos");
        tReq = root.Q<Label>("t-req");
        tAtt = root.Q<Label>("t-att");
        tVel = root.Q<Label>("t-vel");
        tRpm = root.Q<Label>("t-rpm");
        tFans4 = root.Q<Label>("t-fans4");
        tThrust = root.Q<Label>("t-thrust");
        tNdo = root.Q<Label>("t-ndo");
        tRho = root.Q<Label>("t-rho");
        tDelay = root.Q<Label>("t-delay");

        chartDepth = root.Q<VisualElement>("chart-depth");
        chartThrust = root.Q<VisualElement>("chart-thrust");
        if (chartDepth != null) chartDepth.generateVisualContent += DrawDepthChart;
        if (chartThrust != null) chartThrust.generateVisualContent += DrawThrustChart;

        RegisterSlider(sldTargetX, _ => PushInputsToClient());
        RegisterSlider(sldTargetY, _ => PushInputsToClient());
        RegisterSlider(sldTargetZ, _ => PushInputsToClient());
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

        if (btnPause != null) btnPause.clicked += TogglePause;
        if (btnFossen != null) btnFossen.clicked += () => SetControllerMode("fossen");
        if (btnPinn != null) btnPinn.clicked += () => SetControllerMode("pinn");
        if (btnSideFans != null) btnSideFans.clicked += ToggleSideFans;
        if (btnReset != null) btnReset.clicked += ResetSimulation;
        if (btnToggleDrawer != null) btnToggleDrawer.clicked += ToggleDrawer;

        if (btnWpHover != null) btnWpHover.clicked += () => SetWaypointPreset(0f, 0f, 50f);
        if (btnWpPatrol != null) btnWpPatrol.clicked += () => SetWaypointPreset(14f, -8f, 42f);
        if (btnWpShallow != null) btnWpShallow.clicked += () => SetWaypointPreset(6f, 4f, 12f);

        if (btnCamChase != null) btnCamChase.clicked += () => SetCameraPreset(CameraOrbit.CameraPreset.Chase);
        if (btnCamCutaway != null) btnCamCutaway.clicked += () => SetCameraPreset(CameraOrbit.CameraPreset.CutawayClose);
        if (btnCamSide != null) btnCamSide.clicked += () => SetCameraPreset(CameraOrbit.CameraPreset.PortSide);
        if (btnCamBow != null) btnCamBow.clicked += () => SetCameraPreset(CameraOrbit.CameraPreset.BowSonar);
        if (btnCamTop != null) btnCamTop.clicked += () => SetCameraPreset(CameraOrbit.CameraPreset.TopDown);
        if (btnCamOrbit != null) btnCamOrbit.clicked += () => SetCameraPreset(CameraOrbit.CameraPreset.FreeOrbit);
        if (btnCamReset != null) btnCamReset.clicked += () =>
        {
            if (cameraOrbit != null) cameraOrbit.ResetCamera();
            SetCameraPreset(CameraOrbit.CameraPreset.FreeOrbit);
        };

        if (btnToggleVariant != null) btnToggleVariant.clicked += CycleModelVariant;
        if (btnToggleDvl != null) btnToggleDvl.clicked += ToggleDvlBeams;
        if (btnToggleUkf != null) btnToggleUkf.clicked += ToggleUkfMarker;
        if (btnToggleDots != null) btnToggleDots.clicked += ToggleBreadcrumbDots;
        if (btnToggleRaw != null) btnToggleRaw.clicked += ToggleRawPose;
        if (btnSceneOcean != null) btnSceneOcean.clicked += () => LoadEnvironmentScene("SampleScene");
        if (btnSceneCoastal != null) btnSceneCoastal.clicked += () => LoadEnvironmentScene("CoastalShowcase");

        // Highlight active scene button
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
        SetButtonActive(btnCamChase, preset == CameraOrbit.CameraPreset.Chase);
        SetButtonActive(btnCamCutaway, preset == CameraOrbit.CameraPreset.CutawayClose);
        SetButtonActive(btnCamSide, preset == CameraOrbit.CameraPreset.PortSide);
        SetButtonActive(btnCamBow, preset == CameraOrbit.CameraPreset.BowSonar);
        SetButtonActive(btnCamTop, preset == CameraOrbit.CameraPreset.TopDown);
        SetButtonActive(btnCamOrbit, preset == CameraOrbit.CameraPreset.FreeOrbit);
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

    private void ToggleBreadcrumbDots()
    {
        if (telemetryClient == null) return;
        telemetryClient.showBreadcrumbDots = !telemetryClient.showBreadcrumbDots;
        if (btnToggleDots != null)
        {
            btnToggleDots.text = telemetryClient.showBreadcrumbDots ? "DOTS: ON" : "DOTS: OFF";
            SetButtonActive(btnToggleDots, telemetryClient.showBreadcrumbDots);
        }
    }

    private void PushInputsToClient()
    {
        float tx = sldTargetX != null ? sldTargetX.value : 0f;
        float ty = sldTargetY != null ? sldTargetY.value : 0f;
        float tz = sldTargetZ != null ? sldTargetZ.value : 50f;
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
        if (valCurrVx != null) valCurrVx.text = $"{cvx:F2} m/s";
        if (valCurrVy != null) valCurrVy.text = $"{cvy:F2} m/s";
        if (valWaveH != null) valWaveH.text = $"{wh:F1} m";
        if (valWaveT != null) valWaveT.text = $"{wt:F1} s";
        if (valWaveDir != null) valWaveDir.text = $"{wd:F0} deg";
        if (valDistFx != null) valDistFx.text = $"{dfx:F0} / {dfy:F0} N";
        if (valTemp != null) valTemp.text = $"{temp:F1} C | {sal:F1} PSU";
        if (valDrfmFreq != null) valDrfmFreq.text = $"{freq:F1} kHz";
        if (valDrfmRange != null) valDrfmRange.text = $"{rng:F0} m";
        if (valDrfmVel != null) valDrfmVel.text = $"{vel:F1} m/s";

        if (telemetryClient != null)
        {
            telemetryClient.SetGuidanceTarget(tx, ty, tz);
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

        if (lblLatency != null)
        {
            lblLatency.text = snap.backendStepMs > 0f ? $"{snap.backendStepMs:F2} ms/step" : "-- ms/step";
        }

        if (tPos != null) tPos.text = $"{snap.nedPosition.x:F2}, {snap.nedPosition.y:F2}, {snap.nedPosition.z:F2} m";
        if (tReq != null) tReq.text = $"{snap.targetNedPosition.x:F1}, {snap.targetNedPosition.y:F1}, {snap.targetNedPosition.z:F1} m";
        float yawDeg = snap.nedEulerRad.z * Mathf.Rad2Deg;
        if (tAtt != null) tAtt.text = $"{snap.targetHeadingDeg:F1} / {yawDeg:F1} deg";
        if (tVel != null) tVel.text = $"{snap.bodyVelocity.x:F2},{snap.bodyVelocity.y:F2},{snap.bodyVelocity.z:F2} | {snap.surgeAcceleration:F2}";
        if (tRpm != null) tRpm.text = $"{snap.aftRpm:F0} RPM | {snap.saturationRatio * 100f:F0}%";
        if (tFans4 != null) tFans4.text = $"{snap.sideFanRpms.x:F0}/{snap.sideFanRpms.y:F0}/{snap.sideFanRpms.z:F0}/{snap.sideFanRpms.w:F0}";
        if (tThrust != null) tThrust.text = $"{snap.vbsVolumeM3 * 1000f:F2} L | {snap.thrustCmd.x:F0}/{snap.thrustCmd.y:F0}/{snap.thrustCmd.z:F0} N";
        if (tNdo != null) tNdo.text = $"{snap.ndoDisturbance.x:F1}, {snap.ndoDisturbance.y:F1}, {snap.ndoDisturbance.z:F1} N";

        float alt = Mathf.Max(0f, 75f - snap.nedPosition.z);
        if (tRho != null) tRho.text = $"{snap.densityRho:F1} | {snap.soundSpeed:F1} | {alt:F0}m";
        if (tDelay != null) tDelay.text = $"{snap.spoofDelay * 1000f:F1} ms | {snap.simTime:F1} s";

        // Sample sparkline history at ~12 Hz (only while active & unpaused)
        if (!snap.paused && Time.unscaledTime >= nextChartSampleTime)
        {
            nextChartSampleTime = Time.unscaledTime + 0.08f;
            histDepth[histHead] = snap.nedPosition.z;
            histTargetDepth[histHead] = snap.targetNedPosition.z;
            histThrustMag[histHead] = snap.thrustCmd.magnitude;
            histNdoMag[histHead] = snap.ndoDisturbance.magnitude;
            histHead = (histHead + 1) % HistoryCapacity;
            if (histCount < HistoryCapacity) histCount++;

            if (chartDepth != null) chartDepth.MarkDirtyRepaint();
            if (chartThrust != null) chartThrust.MarkDirtyRepaint();
        }
    }

    private void DrawDepthChart(MeshGenerationContext ctx)
    {
        DrawDualSeries(ctx, histDepth, histTargetDepth, 0f, 75f,
            new Color(0.13f, 0.85f, 1.0f, 0.95f), new Color(0.45f, 0.95f, 0.65f, 0.55f));
    }

    private void DrawThrustChart(MeshGenerationContext ctx)
    {
        DrawDualSeries(ctx, histThrustMag, histNdoMag, 0f, 250f,
            new Color(0.15f, 0.92f, 0.72f, 0.95f), new Color(0.96f, 0.65f, 0.14f, 0.90f));
    }

    private void DrawDualSeries(
        MeshGenerationContext ctx,
        float[] primary, float[] secondary,
        float minVal, float maxVal,
        Color colPrimary, Color colSecondary)
    {
        Rect r = ctx.visualElement.contentRect;
        if (r.width < 10f || r.height < 10f) return;

        var painter = ctx.painter2D;
        painter.lineCap = LineCap.Butt;
        painter.lineWidth = 1f;

        // Subtle horizontal mid-grid line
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

        PlotSeries(secondary, colSecondary, 1.4f);
        PlotSeries(primary, colPrimary, 1.9f);
    }

    private static void SetButtonActive(Button btn, bool active)
    {
        if (btn != null) btn.EnableInClassList("hud-btn--active", active);
    }
}
