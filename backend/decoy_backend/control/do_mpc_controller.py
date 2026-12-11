"""6-DOF vehicle control modes: Position (ILOS/Capture/Hold), Velocity, Attitude (SO(3)), and Manual.

This module computes the desired generalized body wrench tau_des (N, N*m) from the estimated
12-DOF state `x_clean`, optionally adds the OOD-gated PINN hydrodynamic residual, subtracts
the NDO disturbance estimate `tau_d_hat`, and delegates physical actuator mixing to
`physics.propulsion.allocate_actuators`.
"""

from __future__ import annotations

from typing import TYPE_CHECKING

import numpy as np

from ..configuration.parameters import (
    GRAVITY,
    MASS_DRY,
    VBS_MAX_DELTA_VOL,
    VBS_PUMP_RATE,
    VOLUME_BASE,
    Z_B,
    Z_G,
)
from ..physics.fossen_dynamics import (
    compute_coriolis,
    compute_damping,
    compute_restoring_forces,
)
from ..physics.math_utils import euler_to_quat, quat_attitude_error_body, quat_to_rot
from ..physics.propulsion import allocate_actuators

if TYPE_CHECKING:
    from ..simulation.backend import AUVSimulationBackend


def _advance_path_waypoint(backend: AUVSimulationBackend, eta: np.ndarray) -> None:
    """Advance active Patrol (closed loop) or Survey (finite coverage) waypoint when captured."""
    if not (backend.guidance_mode == "position" and backend.path_mode in ("patrol", "survey") and backend.path_waypoints):
        return
    n_wps = len(backend.path_waypoints)
    if backend.path_mode == "survey" and backend.path_completed:
        backend.target_state[0:3] = backend.plan_safe_waypoint(*backend.path_waypoints[-1], is_path_mode=True)
        return

    idx = backend.path_wp_idx % n_wps
    wp_cur = backend.plan_safe_waypoint(*backend.path_waypoints[idx], is_path_mode=True)
    wp_prev = backend.plan_safe_waypoint(*backend.path_waypoints[(idx - 1) % n_wps], is_path_mode=True)
    backend.target_state[0:3] = wp_cur
    seg_dx = float(wp_cur[0] - wp_prev[0])
    seg_dy = float(wp_cur[1] - wp_prev[1])
    seg_len = float(np.hypot(seg_dx, seg_dy))
    dist_wp_2d = float(np.hypot(wp_cur[0] - eta[0], wp_cur[1] - eta[1]))
    is_last_survey = backend.path_mode == "survey" and idx == n_wps - 1
    switch_radius = 1.15 if is_last_survey else (min(2.4, 0.28 * seg_len) if seg_len > 4.0 else 1.65)
    if dist_wp_2d < switch_radius and abs(wp_cur[2] - eta[2]) < 1.8:
        if is_last_survey:
            backend.path_completed = True
        else:
            backend.path_wp_idx = (idx + 1) % n_wps
            backend._leg_start_xy = np.copy(eta[0:2])
            backend._los_y_int = 0.0
            backend.target_state[0:3] = backend.plan_safe_waypoint(
                *backend.path_waypoints[backend.path_wp_idx], is_path_mode=True
            )


def _compute_velocity_reference(backend: AUVSimulationBackend, eta: np.ndarray, nu: np.ndarray) -> tuple[np.ndarray, float]:
    """Compute desired body acceleration `nu_dot_ref` and VBS target in body-velocity mode."""
    backend.mission_state = "IDLE"
    backend.weathervaning_active = False
    backend.last_cross_track_m = 0.0
    backend.last_desired_heading_rad = float(eta[5])
    backend.last_heading_err_rad = 0.0

    if abs(backend.target_vel_body[2]) >= 0.02:
        backend._vel_z_hold = float(eta[2])
        w_ref = float(backend.target_vel_body[2])
        backend._depth_err_int = float(np.clip(backend._depth_err_int * 0.92, -25.0, 25.0))
        vbs_target = float(np.clip(-0.0015 * w_ref, -VBS_MAX_DELTA_VOL, VBS_MAX_DELTA_VOL))
    else:
        z_err_vel = backend._vel_z_hold - float(eta[2])
        backend._depth_err_int = float(np.clip(backend._depth_err_int + z_err_vel * backend.dt, -25.0, 25.0))
        z_dot_cmd = float(np.clip(1.1 * z_err_vel, -0.5, 0.5))
        w_ref = (
            z_dot_cmd + np.sin(eta[4]) * nu[0] - np.cos(eta[4]) * np.sin(eta[3]) * nu[1]
        ) / max(float(np.cos(eta[4]) * np.cos(eta[3])), 0.25)
        vbs_target = float(
            np.clip(-0.0022 * z_err_vel - 0.0003 * backend._depth_err_int, -VBS_MAX_DELTA_VOL, VBS_MAX_DELTA_VOL)
        )

    backend._vel_sp_ramped[0] += float(
        np.clip(backend.target_vel_body[0] - backend._vel_sp_ramped[0], -1.8 * backend.dt, 1.8 * backend.dt)
    )
    backend._vel_sp_ramped[1] += float(
        np.clip(backend.target_vel_body[1] - backend._vel_sp_ramped[1], -0.85 * backend.dt, 0.85 * backend.dt)
    )
    v_ref_body = np.array([backend._vel_sp_ramped[0], backend._vel_sp_ramped[1], w_ref], dtype=np.float64)
    att_err = np.array([backend.target_state[3] - eta[3], backend.target_state[4] - eta[4], 0.0], dtype=np.float64)
    att_err = (att_err + np.pi) % (2.0 * np.pi) - np.pi
    backend._att_err_int[0:2] = np.clip(backend._att_err_int[0:2] + att_err[0:2] * backend.dt, -0.35, 0.35)

    nu_dot_ref = np.zeros(6, dtype=np.float64)
    nu_dot_ref[0:3] = np.array([2.2, 2.0, 3.2]) * (v_ref_body - nu[0:3])
    nu_dot_ref[3:6] = (
        np.array([12.0, 10.0, 0.0]) * att_err
        + np.array([2.5, 2.0, 0.0]) * backend._att_err_int
        - np.array([5.5, 5.2, 2.8]) * nu[3:6]
    )
    return nu_dot_ref, vbs_target


def _compute_attitude_reference(
    backend: AUVSimulationBackend, eta: np.ndarray, nu: np.ndarray, err_pos: np.ndarray
) -> tuple[np.ndarray, float]:
    """Compute decoupled XYZ hold + SO(3) quaternion attitude tracking acceleration."""
    backend.mission_state = "IDLE"
    backend._depth_err_int = float(np.clip(backend._depth_err_int + err_pos[2] * backend.dt, -25.0, 25.0))
    vbs_target = float(
        np.clip(-0.0020 * err_pos[2] - 0.0002 * backend._depth_err_int, -VBS_MAX_DELTA_VOL, VBS_MAX_DELTA_VOL)
    )
    backend.weathervaning_active = False
    backend.last_cross_track_m = 0.0
    backend.last_desired_heading_rad = float(backend.target_state[5])

    target_pitch = float(np.radians(90.0)) if backend.vertical_sonar_mode else float(backend.target_state[4])
    q_des = euler_to_quat(float(backend.target_state[3]), target_pitch, float(backend.target_state[5]))
    use_so3 = backend.vertical_sonar_mode or abs(target_pitch) > np.radians(55.0) or abs(eta[4]) > np.radians(55.0)
    q_cur = backend.q_bn if use_so3 else euler_to_quat(float(eta[3]), float(eta[4]), float(eta[5]))
    rot_err_body = quat_attitude_error_body(q_cur, q_des)
    R_cur = quat_to_rot(q_cur)
    err_body_lin = R_cur.T @ err_pos
    backend.last_heading_err_rad = float(rot_err_body[2])
    backend._att_err_int = np.clip(backend._att_err_int + rot_err_body * backend.dt, -0.4, 0.4)

    pos_smooth_lin = np.tanh(err_body_lin) * np.minimum(np.abs(err_body_lin), 2.0)
    att_smooth = np.tanh(rot_err_body * 2.2)
    att_kp_lin = np.array([1.2, 1.2, 1.8], dtype=np.float64)
    att_kp_rot = np.array([4.8, 4.8, 4.4], dtype=np.float64)
    att_ki_rot = np.array([2.2, 2.2, 1.0], dtype=np.float64)
    att_kd = np.array([3.0, 3.0, 4.2, 3.4, 3.8, 3.4], dtype=np.float64)
    nu_dot_ref = np.concatenate((
        att_kp_lin * pos_smooth_lin,
        att_kp_rot * att_smooth + att_ki_rot * backend._att_err_int,
    )) - att_kd * nu
    return nu_dot_ref, vbs_target


def _compute_manual_command(backend: AUVSimulationBackend, eta: np.ndarray, nu: np.ndarray, rho: float) -> np.ndarray:
    """Compute fly-by-wire 6-axis manual pilot wrench with depth hold & pitch/roll SAS."""
    backend.mission_state = "IDLE"
    for ax_idx in range(6):
        target_ax = backend.manual_axes[ax_idx]
        rate = 6.0 if abs(target_ax) < abs(backend._manual_ramped[ax_idx]) else 2.8
        max_step = rate * backend.dt
        backend._manual_ramped[ax_idx] += float(
            np.clip(target_ax - backend._manual_ramped[ax_idx], -max_step, max_step)
        )

    if abs(backend._manual_ramped[2]) >= 0.05:
        backend._manual_z_hold = float(eta[2])
        backend._depth_err_int = 0.0
        vbs_target = float(np.clip(-0.0025 * backend._manual_ramped[2], -VBS_MAX_DELTA_VOL, VBS_MAX_DELTA_VOL))
        heave_sas = 0.0
    else:
        z_err_man = backend._manual_z_hold - float(eta[2])
        backend._depth_err_int = float(np.clip(backend._depth_err_int + z_err_man * backend.dt, -20.0, 20.0))
        z_dot_man = (
            -np.sin(eta[4]) * nu[0]
            + np.cos(eta[4]) * np.sin(eta[3]) * nu[1]
            + np.cos(eta[4]) * np.cos(eta[3]) * nu[2]
        )
        vbs_target = float(
            np.clip(-0.0020 * z_err_man - 0.0002 * backend._depth_err_int, -VBS_MAX_DELTA_VOL, VBS_MAX_DELTA_VOL)
        )
        heave_sas = 110.0 * np.tanh(z_err_man) - 180.0 * z_dot_man

    backend.weathervaning_active = False
    backend.last_cross_track_m = 0.0
    backend.last_desired_heading_rad = float(eta[5])
    backend.last_heading_err_rad = 0.0

    manual_scales = np.array([360.0, 165.0, 95.0, 22.0, 34.0, 48.0], dtype=np.float64)
    u_dot_est = (nu[0] - backend._prev_u_cmd_est) / max(backend.dt, 1e-3)
    backend._prev_u_cmd_est = float(nu[0])
    cg_pitch_ff = MASS_DRY * Z_G * float(np.clip(u_dot_est, -3.5, 3.5))
    c_rot_stab = compute_coriolis(nu, rho=rho)[3:6]

    sway_sas = -65.0 * nu[1] if abs(backend._manual_ramped[1]) < 0.05 else -18.0 * nu[1]
    roll_trim = (-95.0 * eta[3] - 26.0 * nu[3]) if abs(backend._manual_ramped[3]) < 0.05 else -12.0 * nu[3]
    pitch_trim = (
        (-140.0 * eta[4] - 42.0 * nu[4] + cg_pitch_ff)
        if abs(backend._manual_ramped[4]) < 0.05
        else (-18.0 * nu[4] + cg_pitch_ff)
    )
    yaw_sas = -45.0 * nu[5] if abs(backend._manual_ramped[5]) < 0.05 else -14.0 * nu[5]

    tau_manual = manual_scales * backend._manual_ramped - np.array([42.0, 0.0, 28.0, 6.0, 12.0, 0.0]) * nu
    tau_manual[1] += sway_sas
    tau_manual[2] += heave_sas
    tau_manual[3] += roll_trim
    tau_manual[4] += pitch_trim
    tau_manual[5] += yaw_sas
    tau_manual[3:6] += c_rot_stab

    g_passive = compute_restoring_forces(eta, rho, 0.0)
    g_passive[3:6] = 0.0
    vbs_delta = float(
        np.clip(vbs_target - backend.current_env[4], -VBS_PUMP_RATE * backend.dt, VBS_PUMP_RATE * backend.dt)
    )
    backend.current_env[4] += vbs_delta

    alloc = allocate_actuators(
        tau_manual + g_passive,
        nu,
        rho,
        enable_side_fans=backend.enable_side_fans,
        actuator_config=backend.actuator_config,
    )
    tau_cmd = np.copy(alloc["tau_actual"])
    tau_cmd[0:3] = np.clip(tau_cmd[0:3], -800.0, 800.0)
    tau_cmd[3:6] = np.clip(tau_cmd[3:6], -120.0, 120.0)
    backend.last_tau_cmd = tau_cmd
    backend.last_aft_rpm = alloc["aft_rpm"]
    backend.last_side_fan_rpm = alloc["side_fan_rpm"]
    backend.last_side_fan_rpms = alloc["side_fan_rpms"]
    backend.last_vert_fan_rpms = alloc["vert_fan_rpms"]
    backend.last_fins = alloc["fins"]
    backend.last_saturation = alloc["saturation"]
    backend.last_onnx_ms = 0.0
    backend.last_pinn_residual = 0.0
    backend.envelope_exceeded = bool(alloc["saturation"] >= 0.99)
    return backend.last_tau_cmd


def _compute_position_reference(
    backend: AUVSimulationBackend, eta: np.ndarray, nu: np.ndarray, err_pos: np.ndarray, dist_xy: float
) -> tuple[np.ndarray, float, bool]:
    """Compute Adaptive ILOS transit / capture / hold reference acceleration and VBS target."""
    c_ps, s_ps = np.cos(eta[5]), np.sin(eta[5])
    backend._depth_err_int = float(np.clip(backend._depth_err_int + err_pos[2] * backend.dt, -25.0, 25.0))
    vbs_target = float(
        np.clip(-0.0020 * err_pos[2] - 0.0002 * backend._depth_err_int, -VBS_MAX_DELTA_VOL, VBS_MAX_DELTA_VOL)
    )
    lat_cap = 160.0 if backend.enable_side_fans else 55.0

    leg_dx = float(backend.target_state[0] - backend._leg_start_xy[0])
    leg_dy = float(backend.target_state[1] - backend._leg_start_xy[1])
    leg_len = float(np.hypot(leg_dx, leg_dy))
    if leg_len >= 1.0:
        alpha_k = float(np.arctan2(leg_dy, leg_dx))
        y_e = float(
            -(eta[0] - backend._leg_start_xy[0]) * np.sin(alpha_k)
            + (eta[1] - backend._leg_start_xy[1]) * np.cos(alpha_k)
        )
    else:
        alpha_k = float(np.arctan2(err_pos[1], err_pos[0])) if dist_xy > 0.25 else float(backend.target_state[5])
        y_e = 0.0
    backend.last_cross_track_m = y_e

    dist_3d = float(np.linalg.norm(err_pos))
    v_horiz = float(np.hypot(nu[0], nu[1]))
    h_target_err = abs(float(((backend.target_state[5] - eta[5] + np.pi) % (2.0 * np.pi)) - np.pi))

    guided_target = np.copy(backend.target_state)
    if backend.path_mode in ("patrol", "survey"):
        if backend.path_mode == "survey" and backend.path_completed:
            backend.mission_state = "HOLD" if dist_3d < 1.35 else "CAPTURE"
            backend._hold_latched = backend.mission_state == "HOLD"
            in_transit = False
        else:
            backend.mission_state = "PATH_FOLLOWING"
            backend._hold_latched = False
            in_transit = dist_xy >= 1.2
    else:
        if backend._hold_latched:
            if dist_3d > 1.35:
                backend._hold_latched = False
                backend._capture_dwell_s = 0.0
                backend.mission_state = "RECOVERY"
                in_transit = dist_xy >= 1.25
            else:
                backend.mission_state = "HOLD"
                in_transit = False
        elif dist_xy > 5.0:
            backend.mission_state = "PATH_FOLLOWING"
            backend._capture_dwell_s = 0.0
            in_transit = True
        elif dist_xy > 0.95:
            backend.mission_state = "APPROACH"
            backend._capture_dwell_s = 0.0
            in_transit = True
        else:
            backend.mission_state = "CAPTURE"
            in_transit = False
            if dist_3d <= 0.60 and v_horiz <= 0.25 and h_target_err <= np.radians(12.0):
                backend._capture_dwell_s += backend.dt
                if backend._capture_dwell_s >= 0.50:
                    backend._hold_latched = True
                    backend.mission_state = "HOLD"
            else:
                backend._capture_dwell_s = max(0.0, backend._capture_dwell_s - 0.5 * backend.dt)

    # Low-pass NDO estimate for Schmitt-trigger weathervaning (avoids wave-crest chatter)
    backend._ndo_wv_filt = 0.06 * backend.tau_d_hat + 0.94 * backend._ndo_wv_filt
    wv_ned_x = c_ps * backend._ndo_wv_filt[0] - s_ps * backend._ndo_wv_filt[1]
    wv_ned_y = s_ps * backend._ndo_wv_filt[0] + c_ps * backend._ndo_wv_filt[1]
    wv_lat_abs = abs(float(backend._ndo_wv_filt[1]))
    wv_hi = (0.65 if in_transit else 0.85) * lat_cap
    wv_lo = 0.45 * lat_cap

    if in_transit:
        delta = float(np.clip(0.85 * dist_xy, 2.5, 5.5))
        along_overshoot = float(-err_pos[0] * np.cos(alpha_k) - err_pos[1] * np.sin(alpha_k))
        if (backend.path_mode == "waypoint" and along_overshoot > -0.25) or along_overshoot > 0.35:
            psi_los = float(np.arctan2(err_pos[1], err_pos[0]))
            backend._los_y_int = 0.0
        else:
            backend._los_y_int = float(
                np.clip(
                    backend._los_y_int + y_e * backend.dt * (delta / max(np.hypot(delta, y_e), 1e-3)),
                    -5.0,
                    5.0,
                )
            )
            psi_los = alpha_k + float(np.arctan(-(y_e + 0.14 * backend._los_y_int) / delta))

        if wv_lat_abs > wv_hi or (backend.weathervaning_active and wv_lat_abs > wv_lo):
            req_x = err_pos[0] * 18.0 - wv_ned_x
            req_y = err_pos[1] * 18.0 - wv_ned_y
            if np.hypot(req_x, req_y) > 1.0:
                psi_los = float(np.arctan2(req_y, req_x))
                backend.weathervaning_active = True
        else:
            backend.weathervaning_active = False

        yaw_step = float(((psi_los - backend._guided_psi + np.pi) % (2.0 * np.pi)) - np.pi)
        max_yaw_step = np.radians(28.0 if backend.path_mode in ("patrol", "survey") else 32.0) * backend.dt
        backend._guided_psi = float(
            ((backend._guided_psi + np.clip(yaw_step, -max_yaw_step, max_yaw_step) + np.pi) % (2.0 * np.pi)) - np.pi
        )
        guided_target[5] = backend._guided_psi
    elif (wv_lat_abs > 0.85 * lat_cap and dist_xy > 0.55) or (
        backend.weathervaning_active and wv_lat_abs > 0.55 * lat_cap and dist_xy > 0.30
    ):
        req_x = err_pos[0] * 18.0 - wv_ned_x
        req_y = err_pos[1] * 18.0 - wv_ned_y
        psi_des = float(backend._guided_psi)
        if np.hypot(req_x, req_y) > 1.0:
            psi_des = float(np.arctan2(req_y, req_x))
            backend.weathervaning_active = True
        yaw_step = float(((psi_des - backend._guided_psi + np.pi) % (2.0 * np.pi)) - np.pi)
        max_yaw_step = np.radians(32.0) * backend.dt
        backend._guided_psi = float(
            ((backend._guided_psi + np.clip(yaw_step, -max_yaw_step, max_yaw_step) + np.pi) % (2.0 * np.pi)) - np.pi
        )
        guided_target[5] = backend._guided_psi
    else:
        backend.weathervaning_active = False
        yaw_step = float(((backend.target_state[5] - backend._guided_psi + np.pi) % (2.0 * np.pi)) - np.pi)
        max_yaw_step = np.radians(34.0) * backend.dt
        backend._guided_psi = float(
            ((backend._guided_psi + np.clip(yaw_step, -max_yaw_step, max_yaw_step) + np.pi) % (2.0 * np.pi)) - np.pi
        )
        guided_target[5] = backend._guided_psi

    err_eta = guided_target[0:6] - eta
    err_eta[3:6] = (err_eta[3:6] + np.pi) % (2.0 * np.pi) - np.pi
    backend.last_desired_heading_rad = float(guided_target[5])
    backend.last_heading_err_rad = float(err_eta[5])
    err_body = np.copy(err_eta)
    err_body[0] = c_ps * err_eta[0] + s_ps * err_eta[1]
    err_body[1] = -s_ps * err_eta[0] + c_ps * err_eta[1]

    if backend.vertical_sonar_mode:
        target_pitch = float(np.radians(90.0))
        backend._vertical_blend_pitch += float(
            np.clip(target_pitch - backend._vertical_blend_pitch, -np.radians(24.0) * backend.dt, np.radians(24.0) * backend.dt)
        )
        q_des = euler_to_quat(0.0, backend._vertical_blend_pitch, float(backend.target_state[5]))
        rot_err = quat_attitude_error_body(backend.q_bn, q_des)
        R_cur = quat_to_rot(backend.q_bn)
        err_body_3d = R_cur.T @ err_pos
        backend.mission_state = "HOLD" if dist_3d <= 0.75 else "APPROACH"
        backend.weathervaning_active = False
        backend.last_desired_heading_rad = float(backend.target_state[5])
        backend.last_heading_err_rad = float(rot_err[2])
        pos_s = np.tanh(err_body_3d) * np.minimum(np.abs(err_body_3d), 2.0)
        rot_s = np.tanh(rot_err * 2.4)
        if float(np.linalg.norm(rot_err)) > 0.18:
            pos_s[1:3] *= 0.35
        nu_dot_ref = np.array([
            1.65 * pos_s[0] - 3.2 * nu[0],
            1.45 * pos_s[1] - 3.2 * nu[1],
            1.45 * pos_s[2] - 3.2 * nu[2],
            4.8 * rot_s[0] - 3.6 * nu[3],
            5.2 * rot_s[1] - 4.0 * nu[4],
            4.0 * rot_s[2] - 3.4 * nu[5],
        ], dtype=np.float64)
        return nu_dot_ref, vbs_target, in_transit

    backend._vertical_blend_pitch = float(eta[4])
    pos_smooth = np.tanh(err_body) * np.minimum(np.abs(err_body), 2.0)
    pos_smooth[3:6] = np.tanh(err_body[3:6] * 2.0)
    kp_eff = np.array([1.25, 1.35, 1.45, 3.2, 3.2, 3.0], dtype=np.float64)
    kd_eff = np.array([3.2, 3.2, 4.2, 3.2, 3.6, 3.4], dtype=np.float64)
    nu_dot_hold = kp_eff * pos_smooth - kd_eff * nu
    nu_dot_hold[2] = 4.2 * (1.30 * float(np.tanh(0.30 * err_body[2])) - nu[2])
    if abs(eta[4]) > np.radians(55.0):
        rot_lvl = quat_attitude_error_body(backend.q_bn, euler_to_quat(0.0, 0.0, float(guided_target[5])))
        nu_dot_hold[3:6] = 4.6 * np.tanh(rot_lvl * 2.2) - np.array([3.8, 4.0, 3.4]) * nu[3:6]

    if not in_transit:
        backend._u_cruise_filt = float(nu[0])
        return nu_dot_hold, vbs_target, in_transit

    cos_raw = float(np.cos(err_eta[5]))
    heading_cos = max(0.0, cos_raw)
    cos_factor = max(0.32, heading_cos) if cos_raw >= 0.0 else max(0.0, 0.32 * (1.0 + cos_raw))
    if backend.path_mode in ("patrol", "survey"):
        u_target = min(1.65, max(0.75, 0.62 * dist_xy)) * (max(0.28, heading_cos) if cos_raw >= 0.0 else 0.0)
    else:
        u_brake = float(np.sqrt(2.0 * 0.56 * max(dist_xy - 0.25, 0.0)))
        u_mag = min(2.25, u_brake, 0.80 * dist_xy)
        if backend.weathervaning_active and err_body[0] < -0.15:
            u_target = -min(0.65, 0.55 * abs(float(err_body[0])))
        else:
            u_target = u_mag * cos_factor

    backend._u_cruise_filt += float(np.clip(u_target - backend._u_cruise_filt, -2.4 * backend.dt, 2.4 * backend.dt))
    u_cruise = backend._u_cruise_filt
    nu_dot_transit = np.zeros(6, dtype=np.float64)
    nu_dot_transit[0] = 2.6 * (u_cruise - nu[0])
    nu_dot_transit[1] = 1.35 * float(np.tanh(err_body[1])) - 3.4 * nu[1]
    nu_dot_transit[2] = 4.2 * (1.30 * float(np.tanh(0.30 * err_body[2])) - nu[2])
    if abs(eta[4]) > np.radians(55.0):
        rot_lvl = quat_attitude_error_body(backend.q_bn, euler_to_quat(0.0, 0.0, float(guided_target[5])))
        nu_dot_transit[3] = 5.0 * float(np.tanh(rot_lvl[0] * 2.2)) - 4.2 * nu[3]
        nu_dot_transit[4] = 5.4 * float(np.tanh(rot_lvl[1] * 2.2)) - 4.4 * nu[4]
        nu_dot_transit[5] = 3.2 * float(np.tanh(rot_lvl[2] * 2.0)) - 3.4 * nu[5]
    else:
        nu_dot_transit[3] = 7.5 * (-eta[3]) - 4.8 * nu[3]
        nu_dot_transit[4] = 8.5 * (-eta[4]) - 5.2 * nu[4]
        nu_dot_transit[5] = 2.6 * float(np.tanh(err_eta[5] * 1.7)) - 3.4 * nu[5]

    t_blend = 1.0 if backend.path_mode in ("patrol", "survey") else float(np.clip((dist_xy - 1.25) / 1.25, 0.0, 1.0))
    nu_dot_ref = (1.0 - t_blend) * nu_dot_hold + t_blend * nu_dot_transit
    return nu_dot_ref, vbs_target, in_transit


def compute_do_mpc_command(backend: AUVSimulationBackend, x_clean: np.ndarray, rho: float) -> np.ndarray:
    """Compute cascaded guidance + DO-MPC + optional PINN residual + actuator allocation."""
    eta = x_clean[0:6]
    nu = x_clean[6:12]

    _advance_path_waypoint(backend, eta)

    if float(np.hypot(backend.target_state[0] - backend._last_wp_xy[0], backend.target_state[1] - backend._last_wp_xy[1])) > 0.5:
        backend._leg_start_xy = np.copy(eta[0:2])
        backend._last_wp_xy = np.copy(backend.target_state[0:2])
        backend._los_y_int = 0.0
        if backend.path_mode == "waypoint":
            backend._hold_latched = False
            backend._capture_dwell_s = 0.0

    err_pos = backend.target_state[0:3] - eta[0:3]
    dist_xy = float(np.hypot(err_pos[0], err_pos[1]))
    in_transit = False

    if backend.guidance_mode == "velocity":
        nu_dot_ref, vbs_target = _compute_velocity_reference(backend, eta, nu)
    elif backend.guidance_mode == "attitude":
        nu_dot_ref, vbs_target = _compute_attitude_reference(backend, eta, nu, err_pos)
    elif backend.guidance_mode == "manual":
        return _compute_manual_command(backend, eta, nu, rho)
    else:
        nu_dot_ref, vbs_target, in_transit = _compute_position_reference(backend, eta, nu, err_pos, dist_xy)

    if backend.vertical_sonar_mode or abs(eta[4]) > np.radians(45.0):
        vbs_target = 0.0
    vbs_delta = float(
        np.clip(vbs_target - backend.current_env[4], -VBS_PUMP_RATE * backend.dt, VBS_PUMP_RATE * backend.dt)
    )
    backend.current_env[4] += vbs_delta

    if backend.guidance_mode == "position" and not (backend.vertical_sonar_mode or abs(eta[4]) > np.radians(45.0)):
        vbs_blend = float(np.clip(1.0 - abs(err_pos[2]) / 0.45, 0.0, 1.0))
        g_ctrl_vol = vbs_blend * backend.current_env[4]
    else:
        g_ctrl_vol = 0.0

    use_q_ctrl = backend.vertical_sonar_mode or abs(eta[4]) > np.radians(55.0)
    q_ctrl = backend.q_bn if use_q_ctrl else euler_to_quat(float(eta[3]), float(eta[4]), float(eta[5]))
    d_ctrl = quat_to_rot(q_ctrl)[2, :]
    W_p = MASS_DRY * GRAVITY
    B_p = rho * GRAVITY * (VOLUME_BASE + g_ctrl_vol)
    g_passive = np.array([
        -(W_p - B_p) * d_ctrl[0],
        -(W_p - B_p) * d_ctrl[1],
        -(W_p - B_p) * d_ctrl[2],
        (Z_G * W_p - Z_B * B_p) * d_ctrl[1],
        -(Z_G * W_p - Z_B * B_p) * d_ctrl[0],
        0.0,
    ], dtype=np.float64)

    M_rho, M_rho_inv = backend._get_mass_and_inv(rho)
    c_fossen = compute_coriolis(nu, rho=rho)
    d_fossen = -compute_damping(nu, rho=rho, viscosity=backend.viscosity)
    tau_fossen = M_rho @ nu_dot_ref + c_fossen + d_fossen + g_passive

    if backend.controller_mode == "pinn" and backend.ort_session is not None:
        tau_mpc, onnx_ms, pinn_res = backend._pinn_runtime.compute_blended_wrench(
            x_clean=x_clean,
            current_env=backend.current_env,
            last_tau_cmd=backend.last_tau_cmd,
            nu_dot_ref=nu_dot_ref,
            tau_fossen=tau_fossen,
            M_rho=M_rho,
            M_rho_inv=M_rho_inv,
            c_fossen=c_fossen,
            rho=rho,
            viscosity=backend.viscosity,
            vertical_sonar_mode=backend.vertical_sonar_mode,
        )
        backend.last_onnx_ms = onnx_ms
        backend.last_pinn_residual = pinn_res
    else:
        backend.last_onnx_ms = 0.0
        backend.last_pinn_residual = 0.0
        backend._pinn_runtime.res_filt *= 0.8
        tau_mpc = tau_fossen

    tau_des = tau_mpc - backend.tau_d_hat
    alloc = allocate_actuators(
        tau_des,
        nu,
        rho,
        enable_side_fans=backend.enable_side_fans,
        actuator_config=backend.actuator_config,
    )
    tau_cmd = np.copy(alloc["tau_actual"])
    tau_cmd[0:3] = np.clip(tau_cmd[0:3], -1080.0, 1080.0)
    tau_cmd[3:6] = np.clip(tau_cmd[3:6], -140.0, 140.0)

    backend.last_tau_cmd = tau_cmd
    backend.last_aft_rpm = alloc["aft_rpm"]
    backend.last_side_fan_rpm = alloc["side_fan_rpm"]
    backend.last_side_fan_rpms = alloc["side_fan_rpms"]
    backend.last_vert_fan_rpms = alloc["vert_fan_rpms"]
    max_fin_delta = np.radians(140.0) * backend.dt
    backend.last_fins = backend.last_fins + np.clip(alloc["fins"] - backend.last_fins, -max_fin_delta, max_fin_delta)
    backend.last_saturation = alloc["saturation"]

    if backend.guidance_mode == "velocity":
        backend.envelope_exceeded = bool(
            alloc["saturation"] >= 0.99 and np.linalg.norm(backend.target_vel_body - nu[0:3]) > 0.4
        )
    else:
        transient_turn = (
            in_transit
            and dist_xy > 1.2
            and abs(backend.injected_cx) < 300.0
            and np.linalg.norm(backend.current_vel_ned[0:2]) < 1.2
        )
        backend.envelope_exceeded = bool(
            alloc["saturation"] >= 0.99 and np.linalg.norm(err_pos) > 1.2 and not transient_turn
        )
    return backend.last_tau_cmd
