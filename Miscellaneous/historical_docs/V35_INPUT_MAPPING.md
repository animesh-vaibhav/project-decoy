# V3.5 Input & Controller Mapping

Implemented in [AUVManualInputController.cs](../animesh%20vaibhav/decoy/Assets/Scripts/AUVManualInputController.cs) (`UnityEngine.InputSystem`) and [CameraOrbit.cs](../animesh%20vaibhav/decoy/Assets/CameraOrbit.cs).

## Keyboard Pilot Controls (6-DOF)
*Automatically disabled when typing inside HUD `FloatField` boxes (`AUVDashboardController.IsTextInputFocused`). Non-zero input auto-arms `manual` guidance mode.*

| Axis (NED Body) | Positive (+) | Negative (-) | Physical Actuation |
| :--- | :--- | :--- | :--- |
| **Surge** (`manual_surge`) | `W` (Forward) | `S` (Reverse) | Main aft Kort propeller |
| **Sway** (`manual_sway`) | `E` (Starboard) | `Q` (Port) | Tunnel thruster + 4x side ducted fans |
| **Yaw** (`manual_yaw`) | `D` (Turn Right) | `A` (Turn Left) | Differential fore/aft fans + Kort/X-fins |
| **Heave** (`manual_heave`) | `LeftCtrl` / `C` (Dive) | `Space` (Ascend) | Variable Buoyancy System (VBS) + heave trim |
| **Pitch** (`manual_pitch`) | `I` / `UpArrow` | `K` / `DownArrow` | X-stern pitch differential (`d1+d2-d3-d4`) |
| **Roll** (`manual_roll`) | `L` / `RightArrow` | `J` / `LeftArrow` | X-stern roll differential (`d1-d2+d3-d4`) |

## Gamepad / Controller Mapping (Hot-Plug Ready)
`InputSystem.onDeviceChange` monitors live connect/disconnect events (`0.14` stick deadzone):
- **Left Stick Y / X**: Surge / Sway
- **Right Stick X / Y**: Yaw / Pitch
- **RT / LT Triggers**: Ascend / Dive (`LT - RT` mapped to NED heave)
- **RB / LB Bumpers**: Roll Right / Left

## Camera & Presentation Controls
- **RMB Drag**: Orbit yaw/pitch around AUV or panned focus point
- **MMB Drag / Shift+RMB**: Screen-space pan (`Focus` button re-centers)
- **Mouse Wheel**: Smooth zoom
- **`F1`**: Toggle Presentation Mode (hides HUD drawers & engineering vectors)
