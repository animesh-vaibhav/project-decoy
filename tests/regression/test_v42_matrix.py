import os
import sys
import numpy as np
import pytest

PROJECT_ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
if PROJECT_ROOT not in sys.path:
    sys.path.insert(0, PROJECT_ROOT)

from decoy_backend.physics import fossen_dynamics as fossen
from decoy_backend.physics import math_utils
from decoy_backend.simulation.backend import AUVSimulationBackend


@pytest.mark.parametrize("path_mode", ["patrol", "survey"])
def test_v42_bounded_patrol_and_survey_under_20hz_heartbeat(path_mode):
    """Patrol/Survey waypoints stay strictly inside map bounds under repeated 20 Hz Unity UDP heartbeats."""
    be = AUVSimulationBackend(dt=0.05, enable_onnx_diag=False)
    be.apply_ui_payload({
        "seabed_depth_m": 11.0,
        "init_z": 4.5,
        "path_mode": path_mode,
        "target_x": 0.0,
        "target_y": 0.0,
        "target_z": 4.5,
        "terrain_mode": "flat",
    })
    max_coord = 0.0
    visited = set()
    steps = 1600 if path_mode == "survey" else 900
    for _ in range(steps):
        # Mirror Unity SendInteractiveData() sending static UI state every tick
        be.apply_ui_payload({
            "seabed_depth_m": 11.0,
            "path_mode": path_mode,
            "target_x": 0.0,
            "target_y": 0.0,
            "target_z": 4.5,
            "terrain_mode": "flat",
        })
        be.step(add_sensor_noise=True)
        max_coord = max(max_coord, float(np.max(np.abs(be.target_state[0:2]))), float(np.max(np.abs(be.current_x[0:2]))))
        visited.add(be.path_wp_idx)
        # Ensure natural reef clearance along legs
        for rx, ry, rad in be.COASTAL_ROCKS:
            assert np.hypot(be.current_x[0] - rx, be.current_x[1] - ry) >= rad - 0.15

    assert max_coord <= be.MAP_BOUND_XY + 0.5
    assert len(visited) >= 3
    if path_mode == "survey":
        assert be.path_completed is True
        assert be.mission_state in ("CAPTURE", "HOLD")


@pytest.mark.parametrize("z_target", [14.0, 82.0, 49.4, 50.6])
def test_v42_vertical_approach_and_arrival_zero_jump(z_target):
    """Vertical ascending, descending, and small-step trims arrive smoothly without threshold force spikes."""
    be = AUVSimulationBackend(dt=0.05, controller_mode="fossen", enable_onnx_diag=False)
    be.apply_ui_payload({"seabed_depth_m": 120.0, "wave_height": 0.0, "target_z": z_target})
    max_dtauz = 0.0
    prev_tz = float(be.last_tau_cmd[2])
    steps = 650 if abs(z_target - 50.0) > 25.0 else 250
    for i in range(steps):
        be.step(add_sensor_noise=True)
        if i > 4:
            max_dtauz = max(max_dtauz, abs(float(be.last_tau_cmd[2]) - prev_tz))
        prev_tz = float(be.last_tau_cmd[2])
    assert max_dtauz < 30.0
    assert abs(float(be.current_x[2]) - z_target) < 0.25


@pytest.mark.parametrize("mode", ["fossen", "pinn"])
def test_v42_vertical_sonar_up_zero_recalibration_and_clean_exit(mode):
    """Becoming vertically oriented (+90 deg) and returning to horizontal stays free of UKF/Euler jumps."""
    be = AUVSimulationBackend(dt=0.05, controller_mode=mode, enable_onnx_diag=(mode == "pinn"))
    be.apply_ui_payload({"init_z": 20.0, "target_z": 20.0, "vertical_sonar_mode": True})
    z_hold_vals = []
    max_dtaux = 0.0
    prev_tx = 0.0
    for i in range(360):
        be.step(add_sensor_noise=True)
        if i >= 120:
            z_hold_vals.append(float(be.current_x[2]))
            max_dtaux = max(max_dtaux, abs(float(be.last_tau_cmd[0]) - prev_tx))
        prev_tx = float(be.last_tau_cmd[0])

    R = math_utils.quat_to_rot(be.q_bn)
    assert R[2, 0] < -0.992
    assert max(z_hold_vals) - min(z_hold_vals) < 0.35
    assert max_dtaux < 40.0

    # Clean exit back to horizontal
    be.apply_ui_payload({"vertical_sonar_mode": False})
    for _ in range(200):
        be.step(add_sensor_noise=True)
    assert abs(float(np.rad2deg(be.current_x[4]))) < 5.0
    assert abs(float(be.current_x[2]) - 20.0) < 0.35
