"""Golden-reference numerical regression tests against pre-V5 baseline snapshot."""

from __future__ import annotations

import json
import os

import numpy as np

from conftest import FIXTURES_DIR
from decoy_backend.physics import fossen_dynamics as fd
from decoy_backend.physics import propulsion as prop
from decoy_backend.simulation.backend import AUVSimulationBackend


def test_golden_fossen_and_closed_loop_equivalence():
    """Refactored backend must match pre-V5 baseline golden outputs within machine precision."""
    with open(os.path.join(FIXTURES_DIR, "baseline_golden.json"), encoding="utf-8") as fp:
        gold = json.load(fp)

    eta = np.array([1.0, -2.0, 25.0, 0.05, -0.04, 0.4])
    nu = np.array([1.2, 0.3, -0.15, 0.02, -0.03, 0.05])
    ctrl = np.array([900.0, 15.0, 0.1, -0.05, 0.08, -0.02])
    tau_d = np.array([10.0, -8.0, 2.0, 0.5, -0.4, 0.6])

    assert np.max(np.abs(fd.M_TOTAL - np.array(gold["M_TOTAL"]))) < 1e-12
    assert np.max(np.abs(prop.B_EIGHT_THRUSTERS - np.array(gold["B_EIGHT_THRUSTERS"]))) < 1e-12
    assert np.max(np.abs(fd.compute_coriolis(nu, rho=1025.0) - np.array(gold["fossen_coriolis"]))) < 1e-12
    assert np.max(np.abs(fd.compute_damping(nu, rho=1025.0) - np.array(gold["fossen_damping"]))) < 1e-12
    assert np.max(np.abs(fd.compute_restoring_forces(eta, 1025.0, 0.001) - np.array(gold["fossen_restoring"]))) < 1e-12
    assert np.max(np.abs(prop.compute_actuator_forces(nu, ctrl, 1025.0) - np.array(gold["fossen_actuator"]))) < 1e-12

    rk4_out = fd.rk4_step(np.concatenate([eta, nu]), ctrl, tau_d, 0.001, 1025.0, 0.05)
    assert np.max(np.abs(rk4_out - np.array(gold["fossen_rk4_next"]))) < 1e-12

    for mode in ("fossen", "pinn"):
        be = AUVSimulationBackend(dt=0.05, controller_mode=mode, enable_onnx_diag=(mode == "pinn"))
        be.apply_ui_payload(
            {
                "seabed_depth_m": 11.0,
                "init_z": 4.5,
                "target_x": 8.0,
                "target_y": -4.0,
                "target_z": 4.5,
                "current_vx": -0.6,
                "current_vy": 0.4,
                "wave_height": 1.2,
            }
        )
        for _ in range(120):
            be.step(add_sensor_noise=False)
        g = gold[f"traj_waypoint_{mode}"]
        assert np.max(np.abs(be.current_x - np.array(g["x"]))) < 1e-10
        assert np.max(np.abs(be.ukf.x - np.array(g["ukf_x"]))) < 1e-10
        assert np.max(np.abs(be.tau_d_hat - np.array(g["tau_d_hat"]))) < 1e-10
        assert be.mission_state == g["mission_state"]
