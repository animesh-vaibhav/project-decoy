using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// Smooth-damped orbit & inspection camera controller with FreeOrbit, Chase,
/// PortSide cutaway view, TopDown, CutawayClose, and BowSonar presets.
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
        BowSonar = 5
    }

    public Transform target;
    public float distance = 3.2f;
    public float scrollSpeed = 5.0f;
    public float orbitSpeed = 150.0f;
    public CameraPreset activePreset = CameraPreset.FreeOrbit;

    private float yaw = 118.0f;   // Frame three-quarter Port Cutaway (-X/+Z) cleanly on start
    private float pitch = 11.0f;
    private float desiredDistance = 3.2f;
    private float yawVel = 0f;
    private float pitchVel = 0f;
    private float distVel = 0f;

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
        switch (preset)
        {
            case CameraPreset.PortSide:
                desiredDistance = 3.6f;
                break;
            case CameraPreset.CutawayClose:
                desiredDistance = 2.45f;
                break;
            case CameraPreset.BowSonar:
                desiredDistance = 2.65f;
                break;
            case CameraPreset.TopDown:
                desiredDistance = 12.0f;
                break;
            case CameraPreset.Chase:
                desiredDistance = 4.6f;
                break;
            default:
                desiredDistance = Mathf.Clamp(distance, 2.2f, 16f);
                break;
        }
    }

    public void ResetCamera()
    {
        activePreset = CameraPreset.FreeOrbit;
        yaw = 118f;
        pitch = 11f;
        desiredDistance = 3.2f;
    }

    void LateUpdate()
    {
        if (target == null) return;

        bool rightDragging = false;
        float mouseDeltaX = 0f;
        float mouseDeltaY = 0f;
        float scrollDelta = 0f;

#if ENABLE_INPUT_SYSTEM
        Mouse mouse = Mouse.current;
        if (mouse != null)
        {
            rightDragging = mouse.rightButton.isPressed;
            if (rightDragging)
            {
                Vector2 delta = mouse.delta.ReadValue();
                mouseDeltaX = delta.x * 0.1f;
                mouseDeltaY = delta.y * 0.1f;
            }
            scrollDelta = mouse.scroll.ReadValue().y * 0.01f;
        }
#else
        rightDragging = Input.GetMouseButton(1);
        if (rightDragging)
        {
            mouseDeltaX = Input.GetAxis("Mouse X");
            mouseDeltaY = Input.GetAxis("Mouse Y");
        }
        scrollDelta = Input.GetAxis("Mouse ScrollWheel");
#endif

        if (rightDragging)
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

        distance = Mathf.SmoothDamp(distance, desiredDistance, ref distVel, 0.14f);

        float smoothT = 0.18f;
        if (activePreset == CameraPreset.Chase)
        {
            yaw = Mathf.SmoothDampAngle(yaw, target.eulerAngles.y + 18f, ref yawVel, smoothT);
            pitch = Mathf.SmoothDamp(pitch, 14f, ref pitchVel, smoothT);
        }
        else if (activePreset == CameraPreset.PortSide)
        {
            // Camera at -X looks +X directly onto Port (-X) Cutaway Bay!
            yaw = Mathf.SmoothDampAngle(yaw, target.eulerAngles.y + 90f, ref yawVel, smoothT);
            pitch = Mathf.SmoothDamp(pitch, 6f, ref pitchVel, smoothT);
        }
        else if (activePreset == CameraPreset.CutawayClose)
        {
            // Three-quarter Port Bow view framing all 6 zones cleanly
            yaw = Mathf.SmoothDampAngle(yaw, target.eulerAngles.y + 118f, ref yawVel, smoothT);
            pitch = Mathf.SmoothDamp(pitch, 11f, ref pitchVel, smoothT);
        }
        else if (activePreset == CameraPreset.BowSonar)
        {
            // Nose-quarter framing Rho-C Dome & external hydrophones
            yaw = Mathf.SmoothDampAngle(yaw, target.eulerAngles.y + 148f, ref yawVel, smoothT);
            pitch = Mathf.SmoothDamp(pitch, 8f, ref pitchVel, smoothT);
        }
        else if (activePreset == CameraPreset.TopDown)
        {
            yaw = Mathf.SmoothDampAngle(yaw, target.eulerAngles.y, ref yawVel, smoothT);
            pitch = Mathf.SmoothDamp(pitch, 78f, ref pitchVel, smoothT);
        }

        Quaternion rotation = Quaternion.Euler(pitch, yaw, 0f);
        Vector3 position = rotation * new Vector3(0.0f, 0.0f, -distance) + target.position;

        transform.rotation = rotation;
        transform.position = position;
    }
}
