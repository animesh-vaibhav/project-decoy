using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// Stage 2 V3.4 smooth-damped multi-mode simulation camera supporting:
/// FreeOrbit, Chase, PortSide, TopDown, CutawayClose, BowSonar, Rear, Underwater,
/// middle-mouse / Shift+RMB panning, scroll zoom, and Focus/Reset.
/// </summary>
public class CameraOrbit : MonoBehaviour
{
    public enum CameraPreset
    {
        FreeOrbit = 0,
        Chase = 1,
        PortSide = 2,
        TopDown = 3,
        CutawayClose = 4,
        BowSonar = 5,
        Rear = 6,
        Underwater = 7
    }

    public Transform target;
    public float distance = 3.2f;
    public float scrollSpeed = 4.5f;
    public float orbitSpeed = 150.0f;
    public float panSpeed = 0.012f;
    public CameraPreset activePreset = CameraPreset.FreeOrbit;

    private float yaw = 118.0f;
    private float pitch = 11.0f;
    private float desiredDistance = 3.2f;
    private Vector3 panOffset = Vector3.zero;
    private Vector3 currentPanOffset = Vector3.zero;

    private float yawVel = 0f;
    private float pitchVel = 0f;
    private float distVel = 0f;
    private Vector3 panVel = Vector3.zero;

    void Start()
    {
        Vector3 angles = transform.eulerAngles;
        yaw = angles.y;
        pitch = angles.x > 180f ? angles.x - 360f : angles.x;
        desiredDistance = distance;
        if (Mathf.Abs(yaw) < 0.01f && Mathf.Abs(pitch - 15f) < 1f)
        {
            yaw = 118f;
            pitch = 11f;
        }
    }

    public void SetPreset(CameraPreset preset)
    {
        activePreset = preset;
        panOffset = Vector3.zero;
        switch (preset)
        {
            case CameraPreset.PortSide:
                desiredDistance = 3.6f;
                break;
            case CameraPreset.CutawayClose:
                desiredDistance = 2.45f;
                break;
            case CameraPreset.BowSonar:
                desiredDistance = 2.60f;
                break;
            case CameraPreset.Rear:
                desiredDistance = 2.85f;
                break;
            case CameraPreset.Underwater:
                desiredDistance = 3.50f;
                break;
            case CameraPreset.TopDown:
                desiredDistance = 12.0f;
                break;
            case CameraPreset.Chase:
                desiredDistance = 4.5f;
                break;
            default:
                desiredDistance = Mathf.Clamp(distance, 1.8f, 16f);
                break;
        }
    }

    public void FocusVehicle()
    {
        panOffset = Vector3.zero;
        desiredDistance = Mathf.Clamp(desiredDistance, 2.0f, 5.0f);
    }

    public void ResetCamera()
    {
        activePreset = CameraPreset.FreeOrbit;
        yaw = 118f;
        pitch = 11f;
        desiredDistance = 3.2f;
        panOffset = Vector3.zero;
    }

    void LateUpdate()
    {
        if (target == null) return;

        bool rightDragging = false;
        bool middleDragging = false;
        bool shiftHeld = false;
        float mouseDeltaX = 0f;
        float mouseDeltaY = 0f;
        float scrollDelta = 0f;

#if ENABLE_INPUT_SYSTEM
        Mouse mouse = Mouse.current;
        Keyboard kb = Keyboard.current;
        shiftHeld = kb != null && (kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed);
        if (mouse != null)
        {
            rightDragging = mouse.rightButton.isPressed;
            middleDragging = mouse.middleButton.isPressed;
            if (rightDragging || middleDragging)
            {
                Vector2 delta = mouse.delta.ReadValue();
                mouseDeltaX = delta.x * 0.1f;
                mouseDeltaY = delta.y * 0.1f;
            }
            scrollDelta = mouse.scroll.ReadValue().y * 0.01f;
        }
#else
        shiftHeld = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
        rightDragging = Input.GetMouseButton(1);
        middleDragging = Input.GetMouseButton(2);
        if (rightDragging || middleDragging)
        {
            mouseDeltaX = Input.GetAxis("Mouse X");
            mouseDeltaY = Input.GetAxis("Mouse Y");
        }
        scrollDelta = Input.GetAxis("Mouse ScrollWheel");
#endif

        if (middleDragging || (rightDragging && shiftHeld))
        {
            Vector3 panStep = (-transform.right * mouseDeltaX - transform.up * mouseDeltaY) * (panSpeed * Mathf.Max(1.0f, distance));
            panOffset = Vector3.ClampMagnitude(panOffset + panStep, 6.0f);
        }
        else if (rightDragging)
        {
            activePreset = CameraPreset.FreeOrbit;
            yaw += mouseDeltaX * orbitSpeed * 0.02f;
            pitch -= mouseDeltaY * orbitSpeed * 0.02f;
            pitch = Mathf.Clamp(pitch, -80f, 80f);
        }

        if (Mathf.Abs(scrollDelta) > 0.0001f)
        {
            desiredDistance -= scrollDelta * scrollSpeed;
            desiredDistance = Mathf.Clamp(desiredDistance, 1.2f, 45f);
        }

        distance = Mathf.SmoothDamp(distance, desiredDistance, ref distVel, 0.11f);
        currentPanOffset = Vector3.SmoothDamp(currentPanOffset, panOffset, ref panVel, 0.10f);

        float smoothT = 0.13f;
        if (activePreset == CameraPreset.Chase)
        {
            yaw = Mathf.SmoothDampAngle(yaw, target.eulerAngles.y + 18f, ref yawVel, smoothT);
            pitch = Mathf.SmoothDamp(pitch, 14f, ref pitchVel, smoothT);
        }
        else if (activePreset == CameraPreset.PortSide)
        {
            yaw = Mathf.SmoothDampAngle(yaw, target.eulerAngles.y + 90f, ref yawVel, smoothT);
            pitch = Mathf.SmoothDamp(pitch, 6f, ref pitchVel, smoothT);
        }
        else if (activePreset == CameraPreset.CutawayClose)
        {
            yaw = Mathf.SmoothDampAngle(yaw, target.eulerAngles.y + 118f, ref yawVel, smoothT);
            pitch = Mathf.SmoothDamp(pitch, 11f, ref pitchVel, smoothT);
        }
        else if (activePreset == CameraPreset.BowSonar)
        {
            yaw = Mathf.SmoothDampAngle(yaw, target.eulerAngles.y + 148f, ref yawVel, smoothT);
            pitch = Mathf.SmoothDamp(pitch, 8f, ref pitchVel, smoothT);
        }
        else if (activePreset == CameraPreset.Rear)
        {
            yaw = Mathf.SmoothDampAngle(yaw, target.eulerAngles.y + 12f, ref yawVel, smoothT);
            pitch = Mathf.SmoothDamp(pitch, 10f, ref pitchVel, smoothT);
        }
        else if (activePreset == CameraPreset.Underwater)
        {
            yaw = Mathf.SmoothDampAngle(yaw, target.eulerAngles.y + 110f, ref yawVel, smoothT);
            pitch = Mathf.SmoothDamp(pitch, -14f, ref pitchVel, smoothT);
        }
        else if (activePreset == CameraPreset.TopDown)
        {
            yaw = Mathf.SmoothDampAngle(yaw, target.eulerAngles.y, ref yawVel, smoothT);
            pitch = Mathf.SmoothDamp(pitch, 78f, ref pitchVel, smoothT);
        }

        Quaternion rotation = Quaternion.Euler(pitch, yaw, 0f);
        Vector3 focus = target.position + currentPanOffset;
        Vector3 position = rotation * new Vector3(0.0f, 0.0f, -distance) + focus;

        transform.rotation = rotation;
        transform.position = position;
    }
}
