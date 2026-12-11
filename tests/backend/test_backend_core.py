"""Core unit and closed-loop tests for Fossen 6-DOF physics, CTD, propulsion, UKF/NDO, and ONNX PINN."""

from __future__ import annotations

import os
import struct

import numpy as np
import pytest

from decoy_backend.configuration.parameters import (
    DEFAULT_BASELINE_ONNX,
    DEFAULT_CANDIDATE_ONNX,
    MAX_AFT_RPM,
    MAX_FIN_ANGLE,
    SIDE_FAN_MAX_RPM,
)
from decoy_backend.physics import fossen_dynamics as fossen
from decoy_backend.physics import math_utils, propulsion
from decoy_backend.simulation.backend import AUVSimulationBackend


def test_fossen_mass_matrix_spd():
    """Mass matrix M_TOTAL must be symmetric positive-definite."""
    M = fossen.M_TOTAL
    assert M.shape == (6, 6)
    assert np.allclose(M, M.T)
    assert np.all(np.linalg.eigvalsh(M) > 0.0)


def test_rk4_wraps_yaw_into_pi():
    """rk4_step must keep yaw psi inside [-pi, pi] across large turns."""
    state = np.zeros(12, dtype=np.float64)
    state[2] = 50.0
    state[5] = 3.13
    state[11] = 2.0
    next_state = fossen.rk4_step(state, [0.0, 0.0, 0.0, 0.0, 0.0, 0.0], np.zeros(6), 0.0, 1025.0, 0.05)
    assert -np.pi <= next_state[5] < np.pi


def test_ctd_physical_monotonicity():
    """Sound speed increases with temperature; density increases with salinity."""
    c_cold = math_utils.compute_medwin_sound_speed(5.0, 35.0, 50.0)
    c_warm = math_utils.compute_medwin_sound_speed(25.0, 35.0, 50.0)
    assert c_warm > c_cold

    rho_low_s = math_utils.compute_seawater_density(15.0, 30.0, 50.0)
    rho_high_s = math_utils.compute_seawater_density(15.0, 40.0, 50.0)
    assert rho_high_s > rho_low_s


@pytest.mark.parametrize("controller_mode", ["fossen", "pinn"])
def test_closed_loop_waypoint_and_disturbance_rejection(controller_mode):
    """Both Fossen and calibrated PINN controllers converge to target under ocean currents."""
    backend = AUVSimulationBackend(dt=0.05, controller_mode=controller_mode)
    backend.apply_ui_payload(
        {
            "target_x": 8.0,
            "target_y": -4.0,
            "target_z": 54.0,
            "temperature": 18.0,
            "salinity": 35.5,
            "ocean_current_x": 20.0,
            "ocean_current_y": -10.0,
            "drfm_freq_hz": 30000.0,
            "drfm_dist_m": 1200.0,
            "drfm_vel_mps": 4.0,
        }
    )

    pkt = b""
    for _ in range(450):
        pkt = backend.step(add_sensor_noise=False)

    assert len(pkt) == 168
    vals = struct.unpack("42f", pkt)
    assert all(np.isfinite(vals))
    pos = np.array(vals[0:3])
    assert np.linalg.norm(pos - np.array([8.0, -4.0, 54.0])) < 1.0
    assert np.allclose(backend.tau_d_hat[0:2], [20.0, -10.0], atol=1.5)


def test_coriolis_energy_conservation():
    """Rigid-body + added-mass Coriolis forces must do zero work: nu^T C(nu) nu == 0."""
    rng = np.random.default_rng(7)
    for _ in range(20):
        nu = rng.normal(0.0, 1.5, size=6)
        c_vec = fossen.compute_coriolis(nu)
        assert np.dot(nu, c_vec) == pytest.approx(0.0, abs=1e-10)


def test_environmental_current_and_temperature_salinity_physics():
    """Water current velocity, temperature, and salinity must affect plant dynamics physically."""
    b_still = AUVSimulationBackend(dt=0.05)
    b_still.current_x[6] = 1.0
    d_still = b_still._plant_derivatives(b_still.current_x, np.zeros(6), np.zeros(6), 1025.0, math_utils.REF_VISCOSITY)

    b_curr = AUVSimulationBackend(dt=0.05)
    b_curr.current_x[6] = 1.0
    b_curr.apply_ui_payload({"current_vx": -1.5, "current_vy": 0.5})
    d_curr = b_curr._plant_derivatives(b_curr.current_x, np.zeros(6), np.zeros(6), 1025.0, math_utils.REF_VISCOSITY)
    assert d_curr[6] < d_still[6] - 0.1
    assert abs(d_curr[7]) > 0.05

    rho_low = math_utils.compute_seawater_density(15.0, 30.0, 50.0)
    rho_high = math_utils.compute_seawater_density(15.0, 40.0, 50.0)
    d_low_s = b_still._plant_derivatives(b_still.current_x, np.zeros(6), np.zeros(6), rho_low, math_utils.REF_VISCOSITY)
    d_high_s = b_still._plant_derivatives(b_still.current_x, np.zeros(6), np.zeros(6), rho_high, math_utils.REF_VISCOSITY)
    assert d_high_s[8] < d_low_s[8]

    v_cold = math_utils.compute_seawater_viscosity(2.0, 35.0)
    v_warm = math_utils.compute_seawater_viscosity(30.0, 35.0)
    assert v_warm < v_cold
    d_cold = fossen.compute_damping(np.array([0.2, 0, 0, 0, 0, 0]), rho=1025.0, viscosity=v_cold)
    d_warm = fossen.compute_damping(np.array([0.2, 0, 0, 0, 0, 0]), rho=1025.0, viscosity=v_warm)
    assert abs(d_warm[0]) < abs(d_cold[0])


def test_noisy_ukf_and_ndo_convergence():
    """With dynamic UKF and realistic sensor noise, NDO and position converge accurately."""
    np.random.seed(42)
    backend = AUVSimulationBackend(dt=0.05, controller_mode="fossen")
    backend.apply_ui_payload(
        {
            "target_x": 10.0,
            "target_y": -5.0,
            "target_z": 55.0,
            "dist_force_x": 25.0,
            "dist_force_y": -10.0,
        }
    )
    samples = []
    for i in range(450):
        backend.step(add_sensor_noise=True)
        if i >= 410:
            samples.append(backend.tau_d_hat[0:3].copy())

    assert np.linalg.norm(backend.current_x[0:3] - np.array([10.0, -5.0, 55.0])) < 0.75
    assert np.allclose(np.mean(samples, axis=0), [25.0, -10.0, 0.0], atol=1.5)


def test_four_side_fan_rpms_and_pause_and_vbs_depth_recovery():
    """4 individual side fan RPMs, Pause/Resume freezing sim_time_s, and VBS z=64->50 recovery."""
    alloc = propulsion.allocate_actuators(
        np.array([20.0, 120.0, 0.0, 0.0, 0.0, 40.0]),
        np.zeros(6),
        1025.0,
        enable_side_fans=True,
    )
    assert "side_fan_rpms" in alloc
    assert len(alloc["side_fan_rpms"]) == 4
    assert np.all(np.abs(alloc["side_fan_rpms"]) <= SIDE_FAN_MAX_RPM + 1e-6)
    assert np.max(np.abs(alloc["side_fan_rpms"])) > 100.0

    backend = AUVSimulationBackend(dt=0.05, controller_mode="fossen", enable_side_fans=True)
    backend.current_x[2] = 64.0
    backend.apply_ui_payload({"target_x": 0.0, "target_y": 0.0, "target_z": 50.0})
    for _ in range(450):
        pkt = backend.step(add_sensor_noise=False)
    assert len(pkt) == 168
    assert abs(backend.current_x[2] - 50.0) < 1.0
    assert backend.envelope_exceeded is False

    frozen_t = backend.sim_time_s
    frozen_z = float(backend.current_x[2])
    backend.apply_ui_payload({"paused": True})
    pkt_paused = backend.step(add_sensor_noise=False)
    vals_paused = struct.unpack("42f", pkt_paused)
    assert backend.sim_time_s == pytest.approx(frozen_t)
    assert backend.current_x[2] == pytest.approx(frozen_z)
    assert (int(round(vals_paused[31])) & 8) == 8
    backend.apply_ui_payload({"paused": False})
    pkt_resumed = backend.step(add_sensor_noise=False)
    vals_resumed = struct.unpack("42f", pkt_resumed)
    assert backend.sim_time_s > frozen_t
    assert (int(round(vals_resumed[31])) & 8) == 0


def test_velocity_guidance_mode_and_pinn_telemetry_fields():
    """Velocity setpoint mode tracks surge/sway/heave and packs 42f angular rates + ONNX stats."""
    backend = AUVSimulationBackend(dt=0.05, controller_mode="pinn", enable_side_fans=True)
    backend.apply_ui_payload(
        {
            "guidance_mode": "velocity",
            "target_vx": 1.2,
            "target_vy": 0.35,
            "target_vz": -0.2,
            "current_speed": 0.4,
            "current_dir_deg": 90.0,
        }
    )
    assert backend.current_vel_ned[0] == pytest.approx(0.0, abs=1e-6)
    assert backend.current_vel_ned[1] == pytest.approx(0.4, abs=1e-6)

    pkt = b""
    for _ in range(120):
        pkt = backend.step(add_sensor_noise=False)

    assert len(pkt) == 168
    vals = struct.unpack("42f", pkt)
    assert vals[6] == pytest.approx(1.2, abs=0.15)
    assert vals[7] == pytest.approx(0.35, abs=0.15)
    assert vals[40] >= 0.0
    assert np.isfinite(vals[41])


def test_attitude_and_manual_six_axis_modes():
    """Orientation tracking (roll/pitch/yaw) and 6-axis manual thruster mode."""
    b_att = AUVSimulationBackend(dt=0.05, controller_mode="fossen", enable_side_fans=True)
    b_att.apply_ui_payload(
        {
            "guidance_mode": "attitude",
            "target_roll_deg": 8.0,
            "target_pitch_deg": -10.0,
            "target_yaw_deg": 45.0,
        }
    )
    for _ in range(240):
        b_att.step(add_sensor_noise=False)
    assert np.degrees(b_att.current_x[5]) == pytest.approx(45.0, abs=3.0)

    b_man = AUVSimulationBackend(dt=0.05, controller_mode="fossen", enable_side_fans=True)
    b_man.apply_ui_payload({"guidance_mode": "manual", "manual_surge": 0.7})
    for _ in range(140):
        b_man.step(add_sensor_noise=False)
    assert b_man.current_x[6] > 1.35
    assert abs(b_man.last_aft_rpm) > 700.0

    b_man.apply_ui_payload({"manual_surge": 0.0, "manual_sway": 0.6, "manual_yaw": 0.5})
    for _ in range(60):
        b_man.step(add_sensor_noise=False)
    assert abs(b_man.current_x[7]) > 0.15
    assert abs(b_man.current_x[11]) > 0.03


@pytest.mark.parametrize("onnx_path", [DEFAULT_BASELINE_ONNX, DEFAULT_CANDIDATE_ONNX])
def test_onnx_calibrated_outputs(onnx_path):
    """Both v1 and v2 ONNX models output calibrated physical matrices without NaNs."""
    assert os.path.exists(onnx_path), f"Missing ONNX model: {onnx_path}"
    backend = AUVSimulationBackend(dt=0.05, onnx_path=onnx_path, controller_mode="pinn")
    assert backend.ort_session is not None

    out = backend.query_onnx_diagnostics(
        np.array([0.0, 0.0, 50.0, 0.0, 0.0, 0.0, 1.0, 0.0, 0.0, 0.0, 0.0, 0.0], dtype=np.float32),
        np.array([15.0, 35.0, 1025.0, 1500.0, 0.0], dtype=np.float32),
        np.array([400.0, 0.0, 0.0, 0.0, 0.0, 0.0], dtype=np.float32),
    )
    M_dyn, C_dyn, D_dyn, tau_d_hat = out
    assert M_dyn.shape == (1, 6, 6)
    assert C_dyn.shape == (1, 6, 6)
    assert D_dyn.shape == (1, 6, 6)
    assert tau_d_hat.shape == (1, 6)
    assert all(np.isfinite(arr).all() for arr in out)
    assert 150.0 < M_dyn[0, 0, 0] < 210.0
    assert np.all(np.linalg.eigvalsh(M_dyn[0]) > 0.0)


def test_conditioned_pinn_coriolis_and_ood_stability():
    """Conditioned PINN v2 preserves nu^T C(nu) nu == 0 and stays stable across wide T/S OOD shifts."""
    assert os.path.exists(DEFAULT_CANDIDATE_ONNX)
    backend = AUVSimulationBackend(dt=0.05, onnx_path=DEFAULT_CANDIDATE_ONNX, controller_mode="pinn")
    assert backend.ort_session is not None

    x = np.array([0.0, 0.0, 50.0, 0.0, 0.0, 0.0, 1.1, -0.3, 0.2, 0.1, -0.05, 0.25], dtype=np.float32)
    u = np.array([800.0, 10.0, 0.0, 0.0, 0.0, 0.0], dtype=np.float32)
    e_cold = np.array([4.0, 30.0, math_utils.compute_seawater_density(4.0, 30.0, 50.0), 1465.0, 0.0], dtype=np.float32)
    e_warm = np.array([30.0, 40.0, math_utils.compute_seawater_density(30.0, 40.0, 50.0), 1550.0, 0.0], dtype=np.float32)

    m1, c1, d1, _ = backend.query_onnx_diagnostics(x, e_cold, u)
    m2, _, d2, _ = backend.query_onnx_diagnostics(x, e_warm, u)

    nu = x[6:12]
    coriolis_work = float(abs(nu @ (c1[0] @ nu)))
    assert coriolis_work < 1e-3
    assert np.all(np.diag(d1[0]) > 0.0)
    assert np.abs(m2 - m1).max() < 10.0
    assert np.abs(d2 - d1).max() < 20.0


def test_wave_depth_attenuation_and_orbital_physics():
    """Airy surface waves must decay exponentially with depth and vanish when H_s = 0."""
    v_surf, f_surf = fossen.compute_wave_velocity_and_forces(
        np.array([0.0, 0.0, 4.0, 0.0, 0.0, 0.0]), 1.2, wave_height=1.5, wave_period=6.0, wave_dir_deg=30.0, rho=1025.0
    )
    v_deep, f_deep = fossen.compute_wave_velocity_and_forces(
        np.array([0.0, 0.0, 50.0, 0.0, 0.0, 0.0]), 1.2, wave_height=1.5, wave_period=6.0, wave_dir_deg=30.0, rho=1025.0
    )
    assert np.linalg.norm(v_surf) > 5.0 * np.linalg.norm(v_deep)
    assert np.linalg.norm(f_surf) > 5.0 * np.linalg.norm(f_deep)

    v_calm, f_calm = fossen.compute_wave_velocity_and_forces(
        np.array([0.0, 0.0, 4.0, 0.0, 0.0, 0.0]), 1.2, wave_height=0.0, wave_period=6.0, wave_dir_deg=30.0, rho=1025.0
    )
    assert np.allclose(v_calm, 0.0)
    assert np.allclose(f_calm, 0.0)


def test_actuator_allocation_and_side_fans():
    """Physical actuator allocator enforces limits and unlocks lateral authority with side fans."""
    nu_r = np.array([1.2, 0.0, 0.0, 0.0, 0.0, 0.0])
    tau_req = np.array([40.0, 12.0, 0.0, 1.5, -2.0, 3.0])
    a_side = propulsion.allocate_actuators(tau_req, nu_r, 1025.0, enable_side_fans=True)
    assert abs(a_side["aft_rpm"]) <= MAX_AFT_RPM
    assert np.all(np.abs(a_side["fins"]) <= MAX_FIN_ANGLE + 1e-9)
    assert a_side["tau_actual"][0] == pytest.approx(40.0, abs=0.5)
    assert a_side["tau_actual"][4] == pytest.approx(-2.0, abs=0.2)

    nu_hover = np.zeros(6)
    a_base = propulsion.allocate_actuators(np.array([0, 180.0, 0, 0, 0, 0]), nu_hover, 1025.0, enable_side_fans=False)
    a_enh = propulsion.allocate_actuators(np.array([0, 180.0, 0, 0, 0, 0]), nu_hover, 1025.0, enable_side_fans=True)
    assert a_base["tau_actual"][1] == pytest.approx(75.0, abs=0.5)
    assert a_enh["tau_actual"][1] > 170.0


def test_strong_current_recovery_and_envelope_detection():
    """Vehicle recovers against 1.1 m/s ocean current and flags physically impossible >800 N loads."""
    backend = AUVSimulationBackend(dt=0.05, controller_mode="fossen", enable_side_fans=True)
    backend.apply_ui_payload({"target_x": 4.0, "target_y": 2.0, "target_z": 50.0, "current_vx": -0.9, "current_vy": 0.6})
    for _ in range(500):
        backend.step(add_sensor_noise=False)
    assert np.linalg.norm(backend.current_x[0:3] - np.array([4.0, 2.0, 50.0])) < 1.25
    assert backend.envelope_exceeded is False

    backend.apply_ui_payload({"dist_force_x": -1200.0})
    for _ in range(40):
        backend.step(add_sensor_noise=False)
    assert backend.envelope_exceeded is True
    assert backend.last_saturation >= 0.99
