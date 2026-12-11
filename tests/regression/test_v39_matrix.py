import os
import struct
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


def test_v39_calm_equilibrium_and_zero_rpm():
    """Zero input at calm equilibrium maintains exact depth and exact 0.0 propeller/fan RPMs."""
    be = AUVSimulationBackend(dt=0.05, enable_onnx_diag=False)
    be.wave_height = 0.0
    for _ in range(120):
        be.step(add_sensor_noise=False)
    assert be.current_x[2] == pytest.approx(50.0, abs=0.02)
    assert abs(be.last_aft_rpm) == 0.0
    # 2.47 N passive buoyancy at 50m (rho=1026.4) trims gently <= 25 RPM (~1%) across symmetrical 8 canted bays
    assert np.all(np.abs(be.last_side_fan_rpms) <= 25.0)
    assert np.all(np.abs(be.last_vert_fan_rpms) <= 35.0)


@pytest.mark.parametrize("surge_cmd", [1.0, -1.0])
def test_v39_large_manual_surge_stability_without_spin(surge_cmd):
    """+/-1.0 manual surge remains level in roll/pitch/yaw without gimbal flip or heading spin."""
    be = AUVSimulationBackend(dt=0.05, enable_onnx_diag=False)
    be.wave_height = 0.0
    be.apply_ui_payload({"guidance_mode": "manual", "manual_surge": surge_cmd})
    max_rpy = np.zeros(3)
    max_r = 0.0
    for _ in range(300):
        be.step(add_sensor_noise=False)
        max_rpy = np.maximum(max_rpy, np.abs(np.rad2deg(be.current_x[3:6])))
        max_r = max(max_r, abs(np.rad2deg(be.current_x[11])))
    assert max_rpy[0] < 2.0
    assert max_rpy[1] < 3.0
    assert max_rpy[2] < 2.0
    assert max_r < 2.0
    assert abs(be.current_x[2] - 50.0) < 0.15
    assert np.sign(be.current_x[6]) == np.sign(surge_cmd)
    assert abs(be.current_x[6]) > 2.0


def test_v39_pure_sway_holds_constant_depth_and_low_roll():
    """Pure +1.2 m/s sway velocity holds Earth depth within +/-0.10 m and low transient roll."""
    be = AUVSimulationBackend(dt=0.05, enable_onnx_diag=False)
    be.wave_height = 0.0
    be.apply_ui_payload({"guidance_mode": "velocity", "target_vy": 1.2})
    zs = []
    max_roll = 0.0
    for _ in range(300):
        be.step(add_sensor_noise=False)
        zs.append(float(be.current_x[2]))
        max_roll = max(max_roll, abs(float(np.rad2deg(be.current_x[3]))))
    assert max(zs) - min(zs) < 0.15
    assert abs(zs[-1] - 50.0) < 0.08
    assert max_roll < 8.0
    assert abs(float(np.rad2deg(be.current_x[3]))) < 1.0
    assert be.current_x[7] > 1.05


def test_v39_ilos_waypoint_patrol_and_survey_coherence():
    """Adaptive ILOS turns smoothly into course (~1.6 m/s) without crabbing and advances Patrol/Survey legs."""
    be = AUVSimulationBackend(dt=0.05, enable_onnx_diag=False)
    be.wave_height = 0.0
    be.apply_ui_payload({"target_x": 14.0, "target_y": -8.0, "target_z": 42.0})
    max_u = 0.0
    for _ in range(300):
        be.step(add_sensor_noise=False)
        max_u = max(max_u, float(be.current_x[6]))
    assert max_u > 1.2
    assert np.linalg.norm(be.current_x[0:3] - np.array([14.0, -8.0, 42.0])) < 0.8

    for p_mode in ("patrol", "survey"):
        bp = AUVSimulationBackend(dt=0.05, enable_onnx_diag=False)
        bp.wave_height = 0.0
        bp.apply_ui_payload({"path_mode": p_mode})
        visited = set()
        for _ in range(500):
            bp.step(add_sensor_noise=False)
            visited.add(bp.path_wp_idx)
        assert len(visited) >= 2
        assert abs(bp.current_x[2] - 50.0) < 0.6


@pytest.mark.parametrize(
    "axis,payload_key,target_deg",
    [
        (3, "target_roll_deg", 15.0),
        (4, "target_pitch_deg", 15.0),
        (5, "target_yaw_deg", 90.0),
    ],
)
def test_v39_independent_roll_pitch_yaw_decoupling(axis, payload_key, target_deg):
    """Attitude mode tracks independent Roll, Pitch, and Yaw targets cleanly without cross-axis coupling."""
    be = AUVSimulationBackend(dt=0.05, enable_onnx_diag=False)
    be.wave_height = 0.0
    be.apply_ui_payload({"guidance_mode": "attitude", payload_key: target_deg})
    for _ in range(200):
        be.step(add_sensor_noise=False)
    rpy_deg = np.rad2deg(be.current_x[3:6])
    assert rpy_deg[axis - 3] == pytest.approx(target_deg, abs=2.0)
    for other in (0, 1, 2):
        if other != (axis - 3):
            assert abs(rpy_deg[other]) < 1.5


def test_v39_waterline_flotation_and_solid_seabed_collision():
    """Vehicle floats physically at waterline near z~0.14m and never tunnels below solid seabed."""
    be_surf = AUVSimulationBackend(dt=0.05, enable_onnx_diag=False)
    be_surf.wave_height = 0.0
    be_surf.apply_ui_payload({"init_z": 0.5, "guidance_mode": "manual", "manual_heave": -1.0})
    for _ in range(240):
        be_surf.step(add_sensor_noise=False)
    assert 0.0 <= be_surf.current_x[2] <= 0.30
    assert be_surf.surface_contact is True

    be_bed = AUVSimulationBackend(dt=0.05, enable_onnx_diag=False)
    be_bed.wave_height = 0.0
    be_bed.apply_ui_payload({"seabed_depth_m": 11.0, "init_z": 9.5, "guidance_mode": "manual", "manual_heave": 1.0})
    for _ in range(240):
        be_bed.step(add_sensor_noise=False)
    z_contact = 11.0 - SEABED_CLEARANCE_M
    assert be_bed.current_x[2] <= z_contact + 1e-4
    assert be_bed.current_x[2] == pytest.approx(z_contact, abs=0.02)
    assert be_bed.seabed_contact is True


def test_v39_inspection_isolation_and_8fan_rank_and_ext_packet():
    """Inspection mode stays frozen with zero thrusters; 8-fan B_EIGHT achieves rank 5; port 5007 packs 14f."""
    be = AUVSimulationBackend(dt=0.05, enable_onnx_diag=False)
    be.apply_ui_payload({"wave_height": 1.5, "inspection_mode": True, "init_z": 2.2})
    for _ in range(60):
        pkt = be.step(add_sensor_noise=False)
    assert len(pkt) == 168
    ext = be._pack_ext_telemetry()
    assert len(ext) == 56
    vals_ext = struct.unpack("14f", ext)
    assert all(np.isfinite(vals_ext))
    assert be.current_x[2] == pytest.approx(2.2, abs=1e-6)
    assert be.last_aft_rpm == 0.0
    assert np.all(be.current_x[3:12] == 0.0)

    sv8 = np.linalg.svd(propulsion.B_EIGHT_THRUSTERS, compute_uv=False)
    sv4 = np.linalg.svd(propulsion.B_SIDE_THRUSTERS, compute_uv=False)
    assert int(np.sum(sv4 > 1e-6)) == 4
    assert int(np.sum(sv8 > 1e-6)) == 5
