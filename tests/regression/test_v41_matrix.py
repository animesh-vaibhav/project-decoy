import os
import sys
import time
import numpy as np
import pytest

PROJECT_ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
if PROJECT_ROOT not in sys.path:
    sys.path.insert(0, PROJECT_ROOT)

from decoy_backend.configuration import parameters as params
from decoy_backend.physics import fossen_dynamics as fossen
from decoy_backend.physics import math_utils, propulsion
from decoy_backend.simulation.backend import AUVSimulationBackend
SEABED_CLEARANCE_M = params.SEABED_CLEARANCE_M


@pytest.mark.parametrize("terrain_cfg", [
    {"seabed_depth_m": 4.8, "terrain_mode": "flat", "init_z": 2.4, "target_z": 4.6, "path_mode": "survey"},
    {"seabed_depth_m": 11.0, "terrain_mode": "flat", "init_z": 4.5, "target_z": 10.8, "path_mode": "patrol"},
    {"seabed_depth_m": 10.5, "terrain_mode": "sloping", "terrain_slope_n": -0.14, "init_z": 4.5, "target_z": 9.8, "path_mode": "patrol"},
    {"seabed_depth_m": 11.0, "terrain_mode": "uneven", "init_z": 4.5, "target_z": 10.5, "path_mode": "survey"},
])
def test_v41_shallow_navigation_terrain_and_reef_clearance(terrain_cfg):
    """Shallow, very shallow, sloping, and uneven seabeds never scrape floor in Patrol/Survey."""
    be = AUVSimulationBackend(dt=0.05, enable_onnx_diag=False)
    be.apply_ui_payload(terrain_cfg)
    assert be.waypoint_clamped_safe is True
    hits = 0
    for _ in range(360):
        be.step(add_sensor_noise=True)
        if be.seabed_contact:
            hits += 1
        local_sb = be.evaluate_seabed_depth(float(be.current_x[0]), float(be.current_x[1]))
        assert be.current_x[2] < local_sb - 0.55
    assert hits == 0

    # Reef column obstacle avoidance check on coastal boulder (5.4, -6.2)
    be_obs = AUVSimulationBackend(dt=0.05, enable_onnx_diag=False)
    be_obs.apply_ui_payload({"seabed_depth_m": 11.0, "target_x": 5.4, "target_y": -6.2, "target_z": 4.5})
    assert be_obs.waypoint_clamped_safe is True
    assert np.hypot(be_obs.target_state[0] - 5.4, be_obs.target_state[1] + 6.2) >= 2.0


@pytest.mark.parametrize("mode", ["fossen", "pinn"])
def test_v41_shallow_storm_recovery_and_current_reversal(mode):
    """Both Fossen and PINN transit against 1.43 m/s shallow storm + survive sudden current reversal."""
    be = AUVSimulationBackend(dt=0.05, controller_mode=mode, enable_onnx_diag=(mode == "pinn"))
    be.apply_ui_payload({
        "seabed_depth_m": 11.0,
        "init_z": 4.5,
        "target_x": 16.0,
        "target_y": -8.0,
        "target_z": 4.5,
        "current_vx": -1.10,
        "current_vy": 0.75,
        "wave_height": 2.8,
        "wave_period": 5.2,
    })
    for _ in range(520):
        be.step(add_sensor_noise=True)
    assert np.linalg.norm(be.current_x[0:3] - np.array([16.0, -8.0, 4.5])) < 2.2
    assert np.max(np.abs(np.rad2deg(be.current_x[3:5]))) < 35.0
    assert be.seabed_contact is False

    # Sudden current reversal & drop back to moderate sea
    be.apply_ui_payload({"current_vx": 0.90, "current_vy": -0.60, "wave_height": 1.0})
    for _ in range(320):
        be.step(add_sensor_noise=True)
    assert np.linalg.norm(be.current_x[0:3] - np.array([16.0, -8.0, 4.5])) < 0.90
    assert abs(float(np.rad2deg(be.current_x[3]))) < 10.0


def test_v41_symmetrical_eight_thrusters_and_mass_preservation():
    """Dry mass preserved at 165 kg; 4x90-deg x 2 thrusters achieve balanced full-rank conditioning."""
    assert params.MASS_DRY == pytest.approx(165.0)
    all_pos = np.vstack([propulsion.SIDE_FAN_POSITIONS, propulsion.VERT_FAN_POSITIONS])
    assert all_pos.shape == (8, 3)
    assert np.allclose(np.mean(all_pos, axis=0), 0.0, atol=1e-9)
    B8 = propulsion.B_EIGHT_THRUSTERS
    B9 = np.column_stack([np.array([1.0, 0.0, 0.0, 0.0, 0.0, 0.0]), B8])
    assert np.linalg.matrix_rank(B9) == 6
    assert np.linalg.cond(B9) < 3.0

    # Actuator-limited 4fan fallback remains stable when 4V fans disabled
    be_4 = AUVSimulationBackend(dt=0.05, enable_onnx_diag=False)
    be_4.apply_ui_payload({"actuator_config": "4fan", "target_x": 6.0, "target_y": 3.0, "target_z": 48.0})
    for _ in range(300):
        be_4.step(add_sensor_noise=False)
    assert np.linalg.norm(be_4.current_x[0:2] - np.array([6.0, 3.0])) < 0.8


@pytest.mark.parametrize("mode", ["fossen", "pinn"])
def test_v41_vertical_sonar_up_maneuver_and_translation(mode):
    """Quaternion kinematics reach +90 deg sonar-up orientation smoothly and translate horizontally."""
    be = AUVSimulationBackend(dt=0.05, controller_mode=mode, enable_onnx_diag=(mode == "pinn"))
    be.wave_height = 0.25
    be.apply_ui_payload({"vertical_sonar_mode": True, "target_x": 3.0, "target_y": -2.0, "target_z": 46.0})
    for _ in range(360):
        be.step(add_sensor_noise=True)
    # Check physical +X body unit vector points earth upward (-Z_NED >= 0.96 => within ~16 deg of vertical)
    R_bn = math_utils.quat_to_rot(be.q_bn)
    nose_ned_z = float(R_bn[2, 0])
    assert nose_ned_z < -0.96
    assert np.linalg.norm(be.current_x[0:3] - np.array([3.0, -2.0, 46.0])) < 0.70
    assert np.all(np.isfinite(be.current_x))


@pytest.mark.parametrize("target_xyz", [
    (-16.0, 0.0, 50.0),   # Directly behind vehicle
    (0.0, 0.0, 14.0),     # Directly above vehicle
    (0.0, 0.0, 88.0),     # Deep target below (with seabed=120m)
    (0.3, -0.2, 50.1),    # Very close target
    (28.0, -22.0, 44.0),  # Distant target
])
def test_v41_extreme_target_geometries(target_xyz):
    """Targets behind, above, below, very close, and distant settle reliably without oscillation."""
    be = AUVSimulationBackend(dt=0.05, enable_onnx_diag=False)
    be.apply_ui_payload({"seabed_depth_m": 120.0, "wave_height": 0.4})
    be.apply_ui_payload({"target_x": target_xyz[0], "target_y": target_xyz[1], "target_z": target_xyz[2]})
    steps = 650 if abs(target_xyz[0]) > 20.0 or abs(target_xyz[2] - 50.0) > 30.0 else 450
    for _ in range(steps):
        be.step(add_sensor_noise=True)
    assert np.linalg.norm(be.current_x[0:3] - np.array(target_xyz)) < 1.0


def test_v41_high_initial_vel_large_yaw_err_and_resets():
    """Handles initial velocity spike, 175 deg orientation reversal, and repeated UI resets."""
    be = AUVSimulationBackend(dt=0.05, enable_onnx_diag=True)
    be.current_x[5] = np.radians(175.0)
    be.q_bn = math_utils.euler_to_quat(0.0, 0.0, float(be.current_x[5]))
    be.current_x[6] = 2.4
    be.current_x[7] = -1.1
    be.apply_ui_payload({"target_x": 8.0, "target_y": 4.0, "target_z": 48.0})
    for _ in range(420):
        be.step(add_sensor_noise=True)
    assert np.linalg.norm(be.current_x[0:3] - np.array([8.0, 4.0, 48.0])) < 0.70

    # Repeated reset & mode switching stability
    for m in ("pinn", "fossen", "pinn"):
        be.apply_ui_payload({"reset_sim": True, "controller_mode": m, "guidance_mode": "position"})
        for _ in range(25):
            be.step(add_sensor_noise=True)
        assert np.all(np.isfinite(be.current_x))
        assert abs(be.current_x[2] - 50.0) < 0.2


def test_v41_onnx_latency_and_fallback_resilience():
    """PINN ONNX runs well under 5 ms/step on CPU and falls back cleanly if ONNX disabled."""
    be_pinn = AUVSimulationBackend(dt=0.05, controller_mode="pinn", enable_onnx_diag=True)
    if be_pinn.ort_session is not None:
        onnx_times = []
        for _ in range(100):
            be_pinn.step(add_sensor_noise=True)
            onnx_times.append(be_pinn.last_onnx_ms)
        assert float(np.mean(onnx_times)) < 5.0

    # Simulated fallback if ort_session is unavailable
    be_fallback = AUVSimulationBackend(dt=0.05, controller_mode="pinn", enable_onnx_diag=False)
    be_fallback.ort_session = None
    for _ in range(50):
        be_fallback.step(add_sensor_noise=True)
    assert np.all(np.isfinite(be_fallback.current_x))
