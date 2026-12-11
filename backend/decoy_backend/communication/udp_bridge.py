"""Bidirectional UDP telemetry bridge between Python backend and Unity 3D frontend.

Ports:
  - 5005 (Unity -> Python): JSON control/UI command packets.
  - 5006 (Python -> Unity): 42-float (168-byte) primary 6-DOF state, UKF, NDO, DRFM & status flags.
  - 5007 (Python -> Unity): 14-float (56-byte) extended vertical-fan RPM & guidance telemetry.
"""

from __future__ import annotations

import json
import socket
import struct
from typing import TYPE_CHECKING

import numpy as np

from ..sensors.acoustic_drfm import compute_drfm_spoofing

if TYPE_CHECKING:
    from ..simulation.backend import AUVSimulationBackend


_MISSION_STATE_IDS = {
    "IDLE": 0,
    "PATH_FOLLOWING": 1,
    "APPROACH": 2,
    "CAPTURE": 3,
    "HOLD": 4,
    "RECOVERY": 5,
}


def pack_primary_telemetry(backend: AUVSimulationBackend) -> bytes:
    """Pack 42 IEEE-754 floats (168 bytes) for UDP port 5006."""
    clean_state = backend.ukf.x
    c_sound = float(backend.current_env[3])
    rho = float(backend.current_env[2])
    spoof_delay, spoof_doppler = compute_drfm_spoofing(
        backend.f_0, backend.phantom_dist, backend.phantom_vel, float(clean_state[6]), c_sound
    )
    m_state_id = _MISSION_STATE_IDS.get(backend.mission_state, 0)
    flags = float(
        (1 if backend.enable_side_fans else 0)
        | (2 if backend.envelope_exceeded else 0)
        | (4 if backend.weathervaning_active else 0)
        | (8 if backend.paused else 0)
        | (16 if backend.seabed_contact else 0)
        | (32 if backend.surface_contact else 0)
        | (64 if backend.inspection_mode else 0)
        | (128 if backend.actuator_config == "8fan" else 0)
        | ((m_state_id & 7) << 8)
        | (2048 if backend.vertical_sonar_mode else 0)
        | (4096 if backend.waypoint_clamped_safe else 0)
    )
    return struct.pack(
        "42f",
        float(backend.current_x[0]),
        float(backend.current_x[1]),
        float(backend.current_x[2]),
        float(backend.current_x[3]),
        float(backend.current_x[4]),
        float(backend.current_x[5]),
        float(backend.current_x[6]),
        float(backend.current_x[7]),
        float(spoof_delay),
        float(spoof_doppler),
        float(backend.last_tau_cmd[0]),
        float(backend.last_tau_cmd[1]),
        float(backend.last_tau_cmd[2]),
        float(clean_state[0]),
        float(clean_state[1]),
        float(clean_state[2]),
        float(backend.tau_d_hat[0]),
        float(backend.tau_d_hat[1]),
        float(backend.tau_d_hat[2]),
        float(rho),
        float(c_sound),
        float(backend.current_x[8]),
        float(backend.last_aft_rpm),
        float(backend.sim_time_s),
        float(backend.last_fins[0]),
        float(backend.last_fins[1]),
        float(backend.last_fins[2]),
        float(backend.last_fins[3]),
        float(backend.last_side_fan_rpm),
        float(backend.current_env[4]),
        float(backend.last_saturation),
        flags,
        float(backend.last_side_fan_rpms[0]),
        float(backend.last_side_fan_rpms[1]),
        float(backend.last_side_fan_rpms[2]),
        float(backend.last_side_fan_rpms[3]),
        float(backend.last_step_ms),
        float(backend.current_x[9]),
        float(backend.current_x[10]),
        float(backend.current_x[11]),
        float(backend.last_onnx_ms),
        float(backend.last_pinn_residual),
    )


def pack_extended_telemetry(backend: AUVSimulationBackend) -> bytes:
    """Pack 14 IEEE-754 floats (56 bytes) for UDP port 5007."""
    path_id = 0.0 if backend.path_mode == "waypoint" else (1.0 if backend.path_mode == "patrol" else 2.0)
    return struct.pack(
        "14f",
        float(backend.last_vert_fan_rpms[0]),
        float(backend.last_vert_fan_rpms[1]),
        float(backend.last_vert_fan_rpms[2]),
        float(backend.last_vert_fan_rpms[3]),
        float(np.degrees(backend.last_desired_heading_rad)),
        float(backend.last_cross_track_m),
        float(np.degrees(backend.last_heading_err_rad)),
        float(backend.seabed_depth_m),
        path_id,
        float(backend.path_wp_idx),
        float(len(backend.path_waypoints)),
        float(backend.target_state[0]),
        float(backend.target_state[1]),
        float(backend.target_state[2]),
    )


def drain_latest_ui_packets(sock: socket.socket, backend: AUVSimulationBackend) -> int:
    """Drain queued UDP JSON packets, preserve discrete events (reset, init_z), and apply latest."""
    latest_payload = None
    reset_seen = False
    init_z_seen = None
    count = 0
    while True:
        try:
            data, _ = sock.recvfrom(4096)
            parsed = json.loads(data.decode("utf-8"))
            if isinstance(parsed, dict):
                if parsed.get("reset_sim"):
                    reset_seen = True
                if "init_z" in parsed:
                    init_z_seen = parsed["init_z"]
                latest_payload = parsed
                count += 1
        except (BlockingIOError, ConnectionResetError):
            break
        except (UnicodeDecodeError, json.JSONDecodeError):
            continue

    if latest_payload is not None:
        if reset_seen or init_z_seen is not None:
            latest_payload = dict(latest_payload)
            if reset_seen:
                latest_payload["reset_sim"] = True
            if init_z_seen is not None and "init_z" not in latest_payload:
                latest_payload["init_z"] = init_z_seen
        backend.apply_ui_payload(latest_payload)
    return count
