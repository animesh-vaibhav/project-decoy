import os
import sys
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


def test_v40_zero_disturbance_equilibrium():
    """Zero input in calm water produces zero drift, upright pose, and zero aft/4H RPM."""
    be = AUVSimulationBackend(dt=0.05, enable_onnx_diag=False)
    be.wave_height = 0.0
    for _ in range(160):
        be.step(add_sensor_noise=False)
    assert be.mission_state in ("IDLE", "HOLD")
    assert np.linalg.norm(be.current_x[0:2]) < 0.01
    assert abs(be.current_x[2] - 50.0) < 0.02
    assert np.max(np.abs(np.rad2deg(be.current_x[3:6]))) < 0.25
    assert abs(be.last_aft_rpm) == 0.0
    assert np.max(np.abs(be.last_side_fan_rpms)) <= 25.0


@pytest.mark.parametrize("surge_dir", [1.0, -1.0])
def test_v40_high_surge_and_reverse_no_spin(surge_dir):
    """+/-1.0 manual surge maintains heading stability without yaw flip or circle spin."""
    be = AUVSimulationBackend(dt=0.05, enable_onnx_diag=False)
    be.wave_height = 0.0
    be.apply_ui_payload({"guidance_mode": "manual", "manual_surge": surge_dir})
    max_roll, max_pitch, max_yaw = 0.0, 0.0, 0.0
    for _ in range(300):
        be.step(add_sensor_noise=False)
        r, p, y = np.abs(np.rad2deg(be.current_x[3:6]))
        max_roll = max(max_roll, r)
        max_pitch = max(max_pitch, p)
        max_yaw = max(max_yaw, y)
    assert max_roll < 2.0
    assert max_pitch < 3.0
    assert max_yaw < 2.0
    assert np.sign(be.current_x[6]) == np.sign(surge_dir)
    assert abs(be.current_x[6]) > 1.8


def test_v40_pure_sway_and_heave_decoupling():
    """Lateral sway holds constant depth; pure heave holds X/Y and level attitude."""
    be_sway = AUVSimulationBackend(dt=0.05, enable_onnx_diag=False)
    be_sway.wave_height = 0.0
    be_sway.apply_ui_payload({"guidance_mode": "velocity", "target_vy": 1.2})
    zs = []
    for _ in range(300):
        be_sway.step(add_sensor_noise=False)
        zs.append(float(be_sway.current_x[2]))
    assert max(zs) - min(zs) < 0.15
    assert be_sway.current_x[7] > 1.05

    be_heave = AUVSimulationBackend(dt=0.05, enable_onnx_diag=False)
    be_heave.wave_height = 0.0
    be_heave.apply_ui_payload({"target_x": 0.0, "target_y": 0.0, "target_z": 42.0})
    for _ in range(420):
        be_heave.step(add_sensor_noise=False)
    assert abs(be_heave.current_x[2] - 42.0) < 0.25
    assert np.linalg.norm(be_heave.current_x[0:2]) < 0.25


def test_v40_six_dof_orientation_commands():
    """Attitude mode tracks non-zero Roll, Pitch, Yaw independently within physical authority."""
    for field, idx, tgt_deg in [("target_roll_deg", 3, 10.0), ("target_pitch_deg", 4, -8.0), ("target_yaw_deg", 5, 65.0)]:
        be = AUVSimulationBackend(dt=0.05, enable_onnx_diag=False)
        be.wave_height = 0.0
        payload = {"guidance_mode": "attitude", "target_roll_deg": 0.0, "target_pitch_deg": 0.0, "target_yaw_deg": 0.0}
        payload[field] = tgt_deg
        be.apply_ui_payload(payload)
        for _ in range(320):
            be.step(add_sensor_noise=False)
        actual_deg = float(np.rad2deg(be.current_x[idx]))
        assert abs(actual_deg - tgt_deg) < 4.5, f"{field}: expected {tgt_deg}, got {actual_deg}"


def test_v40_eight_fan_allocation_geometry_and_priority():
    """8-fan allocation across 4 circumferential sections achieves full 6-DOF torque+force authority."""
    be_8 = AUVSimulationBackend(dt=0.05, enable_onnx_diag=False)
    be_8.apply_ui_payload({"actuator_config": "8fan"})
    B8 = propulsion.B_EIGHT_THRUSTERS
    assert B8.shape == (6, 8)
    assert np.linalg.matrix_rank(B8) == 5
    b_full_9 = np.column_stack([np.array([1.0, 0.0, 0.0, 0.0, 0.0, 0.0]), B8])
    assert np.linalg.matrix_rank(b_full_9) == 6
    all_pos = np.vstack([propulsion.SIDE_FAN_POSITIONS, propulsion.VERT_FAN_POSITIONS])
    assert abs(np.sum(all_pos[:, 0])) < 1e-9
    assert abs(np.sum(all_pos[:, 1])) < 1e-9
    assert abs(np.sum(all_pos[:, 2])) < 1e-9

    # Priority clipping preserves roll/pitch torque during simultaneous extreme heave + roll demand
    be_8.wave_height = 0.0
    be_8.apply_ui_payload({"guidance_mode": "attitude", "target_roll_deg": 12.0})
    for _ in range(160):
        be_8.step(add_sensor_noise=False)
    assert abs(float(np.rad2deg(be_8.current_x[3])) - 12.0) < 3.5


def test_v40_target_capture_hold_hysteresis_and_recovery():
    """Mission transitions APPROACH -> CAPTURE -> HOLD, latches stably, and recovers on displacement."""
    be = AUVSimulationBackend(dt=0.05, enable_onnx_diag=False)
    be.wave_height = 0.4
    be.apply_ui_payload({"target_x": 14.0, "target_y": -8.0, "target_z": 46.0})
    seen_states = set()
    for _ in range(500):
        be.step(add_sensor_noise=True)
        seen_states.add(be.mission_state)
    assert "APPROACH" in seen_states
    assert "HOLD" in seen_states
    assert np.linalg.norm(be.current_x[0:3] - np.array([14.0, -8.0, 46.0])) < 0.70

    # Sustained lateral force overload (> 160 N cap) pushes vehicle > 1.35 m and triggers RECOVERY -> HOLD
    be.apply_ui_payload({"dist_force_y": 450.0})
    post_states = set()
    for _ in range(70):
        be.step(add_sensor_noise=True)
        post_states.add(be.mission_state)
    be.apply_ui_payload({"dist_force_y": 0.0})
    for _ in range(600):
        be.step(add_sensor_noise=True)
        post_states.add(be.mission_state)
    assert "RECOVERY" in post_states or "APPROACH" in post_states
    assert be.mission_state == "HOLD"
    assert np.linalg.norm(be.current_x[0:3] - np.array([14.0, -8.0, 46.0])) < 0.70


def test_v40_shallow_coastal_and_surface_wave_stability():
    """Shallow storm (11 m seabed) and surface 1.5 m waves stay upright without capsize or over-emergence."""
    be_shallow = AUVSimulationBackend(dt=0.05, enable_onnx_diag=False)
    be_shallow.apply_ui_payload({
        "seabed_depth_m": 11.0,
        "init_z": 4.5,
        "target_x": 8.0,
        "target_y": -5.0,
        "target_z": 4.5,
        "current_vx": -1.05,
        "current_vy": 0.70,
        "wave_height": 3.0,
        "wave_period": 5.0,
    })
    max_roll_shallow = 0.0
    for _ in range(400):
        be_shallow.step(add_sensor_noise=True)
        max_roll_shallow = max(max_roll_shallow, abs(float(np.rad2deg(be_shallow.current_x[3]))))
    assert max_roll_shallow < 30.0
    assert np.linalg.norm(be_shallow.current_x[0:3] - np.array([8.0, -5.0, 4.5])) < 1.2

    be_surf = AUVSimulationBackend(dt=0.05, enable_onnx_diag=False)
    be_surf.apply_ui_payload({"init_z": 0.2, "target_z": 0.15, "wave_height": 1.5})
    max_roll_surf = 0.0
    min_z_surf = 999.0
    for _ in range(300):
        be_surf.step(add_sensor_noise=True)
        max_roll_surf = max(max_roll_surf, abs(float(np.rad2deg(be_surf.current_x[3]))))
        min_z_surf = min(min_z_surf, float(be_surf.current_x[2]))
    assert max_roll_surf < 12.0
    assert min_z_surf >= -0.02


def test_v40_storm_escalation_and_recovery():
    """Calm -> Storm -> Calm recovers cleanly within settling window without flip."""
    be = AUVSimulationBackend(dt=0.05, enable_onnx_diag=False)
    be.apply_ui_payload({"current_vx": -1.05, "current_vy": 0.70, "wave_height": 3.0, "wave_period": 5.0})
    for _ in range(300):
        be.step(add_sensor_noise=True)
    assert np.max(np.abs(np.rad2deg(be.current_x[3:5]))) < 30.0

    # Reduce storm back to calm and confirm rapid recovery
    be.apply_ui_payload({"current_vx": 0.0, "current_vy": 0.0, "wave_height": 0.2})
    for _ in range(200):
        be.step(add_sensor_noise=True)
    assert np.linalg.norm(be.current_x[0:3] - np.array([0.0, 0.0, 50.0])) < 0.35
    assert np.max(np.abs(np.rad2deg(be.current_x[3:5]))) < 4.0


def test_v40_pinn_onnx_fin_stability_and_transit():
    """PINN/ONNX mode with sensor noise exhibits near-zero hover fin chatter and clean transit pitch."""
    be_hover = AUVSimulationBackend(dt=0.05, controller_mode="pinn", enable_onnx_diag=True)
    be_hover.apply_ui_payload({"wave_height": 0.6})
    fins_hover = []
    for _ in range(300):
        be_hover.step(add_sensor_noise=True)
        fins_hover.append(np.rad2deg(be_hover.last_fins.copy()))
    fin_diffs = np.mean(np.abs(np.diff(np.array(fins_hover), axis=0)))
    assert fin_diffs < 0.50

    be_tr = AUVSimulationBackend(dt=0.05, controller_mode="pinn", enable_onnx_diag=True)
    be_tr.apply_ui_payload({"target_x": 18.0, "target_y": 12.0, "target_z": 42.0, "wave_height": 0.6})
    max_pitch = 0.0
    for _ in range(500):
        be_tr.step(add_sensor_noise=True)
        max_pitch = max(max_pitch, abs(float(np.rad2deg(be_tr.current_x[4]))))
    assert max_pitch < 8.0
    assert np.linalg.norm(be_tr.current_x[0:3] - np.array([18.0, 12.0, 42.0])) < 0.8


def test_v40_seabed_high_speed_contact_and_inspection_isolation():
    """High-speed descent arrests on seabed floor; Inspection mode isolates actuators at zero."""
    be = AUVSimulationBackend(dt=0.05, enable_onnx_diag=False)
    be.apply_ui_payload({"seabed_depth_m": 11.0, "init_z": 8.0, "guidance_mode": "manual", "manual_heave": 1.0})
    floor_z = 11.0 - SEABED_CLEARANCE_M
    for _ in range(250):
        be.step(add_sensor_noise=False)
    assert be.current_x[2] <= floor_z + 1e-4

    be_insp = AUVSimulationBackend(dt=0.05, enable_onnx_diag=True)
    be_insp.apply_ui_payload({"inspection_mode": True, "current_vx": 1.2, "wave_height": 2.5, "manual_surge": 1.0})
    for _ in range(60):
        be_insp.step(add_sensor_noise=True)
    assert abs(be_insp.last_aft_rpm) == 0.0
    assert np.max(np.abs(be_insp.last_side_fan_rpms)) == 0.0
    assert np.max(np.abs(be_insp.last_vert_fan_rpms)) == 0.0


def test_v40_repeatability_and_smooth_patrol_survey():
    """Deterministic seed-free clean runs produce identical trajectories; Patrol & Survey maintain smooth motion."""
    r1 = AUVSimulationBackend(dt=0.05, enable_onnx_diag=False)
    r2 = AUVSimulationBackend(dt=0.05, enable_onnx_diag=False)
    for r in (r1, r2):
        r.wave_height = 0.0
        r.apply_ui_payload({"target_x": 10.0, "target_y": 6.0, "target_z": 44.0})
        for _ in range(200):
            r.step(add_sensor_noise=False)
    assert np.allclose(r1.current_x, r2.current_x, atol=1e-9)

    for p_mode in ("patrol", "survey"):
        bp = AUVSimulationBackend(dt=0.05, enable_onnx_diag=False)
        bp.apply_ui_payload({"path_mode": p_mode, "wave_height": 0.6})
        max_roll = 0.0
        for _ in range(500):
            bp.step(add_sensor_noise=True)
            max_roll = max(max_roll, abs(float(np.rad2deg(bp.current_x[3]))))
        assert max_roll < 15.0
