using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// V3.5 6-DOF Keyboard + Hot-Plug Gamepad pilot input controller built on UnityEngine.InputSystem.
/// Reads Keyboard (WASD/QE/Space/Ctrl/Arrows/IJKL) and connected Gamepad sticks/triggers with
/// deadzones, blends cleanly with HUD manual axis sliders/buttons without overriding them to zero,
/// and prevents keyboard hijacking when editing numerical HUD fields.
/// </summary>
[DisallowMultipleComponent]
public class AUVManualInputController : MonoBehaviour
{
    [Header("References")]
    public AUV_Telemetry_Client telemetryClient;
    public AUVDashboardController dashboardController;

    [Header("Settings")]
    [Range(0.05f, 0.35f)]
    public float stickDeadzone = 0.14f;
    public bool allowAutoSwitchToManualOnInput = true;

    private float hudSurge, hudSway, hudHeave, hudRoll, hudPitch, hudYaw;
    private bool gamepadConnected = false;
    private string activeGamepadName = "None";

    public float CurrentSurge { get; private set; }
    public float CurrentSway { get; private set; }
    public float CurrentHeave { get; private set; }
    public float CurrentRoll { get; private set; }
    public float CurrentPitch { get; private set; }
    public float CurrentYaw { get; private set; }

    public string DeviceStatusLabel { get; private set; } = "Keyboard + HUD (No Gamepad)";
    public string MappingSummary =>
        "KB: W/S Surge | Q/E Sway | A/D Yaw | Space/Ctrl Heave | I/K Pitch | J/L Roll\n" +
        "PAD: L-Stick Surge/Sway | R-Stick Yaw/Pitch | RT/LT Heave | LB/RB Roll";

    void OnEnable()
    {
        if (telemetryClient == null) telemetryClient = GetComponent<AUV_Telemetry_Client>();
        if (dashboardController == null) dashboardController = FindAnyObjectByType<AUVDashboardController>();
#if ENABLE_INPUT_SYSTEM
        InputSystem.onDeviceChange += OnDeviceChanged;
        RefreshGamepadStatus();
#endif
    }

    void OnDisable()
    {
#if ENABLE_INPUT_SYSTEM
        InputSystem.onDeviceChange -= OnDeviceChanged;
#endif
    }

    public void SetHudManualAxes(float surge, float sway, float heave, float roll, float pitch, float yaw)
    {
        hudSurge = Mathf.Clamp(surge, -1f, 1f);
        hudSway = Mathf.Clamp(sway, -1f, 1f);
        hudHeave = Mathf.Clamp(heave, -1f, 1f);
        hudRoll = Mathf.Clamp(roll, -1f, 1f);
        hudPitch = Mathf.Clamp(pitch, -1f, 1f);
        hudYaw = Mathf.Clamp(yaw, -1f, 1f);
    }

#if ENABLE_INPUT_SYSTEM
    private void OnDeviceChanged(InputDevice device, InputDeviceChange change)
    {
        if (device is Gamepad)
        {
            RefreshGamepadStatus();
        }
    }

    private void RefreshGamepadStatus()
    {
        Gamepad gp = Gamepad.current;
        gamepadConnected = gp != null;
        activeGamepadName = gp != null ? gp.displayName : "None";
        DeviceStatusLabel = gamepadConnected
            ? $"Gamepad Connected: {activeGamepadName}"
            : "Keyboard + HUD (Gamepad Ready)";
    }
#endif

    void Update()
    {
        if (telemetryClient == null) return;

        float kbSurge = 0f, kbSway = 0f, kbHeave = 0f, kbRoll = 0f, kbPitch = 0f, kbYaw = 0f;
        float padSurge = 0f, padSway = 0f, padHeave = 0f, padRoll = 0f, padPitch = 0f, padYaw = 0f;

#if ENABLE_INPUT_SYSTEM
        bool textFocused = dashboardController != null && dashboardController.IsTextInputFocused;
        Keyboard kb = Keyboard.current;
        if (kb != null && !textFocused)
        {
            if (kb.wKey.isPressed) kbSurge += 1f;
            if (kb.sKey.isPressed) kbSurge -= 1f;
            if (kb.eKey.isPressed) kbSway += 1f;
            if (kb.qKey.isPressed) kbSway -= 1f;
            if (kb.dKey.isPressed) kbYaw += 1f;
            if (kb.aKey.isPressed) kbYaw -= 1f;
            // NED +Z is down: LeftCtrl dives (+1), Space ascends (-1)
            if (kb.leftCtrlKey.isPressed || kb.cKey.isPressed) kbHeave += 1f;
            if (kb.spaceKey.isPressed) kbHeave -= 1f;
            if (kb.iKey.isPressed || kb.upArrowKey.isPressed) kbPitch += 1f;
            if (kb.kKey.isPressed || kb.downArrowKey.isPressed) kbPitch -= 1f;
            if (kb.lKey.isPressed || kb.rightArrowKey.isPressed) kbRoll += 1f;
            if (kb.jKey.isPressed || kb.leftArrowKey.isPressed) kbRoll -= 1f;
        }

        Gamepad gp = Gamepad.current;
        if (gp != null)
        {
            if (!gamepadConnected) RefreshGamepadStatus();
            Vector2 ls = gp.leftStick.ReadValue();
            Vector2 rs = gp.rightStick.ReadValue();
            padSurge = ApplyDeadzone(ls.y);
            padSway = ApplyDeadzone(ls.x);
            padYaw = ApplyDeadzone(rs.x);
            padPitch = ApplyDeadzone(rs.y);
            float lt = gp.leftTrigger.ReadValue();
            float rt = gp.rightTrigger.ReadValue();
            padHeave = ApplyDeadzone(lt - rt);
            padRoll = (gp.rightShoulder.isPressed ? 1f : 0f) - (gp.leftShoulder.isPressed ? 1f : 0f);
        }
        else if (gamepadConnected)
        {
            RefreshGamepadStatus();
        }
#endif

        bool hwActive = Mathf.Abs(kbSurge) + Mathf.Abs(kbSway) + Mathf.Abs(kbHeave) +
                        Mathf.Abs(kbRoll) + Mathf.Abs(kbPitch) + Mathf.Abs(kbYaw) +
                        Mathf.Abs(padSurge) + Mathf.Abs(padSway) + Mathf.Abs(padHeave) +
                        Mathf.Abs(padRoll) + Mathf.Abs(padPitch) + Mathf.Abs(padYaw) > 0.05f;

        if (hwActive && allowAutoSwitchToManualOnInput && telemetryClient.GuidanceMode != "manual")
        {
            telemetryClient.SetGuidanceMode("manual");
            if (dashboardController != null) dashboardController.SyncGuidanceModeButtons("manual");
        }

        CurrentSurge = Mathf.Clamp(hudSurge + kbSurge + padSurge, -1f, 1f);
        CurrentSway = Mathf.Clamp(hudSway + kbSway + padSway, -1f, 1f);
        CurrentHeave = Mathf.Clamp(hudHeave + kbHeave + padHeave, -1f, 1f);
        CurrentRoll = Mathf.Clamp(hudRoll + kbRoll + padRoll, -1f, 1f);
        CurrentPitch = Mathf.Clamp(hudPitch + kbPitch + padPitch, -1f, 1f);
        CurrentYaw = Mathf.Clamp(hudYaw + kbYaw + padYaw, -1f, 1f);

        telemetryClient.SetManualControl(CurrentSurge, CurrentSway, CurrentHeave, CurrentRoll, CurrentPitch, CurrentYaw);
    }

    private float ApplyDeadzone(float v)
    {
        if (Mathf.Abs(v) < stickDeadzone) return 0f;
        return Mathf.Sign(v) * ((Mathf.Abs(v) - stickDeadzone) / (1f - stickDeadzone));
    }
}
