using UnityEngine;
using UnityEngine.SceneManagement;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// V3.8 Lightweight runtime diagnostic overlay (toggle with F2).
/// Displays genuine live communication, control, physics, Unity transform, and ONNX status
/// without fabricating connection or green readiness states.
/// </summary>
[DisallowMultipleComponent]
public class V38DiagnosticHUD : MonoBehaviour
{
    public bool showOverlay = true;

    private AUV_Telemetry_Client telemetryClient;
    private AUVDashboardController dashboardController;
    private AUVManualInputController manualController;
    private AUVVisualRig visualRig;
    private Rigidbody cachedRb;
    private Texture2D bgTex;
    private GUIStyle boxStyle;
    private GUIStyle headerStyle;
    private GUIStyle labelStyle;
    private GUIStyle warnStyle;
    private GUIStyle okStyle;

    void Awake()
    {
        telemetryClient = GetComponent<AUV_Telemetry_Client>();
        visualRig = GetComponent<AUVVisualRig>();
        manualController = GetComponent<AUVManualInputController>();
        cachedRb = GetComponent<Rigidbody>();
    }

    void Update()
    {
#if ENABLE_INPUT_SYSTEM
        if (Keyboard.current != null && Keyboard.current.f2Key.wasPressedThisFrame)
        {
            showOverlay = !showOverlay;
        }
#endif
    }

    private void EnsureStyles()
    {
        if (boxStyle != null) return;
        bgTex = new Texture2D(1, 1);
        bgTex.SetPixel(0, 0, new Color(0.08f, 0.09f, 0.11f, 0.80f));
        bgTex.Apply();

        boxStyle = new GUIStyle(GUI.skin.box);
        boxStyle.normal.background = bgTex;
        boxStyle.padding = new RectOffset(10, 10, 8, 8);

        headerStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 11,
            fontStyle = FontStyle.Bold,
            normal = { textColor = new Color(0.96f, 0.96f, 0.97f) }
        };
        labelStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 10,
            normal = { textColor = new Color(0.80f, 0.82f, 0.86f) }
        };
        okStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 10,
            fontStyle = FontStyle.Bold,
            normal = { textColor = new Color(0.35f, 0.83f, 0.60f) }
        };
        warnStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 10,
            fontStyle = FontStyle.Bold,
            normal = { textColor = new Color(0.90f, 0.42f, 0.46f) }
        };
    }

    void OnGUI()
    {
        if (!showOverlay || telemetryClient == null) return;
        EnsureStyles();

        if (dashboardController == null) dashboardController = FindAnyObjectByType<AUVDashboardController>();
        var s = telemetryClient.GetSnapshot();

        float w = 440f;
        float h = 236f;
        float x = (Screen.width - w) * 0.5f;
        float y = Screen.height - h - 10f;

        GUILayout.BeginArea(new Rect(x, y, w, h), boxStyle);
        GUILayout.Label($"V4.2 DIAGNOSTIC HUD [F2] | Scene: {SceneManager.GetActiveScene().name}", headerStyle);

        string ageStr = s.lastPacketAgeSec >= 0f ? $"{s.lastPacketAgeSec * 1000f:F0}ms" : "NEVER";
        GUIStyle connStyle = s.connected ? okStyle : warnStyle;
        GUILayout.Label(
            $"COMM: {(s.connected ? "RX/TX OK" : "DISCONNECTED")} | Tx={s.packetsSent} ({s.lastSentBytes}B) Rx={s.packetsReceived} ({s.lastPacketBytes}B) Age={ageStr} Err={s.invalidPackets}/{s.parseErrors}/{s.sendErrors}",
            connStyle);

        GUILayout.Label(
            $"CTRL: Mode={s.guidanceMode}/{s.controllerMode} | ReqNED=({s.targetNedPosition.x:F1},{s.targetNedPosition.y:F1},{s.targetNedPosition.z:F1}) | ActNED=({s.nedPosition.x:F2},{s.nedPosition.y:F2},{s.nedPosition.z:F2})",
            labelStyle);

        GUILayout.Label(
            $"ATT: ReqRPY=({telemetryClient.TargetRollDeg:F0},{telemetryClient.TargetPitchDeg:F0},{telemetryClient.TargetYawDeg:F0})d | ActRPY=({s.nedEulerRad.x * Mathf.Rad2Deg:F1},{s.nedEulerRad.y * Mathf.Rad2Deg:F1},{s.nedEulerRad.z * Mathf.Rad2Deg:F1})d",
            labelStyle);

        GUILayout.Label(
            $"PHYS: Tau=({s.thrustCmd.x:F1},{s.thrustCmd.y:F1},{s.thrustCmd.z:F1})N | Prop={s.aftRpm:F0}RPM Fans=({s.sideFanRpms.x:F0},{s.sideFanRpms.y:F0}) Sat={s.saturationRatio * 100f:F0}% Hz={s.packetRateHz:F1}",
            labelStyle);

        string rbInfo = cachedRb != null ? $"RB@{cachedRb.position:F2} kin={cachedRb.isKinematic}" : "NoRB(Direct)";
        Vector3 tp = transform.position;
        GUILayout.Label(
            $"UNITY: Obj={gameObject.name} Pos=({tp.x:F2},{tp.y:F2},{tp.z:F2}) {rbInfo}",
            labelStyle);

        GUILayout.Label(
            $"COMP: TC={telemetryClient.enabled} Rig={(visualRig != null && visualRig.enabled)} Man={(manualController != null && manualController.enabled)} HUD={(dashboardController != null && dashboardController.enabled)} FPS={1f / Mathf.Max(0.001f, Time.unscaledDeltaTime):F0}",
            labelStyle);

        string onnxState = s.controllerMode == "pinn"
            ? (s.onnxInferenceMs > 0f ? $"ACTIVE ({s.onnxInferenceMs:F2}ms res={s.pinnResidualNorm:F3})" : "REQUESTED (0ms/NotRun)")
            : "STANDBY (fossen mode active)";
        GUILayout.Label($"MODEL: {onnxState} | BackendStep={s.backendStepMs:F2}ms", labelStyle);

        GUILayout.EndArea();
    }

    void OnDestroy()
    {
        if (bgTex != null)
        {
            Destroy(bgTex);
            bgTex = null;
        }
    }
}
