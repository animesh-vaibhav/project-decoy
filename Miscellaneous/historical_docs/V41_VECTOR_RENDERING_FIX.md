# V4.1 XYZ Vector & Telemetry Jitter Resolution

**Files**: [AUV_Telemetry_Client.cs](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/animesh%20vaibhav/decoy/Assets/AUV_Telemetry_Client.cs), [SimulationSessionManager.cs](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project decoy/animesh vaibhav/decoy/Assets/Scripts/SimulationSessionManager.cs)

---

## Root Cause
1. Python streams UDP `42f` packets at **`20 Hz` (`50 ms`)**, whereas Unity renders at **`~60–70 FPS` (`14–17 ms`)**. With `useRawPose = true`, `transform.position` updated once every `3–4` Unity frames, making the hull and `Axis_North/East/Down`, `Vec_Velocity`, and `Vec_NDO_Dist` step visibly every `50 ms`.
2. `SimulationSessionManager.UpdateEngineeringOverlays()` executed in `Update()`, creating `1`-frame execution-order flicker against `AUV_Telemetry_Client.Update()`.

## Engineering Fix
- **Timestamp-Aware Interval Progression**: `ReceiveData()` stores `(prevPhysicalPosition, prevPhysicalRotation, prevPacketUtcTicks)` and `(physicalPosition, physicalRotation, lastPacketUtcTicks)`. When `!useRawPose` (`POSE: INTERP` default), `Update()` progresses smoothly across the measured inter-packet interval (`alpha = elapsed / pktInterval`) at full `60+ Hz` without distorting or masking raw physical oscillations (`TelemetrySnapshot.nedPosition` stays raw un-smoothed). Toggling `POSE: RAW 20Hz` exposes discrete raw packets on demand.
- **Frame Synchronization**: Moved `UpdateEngineeringOverlays()` into `SimulationSessionManager.LateUpdate()` so world triads, velocity arrows, and camera follow the exact finalized render transform every frame.
