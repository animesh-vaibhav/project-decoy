import json
import os
import socket
import struct
import sys
import time

import numpy as np
import pytest

PROJECT_ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
if PROJECT_ROOT not in sys.path:
    sys.path.insert(0, PROJECT_ROOT)

import sota_auv_generator as fossen
from sota_interactive_backend import (
    AUVSimulationBackend,
    compute_medwin_sound_speed,
    compute_seawater_density,
    drain_latest_ui_packets,
)


def test_fossen_mass_matrix_spd():
    """Mass matrix M_TOTAL must be symmetric positive-definite."""
    M = fossen.M_TOTAL
    assert M.shape == (6, 6)
    assert np.allclose(M, M.T)
    eigvals = np.linalg.eigvalsh(M)
    assert np.all(eigvals > 0.0)


def test_rk4_wraps_yaw_into_pi():
    """rk4_step must keep yaw psi inside [-pi, pi] across large turns."""
    state = np.zeros(12, dtype=np.float64)
    state[2] = 50.0
    state[5] = 3.13
    state[11] = 2.0  # positive yaw rate pushing past +pi
    next_state = fossen.rk4_step(state, [0.0, 0.0, 0.0, 0.0, 0.0, 0.0], np.zeros(6), 0.0, 1025.0, 0.05)
    assert -np.pi <= next_state[5] < np.pi


def test_ctd_physical_monotonicity():
    """Sound speed increases with temperature/salinity/depth; density increases with salinity."""
    c_cold = compute_medwin_sound_speed(5.0, 35.0, 50.0)
    c_warm = compute_medwin_sound_speed(25.0, 35.0, 50.0)
    assert c_warm > c_cold

    rho_low_s = compute_seawater_density(15.0, 30.0, 50.0)
    rho_high_s = compute_seawater_density(15.0, 40.0, 50.0)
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
    b_still.current_x[6] = 1.0  # 1 m/s forward surge
    d_still = b_still._plant_derivatives(b_still.current_x, np.zeros(6), np.zeros(6), 1025.0, fossen.REF_VISCOSITY)

    b_curr = AUVSimulationBackend(dt=0.05)
    b_curr.current_x[6] = 1.0
    b_curr.apply_ui_payload({"current_vx": -1.5, "current_vy": 0.5})  # opposing current + crossflow
    d_curr = b_curr._plant_derivatives(b_curr.current_x, np.zeros(6), np.zeros(6), 1025.0, fossen.REF_VISCOSITY)
    # Opposing current increases drag -> stronger surge deceleration
    assert d_curr[6] < d_still[6] - 0.1
    # Lateral current induces sway acceleration
    assert abs(d_curr[7]) > 0.05

    # Higher salinity increases rho -> positive buoyancy upward (negative z_ddot in NED)
    rho_low = compute_seawater_density(15.0, 30.0, 50.0)
    rho_high = compute_seawater_density(15.0, 40.0, 50.0)
    d_low_s = b_still._plant_derivatives(b_still.current_x, np.zeros(6), np.zeros(6), rho_low, fossen.REF_VISCOSITY)
    d_high_s = b_still._plant_derivatives(b_still.current_x, np.zeros(6), np.zeros(6), rho_high, fossen.REF_VISCOSITY)
    assert d_high_s[8] < d_low_s[8]

    # Higher temperature lowers viscosity -> less linear viscous drag at low speed
    v_cold = fossen.compute_seawater_viscosity(2.0, 35.0)
    v_warm = fossen.compute_seawater_viscosity(30.0, 35.0)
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


def test_udp_drain_preserves_reset_event():
    """Discrete reset_sim=True must not be dropped if a later packet in the batch has reset_sim=False."""
    backend = AUVSimulationBackend(dt=0.05)
    backend.current_x[0] = 12.0
    rx = socket.socket(socket.AF_INET, socket.SOCK_DGRAM)
    rx.bind(("127.0.0.1", 0))
    rx.setblocking(False)
    tx = socket.socket(socket.AF_INET, socket.SOCK_DGRAM)
    addr = rx.getsockname()
    try:
        tx.sendto(json.dumps({"reset_sim": True, "target_x": 1.0}).encode("utf-8"), addr)
        tx.sendto(json.dumps({"reset_sim": False, "target_x": 4.0}).encode("utf-8"), addr)
        time.sleep(0.02)
        assert drain_latest_ui_packets(rx, backend) == 2
        assert backend.current_x[0] == pytest.approx(0.0)
        assert backend.target_state[0] == pytest.approx(4.0)
    finally:
        rx.close()
        tx.close()


def test_four_side_fan_rpms_and_pause_and_vbs_depth_recovery():
    """V3.3: 4 individual side fan RPMs, Pause/Resume freezing sim_time_s, and VBS z=64->50 recovery."""
    # 1. 4 side fan RPMs with sway + yaw thrust
    alloc = fossen.allocate_actuators(
        np.array([20.0, 120.0, 0.0, 0.0, 0.0, 40.0]),
        np.zeros(6),
        1025.0,
        enable_side_fans=True,
    )
    assert "side_fan_rpms" in alloc
    assert len(alloc["side_fan_rpms"]) == 4
    assert np.all(np.abs(alloc["side_fan_rpms"]) <= fossen.SIDE_FAN_MAX_RPM + 1e-6)
    assert np.max(np.abs(alloc["side_fan_rpms"])) > 100.0

    # 2. VBS depth recovery (64 m -> 50 m without false envelope_exceeded)
    backend = AUVSimulationBackend(dt=0.05, controller_mode="fossen", enable_side_fans=True)
    backend.current_x[2] = 64.0
    backend.apply_ui_payload({"target_x": 0.0, "target_y": 0.0, "target_z": 50.0})
    for _ in range(450):
        pkt = backend.step(add_sensor_noise=False)
    assert len(pkt) == 168
    assert abs(backend.current_x[2] - 50.0) < 1.0
    assert backend.envelope_exceeded is False

    # 3. Pause freezes sim_time_s and sets flag bit 8, Resume continues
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
    """V3.4: Velocity setpoint mode tracks surge/sway/heave and packs 42f angular rates + ONNX stats."""
    backend = AUVSimulationBackend(dt=0.05, controller_mode="pinn", enable_side_fans=True)
    backend.apply_ui_payload({
        "guidance_mode": "velocity",
        "target_vx": 1.2,
        "target_vy": 0.35,
        "target_vz": -0.2,
        "current_speed": 0.4,
        "current_dir_deg": 90.0,
    })
    assert backend.current_vel_ned[0] == pytest.approx(0.0, abs=1e-6)
    assert backend.current_vel_ned[1] == pytest.approx(0.4, abs=1e-6)

    pkt = b""
    for _ in range(120):
        pkt = backend.step(add_sensor_noise=False)

    assert len(pkt) == 168
    vals = struct.unpack("42f", pkt)
    assert vals[6] == pytest.approx(1.2, abs=0.15)
    assert vals[7] == pytest.approx(0.35, abs=0.15)
    assert vals[40] >= 0.0  # last_onnx_ms
    assert np.isfinite(vals[41])  # last_pinn_residual


def test_attitude_and_manual_six_axis_modes():
    """V3.5: Orientation tracking (roll/pitch/yaw) and 6-axis manual thruster mode."""
    b_att = AUVSimulationBackend(dt=0.05, controller_mode="fossen", enable_side_fans=True)
    b_att.apply_ui_payload({
        "guidance_mode": "attitude",
        "target_roll_deg": 8.0,
        "target_pitch_deg": -10.0,
        "target_yaw_deg": 45.0,
    })
    for _ in range(240):
        b_att.step(add_sensor_noise=False)
    assert np.degrees(b_att.current_x[5]) == pytest.approx(45.0, abs=3.0)

    b_man = AUVSimulationBackend(dt=0.05, controller_mode="fossen", enable_side_fans=True)
    b_man.apply_ui_payload({"guidance_mode": "manual", "manual_surge": 0.7})
    for _ in range(140):
        b_man.step(add_sensor_noise=False)
    assert b_man.current_x[6] > 1.35  # Forward surge from manual throttle
    assert abs(b_man.last_aft_rpm) > 700.0

    b_man.apply_ui_payload({"manual_surge": 0.0, "manual_sway": 0.6, "manual_yaw": 0.5})
    for _ in range(60):
        b_man.step(add_sensor_noise=False)
    assert abs(b_man.current_x[7]) > 0.15  # Lateral sway
    assert abs(b_man.current_x[11]) > 0.03 # Yaw rate from manual yaw


def test_onnx_calibrated_outputs():
    """Exported sota_pinn_nndo.onnx outputs calibrated physical matrices without NaNs."""
    backend = AUVSimulationBackend(dt=0.05, controller_mode="pinn")
    if backend.ort_session is None:
        pytest.skip("sota_pinn_nndo.onnx not present")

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
    # Surge mass should be calibrated near 177 kg (not 0.06 or 3000)
    assert 150.0 < M_dyn[0, 0, 0] < 210.0
    assert np.all(np.linalg.eigvalsh(M_dyn[0]) > 0.0)


def test_conditioned_pinn_coriolis_and_ood_stability():
    """Conditioned PINN v2 preserves nu^T C(nu) nu == 0 and stays stable across wide T/S OOD shifts."""
    backend = AUVSimulationBackend(dt=0.05, controller_mode="pinn")
    if backend.ort_session is None or not os.path.exists("sota_pinn_nndo_v2.onnx"):
        pytest.skip("sota_pinn_nndo_v2.onnx not present")

    x = np.array([0.0, 0.0, 50.0, 0.0, 0.0, 0.0, 1.1, -0.3, 0.2, 0.1, -0.05, 0.25], dtype=np.float32)
    u = np.array([800.0, 10.0, 0.0, 0.0, 0.0, 0.0], dtype=np.float32)
    e_cold = np.array([4.0, 30.0, compute_seawater_density(4.0, 30.0, 50.0), 1465.0, 0.0], dtype=np.float32)
    e_warm = np.array([30.0, 40.0, compute_seawater_density(30.0, 40.0, 50.0), 1550.0, 0.0], dtype=np.float32)

    m1, c1, d1, _ = backend.query_onnx_diagnostics(x, e_cold, u)
    m2, c2, d2, _ = backend.query_onnx_diagnostics(x, e_warm, u)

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
    a_side = fossen.allocate_actuators(tau_req, nu_r, 1025.0, enable_side_fans=True)
    assert abs(a_side["aft_rpm"]) <= fossen.MAX_AFT_RPM
    assert np.all(np.abs(a_side["fins"]) <= fossen.MAX_FIN_ANGLE + 1e-9)
    assert a_side["tau_actual"][0] == pytest.approx(40.0, abs=0.5)
    assert a_side["tau_actual"][4] == pytest.approx(-2.0, abs=0.2)

    # Compare hover lateral capacity with and without side fans
    nu_hover = np.zeros(6)
    a_base = fossen.allocate_actuators(np.array([0, 180.0, 0, 0, 0, 0]), nu_hover, 1025.0, enable_side_fans=False)
    a_enh = fossen.allocate_actuators(np.array([0, 180.0, 0, 0, 0, 0]), nu_hover, 1025.0, enable_side_fans=True)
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

    # Inject impossible 1200 N force exceeding max 798 N main prop
    backend.apply_ui_payload({"dist_force_x": -1200.0})
    for _ in range(40):
        backend.step(add_sensor_noise=False)
    assert backend.envelope_exceeded is True
    assert backend.last_saturation >= 0.99


def test_udp_drain_and_latch():
    """drain_latest_ui_packets consumes all queued packets and latches latest values."""
    backend = AUVSimulationBackend(dt=0.05)
    rx = socket.socket(socket.AF_INET, socket.SOCK_DGRAM)
    rx.bind(("127.0.0.1", 0))
    rx.setblocking(False)
    tx = socket.socket(socket.AF_INET, socket.SOCK_DGRAM)
    addr = rx.getsockname()

    try:
        tx.sendto(json.dumps({"target_x": 1.0, "ocean_current_x": 5.0}).encode("utf-8"), addr)
        tx.sendto(json.dumps({"target_x": 6.5, "ocean_current_x": -15.0}).encode("utf-8"), addr)
        time.sleep(0.02)
        assert drain_latest_ui_packets(rx, backend) == 2
        assert backend.target_state[0] == pytest.approx(6.5)
        assert backend.injected_cx == pytest.approx(-15.0)

        # V3.8: Discrete reset_sim + init_z must survive coalescing with subsequent packet
        tx.sendto(json.dumps({"reset_sim": True, "init_z": 68.0, "target_x": 0.0, "target_z": 68.0}).encode("utf-8"), addr)
        tx.sendto(json.dumps({"target_x": 6.0, "target_z": 65.0, "reset_sim": False}).encode("utf-8"), addr)
        time.sleep(0.02)
        assert drain_latest_ui_packets(rx, backend) == 2
        assert backend.current_x[2] == pytest.approx(68.0)
        assert backend.target_state[0] == pytest.approx(6.0)
        assert backend.target_state[2] == pytest.approx(65.0)
    finally:
        rx.close()
        tx.close()


def test_four_side_fan_rpms_and_pause_and_vbs_depth_recovery():
    """V3.3: 4 individual side fan RPMs, Pause/Resume freezing sim_time_s, and VBS z=64->50 recovery."""
    # 1. 4 side fan RPMs with sway + yaw thrust
    alloc = fossen.allocate_actuators(
        np.array([20.0, 120.0, 0.0, 0.0, 0.0, 40.0]),
        np.zeros(6),
        1025.0,
        enable_side_fans=True,
    )
    assert "side_fan_rpms" in alloc
    assert len(alloc["side_fan_rpms"]) == 4
    assert np.all(np.abs(alloc["side_fan_rpms"]) <= fossen.SIDE_FAN_MAX_RPM + 1e-6)
    assert np.max(np.abs(alloc["side_fan_rpms"])) > 100.0

    # 2. VBS depth recovery (64 m -> 50 m without false envelope_exceeded)
    backend = AUVSimulationBackend(dt=0.05, controller_mode="fossen", enable_side_fans=True)
    backend.current_x[2] = 64.0
    backend.apply_ui_payload({"target_x": 0.0, "target_y": 0.0, "target_z": 50.0})
    for _ in range(450):
        pkt = backend.step(add_sensor_noise=False)
    assert len(pkt) == 168
    assert abs(backend.current_x[2] - 50.0) < 1.0
    assert backend.envelope_exceeded is False

    # 3. Pause freezes sim_time_s and sets flag bit 8, Resume continues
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
    """V3.4: Velocity setpoint mode tracks surge/sway/heave and packs 42f angular rates + ONNX stats."""
    backend = AUVSimulationBackend(dt=0.05, controller_mode="pinn", enable_side_fans=True)
    backend.apply_ui_payload({
        "guidance_mode": "velocity",
        "target_vx": 1.2,
        "target_vy": 0.35,
        "target_vz": -0.2,
        "current_speed": 0.4,
        "current_dir_deg": 90.0,
    })
    assert backend.current_vel_ned[0] == pytest.approx(0.0, abs=1e-6)
    assert backend.current_vel_ned[1] == pytest.approx(0.4, abs=1e-6)

    pkt = b""
    for _ in range(120):
        pkt = backend.step(add_sensor_noise=False)

    assert len(pkt) == 168
    vals = struct.unpack("42f", pkt)
    assert vals[6] == pytest.approx(1.2, abs=0.15)
    assert vals[7] == pytest.approx(0.35, abs=0.15)
    assert vals[40] >= 0.0  # last_onnx_ms
    assert np.isfinite(vals[41])  # last_pinn_residual


def test_attitude_and_manual_six_axis_modes():
    """V3.5: Orientation tracking (roll/pitch/yaw) and 6-axis manual thruster mode."""
    b_att = AUVSimulationBackend(dt=0.05, controller_mode="fossen", enable_side_fans=True)
    b_att.apply_ui_payload({
        "guidance_mode": "attitude",
        "target_roll_deg": 8.0,
        "target_pitch_deg": -10.0,
        "target_yaw_deg": 45.0,
    })
    for _ in range(240):
        b_att.step(add_sensor_noise=False)
    assert np.degrees(b_att.current_x[5]) == pytest.approx(45.0, abs=3.0)

    b_man = AUVSimulationBackend(dt=0.05, controller_mode="fossen", enable_side_fans=True)
    b_man.apply_ui_payload({"guidance_mode": "manual", "manual_surge": 0.7})
    for _ in range(140):
        b_man.step(add_sensor_noise=False)
    assert b_man.current_x[6] > 1.35  # Forward surge from manual throttle
    assert abs(b_man.last_aft_rpm) > 700.0

    b_man.apply_ui_payload({"manual_surge": 0.0, "manual_sway": 0.6, "manual_yaw": 0.5})
    for _ in range(60):
        b_man.step(add_sensor_noise=False)
    assert abs(b_man.current_x[7]) > 0.15  # Lateral sway
    assert abs(b_man.current_x[11]) > 0.03 # Yaw rate from manual yaw
