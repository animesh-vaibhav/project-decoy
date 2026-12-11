"""Fossen 6-DOF underwater vehicle dynamics, Airy surface waves, and RK4 integrator.

Governing body-frame equation of motion:
    M(rho) * nu_dot + C_RB(nu) * nu + C_A(nu_r, rho) * nu_r + D(nu_r, rho, mu) * nu_r + g(eta)
        = tau_act + tau_disturbance + tau_wave
where:
  - eta = [x, y, z, phi, theta, psi]^T (NED position in m, ZYX Euler in rad)
  - nu  = [u, v, w, p, q, r]^T (body linear velocity in m/s, body angular rates in rad/s)
  - nu_r = nu - [R_bn^T * v_fluid_ned, 0, 0, 0]^T (fluid-relative body velocity)
"""

from __future__ import annotations

import numpy as np

from ..configuration.parameters import (
    DIAMETER,
    D_LIN,
    D_QUAD,
    GRAVITY,
    HULL_RADIUS_M,
    I_XX,
    I_YY,
    I_ZZ,
    K_p_dot,
    LENGTH,
    MASS_DRY,
    M_q_dot,
    N_r_dot,
    REF_RHO,
    VOLUME_BASE,
    X_u_dot,
    Y_v_dot,
    Z_B,
    Z_G,
    Z_w_dot,
)
from .math_utils import REF_VISCOSITY
from .propulsion import compute_actuator_forces


def get_mass_matrix(rho: float = REF_RHO) -> np.ndarray:
    """Build the 6x6 symmetric positive-definite total mass matrix M(rho) = M_RB + M_A(rho).

    Off-diagonal entries +/- m * Z_G couple surge-pitch and sway-roll because the center
    of gravity lies Z_G = 0.025 m below the body coordinate origin.
    """
    M_rb = np.diag([MASS_DRY, MASS_DRY, MASS_DRY, I_XX, I_YY, I_ZZ])
    M_rb[0, 4] = MASS_DRY * Z_G
    M_rb[1, 3] = -MASS_DRY * Z_G
    M_rb[3, 1] = -MASS_DRY * Z_G
    M_rb[4, 0] = MASS_DRY * Z_G

    rho_scale = rho / REF_RHO
    M_a = -rho_scale * np.diag([X_u_dot, Y_v_dot, Z_w_dot, K_p_dot, M_q_dot, N_r_dot])
    return M_rb + M_a


M_TOTAL = get_mass_matrix(REF_RHO)
M_INV = np.linalg.inv(M_TOTAL)


def compute_coriolis(nu, nu_r=None, rho: float = REF_RHO) -> np.ndarray:
    """Compute rigid-body and added-mass Coriolis/centripetal vector C_RB(nu)*nu + C_A(nu_r)*nu_r.

    Includes the CG offset Z_G coupling so C_RB(nu) is consistent with M_RB and strictly
    energy-conserving (nu^T * C(nu) * nu == 0) in zero current.
    """
    u, v, w, p, q, r = nu
    nu_rel = nu if nu_r is None else nu_r
    ur, vr, wr, pr, qr, rr = nu_rel
    rho_scale = rho / REF_RHO

    # Rigid-body generalized linear & angular momentum with r_g = [0, 0, Z_G]
    p_rb = np.array([
        MASS_DRY * (u + q * Z_G),
        MASS_DRY * (v - p * Z_G),
        MASS_DRY * w,
    ])
    pi_rb = np.array([
        I_XX * p - MASS_DRY * Z_G * v,
        I_YY * q + MASS_DRY * Z_G * u,
        I_ZZ * r,
    ])

    omega = np.array([p, q, r])
    v_lin = np.array([u, v, w])
    c_rb_lin = np.cross(omega, p_rb)
    c_rb_ang = np.cross(omega, pi_rb) + np.cross(v_lin, p_rb)

    # Added-mass generalized momentum using fluid-relative velocity nu_r and density rho
    p_a = rho_scale * np.array([-X_u_dot * ur, -Y_v_dot * vr, -Z_w_dot * wr])
    pi_a = rho_scale * np.array([-K_p_dot * pr, -M_q_dot * qr, -N_r_dot * rr])
    omega_r = np.array([pr, qr, rr])
    v_r = np.array([ur, vr, wr])
    c_a_lin = np.cross(omega_r, p_a)
    c_a_ang = np.cross(omega_r, pi_a) + np.cross(v_r, p_a)

    return np.concatenate((c_rb_lin + c_a_lin, c_rb_ang + c_a_ang))


def compute_damping(nu_r, rho: float = REF_RHO, viscosity: float = REF_VISCOSITY) -> np.ndarray:
    """Compute signed hydrodynamic damping wrench -D(nu_r, rho, mu) * nu_r (N, N*m).

    Note the sign convention: returns the *negative* dissipative wrench acting on the hull,
    so equations of motion add `+ d_forces` on the RHS. Includes aft X-fin / Kort-shroud
    weathervane restoring moments opposing added-mass Munk instability at forward speed.
    """
    visc_scale = viscosity / REF_VISCOSITY
    rho_scale = rho / REF_RHO
    d_lin = D_LIN * visc_scale
    d_quad = D_QUAD * rho_scale
    f_damp = -(d_lin * nu_r + d_quad * np.abs(nu_r) * nu_r)

    u_fwd = max(float(nu_r[0]), 0.0)
    u_spd = abs(float(nu_r[0]))
    if u_spd > 1e-6:
        f_damp[3] -= 4.0 * rho_scale * u_spd * nu_r[3]
        f_damp[4] -= 95.0 * rho_scale * u_fwd * nu_r[2] + 85.0 * rho_scale * u_spd * nu_r[4]
        f_damp[5] += 95.0 * rho_scale * u_fwd * nu_r[1] - 85.0 * rho_scale * u_spd * nu_r[5]

    return f_damp


def compute_restoring_forces(eta, rho: float, vbs_volume: float) -> np.ndarray:
    """Compute hydrostatic restoring vector g(eta) from weight W, buoyancy B, and CG/CB separation."""
    phi, theta = eta[3], eta[4]
    W = MASS_DRY * GRAVITY
    displaced_vol = VOLUME_BASE + vbs_volume
    B = rho * GRAVITY * displaced_vol

    g_eta = np.zeros(6)
    g_eta[0] = (W - B) * np.sin(theta)
    g_eta[1] = -(W - B) * np.cos(theta) * np.sin(phi)
    g_eta[2] = -(W - B) * np.cos(theta) * np.cos(phi)
    g_eta[3] = (Z_G * W - Z_B * B) * np.cos(theta) * np.sin(phi)
    g_eta[4] = (Z_G * W - Z_B * B) * np.sin(theta)
    g_eta[5] = 0.0
    return g_eta


def compute_rotation_matrix(eta) -> np.ndarray:
    """Compute 3x3 body-to-NED rotation matrix R_bn(phi, theta, psi)."""
    phi, theta, psi = eta[3], eta[4], eta[5]
    c_phi, s_phi = np.cos(phi), np.sin(phi)
    c_th, s_th = np.cos(theta), np.sin(theta)
    c_ps, s_ps = np.cos(psi), np.sin(psi)
    return np.array([
        [c_ps * c_th, c_ps * s_th * s_phi - s_ps * c_phi, c_ps * s_th * c_phi + s_ps * s_phi],
        [s_ps * c_th, s_ps * s_th * s_phi + c_ps * c_phi, s_ps * s_th * c_phi - c_ps * s_phi],
        [-s_th,       c_th * s_phi,                       c_th * c_phi],
    ])


def compute_kinematics(eta, nu) -> np.ndarray:
    """Transform body velocities nu to Earth-fixed NED derivatives eta_dot = J(eta) * nu."""
    phi, theta = eta[3], eta[4]
    c_phi, s_phi = np.cos(phi), np.sin(phi)
    c_th = np.cos(theta)
    t_th = np.tan(theta)

    R = compute_rotation_matrix(eta)
    T = np.array([
        [1.0, s_phi * t_th,  c_phi * t_th],
        [0.0, c_phi,        -s_phi],
        [0.0, s_phi / c_th,  c_phi / c_th],
    ])

    pos_dot = np.dot(R, nu[0:3])
    rot_dot = np.dot(T, nu[3:6])
    return np.concatenate((pos_dot, rot_dot))


def compute_wave_velocity_and_forces(
    eta: np.ndarray,
    sim_time_s: float,
    wave_height: float,
    wave_period: float,
    wave_dir_deg: float,
    rho: float,
) -> tuple[np.ndarray, np.ndarray]:
    """Compute deep-water Airy wave orbital velocity (NED, m/s) and Froude-Krylov wrench (N, N*m)."""
    if wave_height <= 1e-4 or wave_period <= 0.1:
        return np.zeros(3, dtype=np.float64), np.zeros(6, dtype=np.float64)

    amp = 0.5 * float(wave_height)
    omega = 2.0 * np.pi / max(float(wave_period), 1.0)
    k = (omega ** 2) / GRAVITY
    depth = max(float(eta[2]), 0.0)
    atten = float(np.exp(-k * depth))

    dir_rad = np.radians(float(wave_dir_deg))
    c_dir, s_dir = np.cos(dir_rad), np.sin(dir_rad)
    phase = k * (float(eta[0]) * c_dir + float(eta[1]) * s_dir) - omega * float(sim_time_s)
    c_ph, s_ph = np.cos(phase), np.sin(phase)

    u_orb = amp * omega * atten * c_ph
    w_orb = -amp * omega * atten * s_ph
    v_wave_ned = np.array([u_orb * c_dir, u_orb * s_dir, w_orb], dtype=np.float64)

    slope = amp * k * atten
    buoy_ref = rho * GRAVITY * VOLUME_BASE
    f_heave = 0.35 * buoy_ref * slope * s_ph
    m_pitch = 0.25 * buoy_ref * LENGTH * slope * c_ph * c_dir
    m_roll = 0.25 * buoy_ref * (0.28 * DIAMETER) * slope * c_ph * s_dir
    tau_wave = np.array([0.0, 0.0, f_heave, m_roll, m_pitch, 0.0], dtype=np.float64)
    return v_wave_ned, tau_wave


def compute_relative_velocity(eta, nu, current_vel_ned) -> np.ndarray:
    """Compute fluid-relative body velocity nu_r = nu - [R_bn^T * v_c_ned, 0, 0, 0]."""
    if current_vel_ned is None:
        return nu
    R = compute_rotation_matrix(eta)
    v_c_body = np.dot(R.T, current_vel_ned[0:3])
    nu_r = np.copy(nu)
    nu_r[0:3] -= v_c_body
    return nu_r


def waterline_submerged_fraction(z_m: float) -> float:
    """Return submerged hull volume fraction [0..1] across free surface z in [-R, +R]."""
    if z_m >= HULL_RADIUS_M:
        return 1.0
    if z_m <= -HULL_RADIUS_M:
        return 0.0
    return float(np.clip((z_m + HULL_RADIUS_M) / (2.0 * HULL_RADIUS_M), 0.0, 1.0))


def state_derivatives(
    state,
    control,
    tau_disturbance,
    vbs_vol: float,
    rho: float,
    current_vel_ned=None,
    viscosity: float = REF_VISCOSITY,
) -> np.ndarray:
    """Compute 12-DOF open-loop state derivatives [eta_dot, nu_dot] for RK4 dataset integration."""
    eta = state[0:6]
    nu = state[6:12]
    nu_r = compute_relative_velocity(eta, nu, current_vel_ned)

    eta_dot = compute_kinematics(eta, nu)
    tau_act = compute_actuator_forces(nu_r, control, rho)
    c_forces = compute_coriolis(nu, nu_r=nu_r, rho=rho)
    d_forces = compute_damping(nu_r, rho=rho, viscosity=viscosity)
    g_forces = compute_restoring_forces(eta, rho, vbs_vol)

    total_forces = tau_act + tau_disturbance - c_forces + d_forces - g_forces
    M_rho = get_mass_matrix(rho)
    nu_dot = np.linalg.solve(M_rho, total_forces)
    return np.concatenate((eta_dot, nu_dot))


def rk4_step(
    state,
    control,
    tau_dist,
    vbs_vol: float,
    rho: float,
    dt: float,
    current_vel_ned=None,
    viscosity: float = REF_VISCOSITY,
) -> np.ndarray:
    """Advance the 12-DOF state by one fixed step dt (s) using 4th-order Runge-Kutta."""
    k1 = state_derivatives(state, control, tau_dist, vbs_vol, rho, current_vel_ned, viscosity)
    k2 = state_derivatives(state + 0.5 * dt * k1, control, tau_dist, vbs_vol, rho, current_vel_ned, viscosity)
    k3 = state_derivatives(state + 0.5 * dt * k2, control, tau_dist, vbs_vol, rho, current_vel_ned, viscosity)
    k4 = state_derivatives(state + dt * k3, control, tau_dist, vbs_vol, rho, current_vel_ned, viscosity)

    new_state = state + (dt / 6.0) * (k1 + 2.0 * k2 + 2.0 * k3 + k4)
    # Clamp Euler pitch away from +/-90 deg gimbal singularity in open-loop Euler RK4
    new_state[4] = np.clip(new_state[4], -np.radians(85.0), np.radians(85.0))
    new_state[5] = (new_state[5] + np.pi) % (2.0 * np.pi) - np.pi
    return new_state
