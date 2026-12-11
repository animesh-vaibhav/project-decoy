import os
import sys

import numpy as np
import pytest

sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
from decoy_backend.simulation import backend as sib


def _run_idle_probe(
    mode: str,
    current_vx: float,
    current_vy: float,
    wave_height: float,
    wave_period: float = 5.0,
    wave_dir_deg: float = 120.0,
    pre_move: bool = False,
    steps: int = 600,
):
    b = sib.AUVSimulationBackend(dt=0.05, controller_mode=mode)
    b.apply_ui_payload(
        {
            "seabed_depth_m": 11.0,
            "init_z": 4.5,
            "guidance_mode": "position",
            "target_x": 0.0,
            "target_y": 0.0,
            "target_z": 4.5,
            "current_vx": current_vx,
            "current_vy": current_vy,
            "wave_height": wave_height,
            "wave_period": wave_period,
            "wave_direction_deg": wave_dir_deg,
        }
    )
    if pre_move:
        b.apply_ui_payload({"target_x": 6.0, "target_y": 0.0, "target_z": 4.5})
        for _ in range(160):
            b.step(add_sensor_noise=False)
        b.apply_ui_payload({"target_x": 0.0, "target_y": 0.0, "target_z": 4.5})

    max_jerk = 0.0
    wv_flips = 0
    prev_wv = False
    prev_v = np.zeros(3)
    prev_a = np.zeros(3)
    for k in range(steps):
        b.step(add_sensor_noise=False)
        v = b.current_x[6:9].copy()
        a = (v - prev_v) / 0.05
        jerk = float(np.linalg.norm(a - prev_a) / 0.05)
        if b.weathervaning_active != prev_wv:
            wv_flips += 1
            prev_wv = b.weathervaning_active
        if k > 2:
            max_jerk = max(max_jerk, jerk)
        prev_v = v
        prev_a = a
    return b, max_jerk, wv_flips


@pytest.mark.parametrize("mode", ["fossen", "pinn"])
def test_v44_coastal_storm_idle_no_abrupt_stopping_or_chatter(mode):
    """Shallow-ocean storm idle remains smooth without NDO Nyquist ping-pong or heading snap stops."""
    b, max_jerk, wv_flips = _run_idle_probe(
        mode=mode, current_vx=-1.05, current_vy=0.70, wave_height=3.0, wave_dir_deg=120.0
    )
    assert max_jerk < 18.0, f"{mode} storm idle jerk too high: {max_jerk:.2f}"
    assert wv_flips <= 2, f"{mode} weathervaning chattered {wv_flips} times"
    assert float(np.linalg.norm(b.current_x[0:3] - np.array([0.0, 0.0, 4.5]))) < 1.2


@pytest.mark.parametrize("mode", ["fossen", "pinn"])
def test_v44_right_left_storm_symmetry_and_premove_recovery(mode):
    """Right (+90) vs Left (-90) storm forcing behaves symmetrically and pre-move storm settles cleanly."""
    b_r, jerk_r, flips_r = _run_idle_probe(mode=mode, current_vx=0.0, current_vy=1.5, wave_height=3.0, wave_dir_deg=90.0)
    b_l, jerk_l, flips_l = _run_idle_probe(mode=mode, current_vx=0.0, current_vy=-1.5, wave_height=3.0, wave_dir_deg=-90.0)
    assert abs(jerk_r - jerk_l) < 4.0
    assert abs(flips_r - flips_l) <= 2
    assert abs(abs(b_r.current_x[1]) - abs(b_l.current_x[1])) < 0.25

    b_pre, jerk_pre, _ = _run_idle_probe(
        mode=mode, current_vx=-1.05, current_vy=0.70, wave_height=3.5, wave_dir_deg=120.0, pre_move=True
    )
    assert jerk_pre < 28.0, f"{mode} post-move storm recovery showed brake wall: {jerk_pre:.2f}"
    assert float(np.linalg.norm(b_pre.current_x[0:3] - np.array([0.0, 0.0, 4.5]))) < 1.25


def test_v44_calm_and_current_only_idle_stability():
    """Calm water has zero spontaneous motion; steady current converges cleanly without oscillations."""
    b_calm, jerk_calm, flips_calm = _run_idle_probe(mode="pinn", current_vx=0.0, current_vy=0.0, wave_height=0.0)
    assert jerk_calm < 0.05
    assert flips_calm == 0
    assert float(np.linalg.norm(b_calm.current_x[0:3] - np.array([0.0, 0.0, 4.5]))) < 0.02

    b_cur, jerk_cur, _ = _run_idle_probe(mode="pinn", current_vx=0.0, current_vy=1.2, wave_height=0.0)
    assert jerk_cur < 10.0
    assert float(np.linalg.norm(b_cur.current_x[0:3] - np.array([0.0, 0.0, 4.5]))) < 0.65


@pytest.mark.parametrize(
    "scene_cfg",
    [
        ("coastal", 11.0, 4.5, sib.AUVSimulationBackend.COASTAL_ROCKS),
        ("normal", 75.0, 66.0, sib.AUVSimulationBackend.NORMAL_ROCKS),
        ("deep", 120.0, 110.0, sib.AUVSimulationBackend.DEEP_ROCKS),
    ],
)
@pytest.mark.parametrize("path_mode", ["patrol", "survey"])
def test_v44_cross_scene_patrol_and_survey_obstacle_avoidance(scene_cfg, path_mode):
    """Patrol and Survey route cleanly within bounds and avoid seabed obstacles across all 3 depth zones."""
    label, seabed_m, cruise_z, obstacles = scene_cfg
    b = sib.AUVSimulationBackend(dt=0.05, controller_mode="pinn")
    b.apply_ui_payload(
        {
            "seabed_depth_m": seabed_m,
            "init_z": cruise_z,
            "guidance_mode": "position",
            "path_mode": path_mode,
            "target_z": cruise_z,
        }
    )
    assert len(b.path_waypoints) >= 4
    min_obs_dist = 999.0
    for wp in b.path_waypoints:
        assert abs(wp[0]) <= b.MAP_BOUND_XY + 1e-6 and abs(wp[1]) <= b.MAP_BOUND_XY + 1e-6
        assert 0.55 <= wp[2] <= seabed_m - 1.2
    for _ in range(320):
        b.step(add_sensor_noise=False)
        for rx, ry, rad in obstacles:
            d = float(np.hypot(b.current_x[0] - rx, b.current_x[1] - ry)) - rad
            min_obs_dist = min(min_obs_dist, d)
        assert abs(b.current_x[0]) <= b.MAP_BOUND_XY + 2.0 and abs(b.current_x[1]) <= b.MAP_BOUND_XY + 2.0
    assert min_obs_dist > 0.25, f"{label}/{path_mode} clipped obstacle clearance: {min_obs_dist:.2f} m"

