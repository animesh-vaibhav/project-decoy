"""12-DOF Unscented Kalman Filter (UKF) with vectorized sigma-point propagation
and singularity-safe SO(3) high-pitch observer handoff above +/-55 deg pitch.
"""

from __future__ import annotations

from typing import Callable

import numpy as np
from filterpy.kalman import MerweScaledSigmaPoints, unscented_transform
from filterpy.kalman import UnscentedKalmanFilter as UKF

from ..configuration.parameters import (
    ANGLE_INDICES,
    D_LIN,
    D_QUAD,
    GRAVITY,
    I_XX,
    I_YY,
    I_ZZ,
    K_p_dot,
    MASS_DRY,
    M_q_dot,
    N_r_dot,
    REF_RHO,
    SENSOR_NOISE_STD,
    VOLUME_BASE,
    X_u_dot,
    Y_v_dot,
    Z_B,
    Z_G,
    Z_w_dot,
)
from ..physics.math_utils import REF_VISCOSITY, quat_to_euler, wrap_angles


def ukf_state_mean(sigmas: np.ndarray, Wm: np.ndarray) -> np.ndarray:
    """Compute weighted mean of sigma points using circular mean on Euler angles [3..5]."""
    mean = np.dot(Wm, sigmas)
    for idx in ANGLE_INDICES:
        s = np.dot(Wm, np.sin(sigmas[:, idx]))
        c = np.dot(Wm, np.cos(sigmas[:, idx]))
        mean[idx] = np.arctan2(s, c)
    return mean


def ukf_residual(a: np.ndarray, b: np.ndarray) -> np.ndarray:
    """Compute shortest wrapped residual (a - b) across Euler angles [3..5]."""
    diff = a - b
    for idx in ANGLE_INDICES:
        diff[idx] = (diff[idx] + np.pi) % (2.0 * np.pi) - np.pi
    return diff


def hx_identity(state: np.ndarray) -> np.ndarray:
    """Direct 12-DOF measurement observation model h(x) = x."""
    return state


def nominal_derivatives_batch(
    states: np.ndarray,
    tau_cmd: np.ndarray,
    tau_d_est: np.ndarray,
    rho: float,
    viscosity: float,
    vbs_vol: float,
    M_rho_inv: np.ndarray,
) -> np.ndarray:
    """Vectorized (N, 12) nominal Fossen derivatives for 25-sigma-point UKF propagation."""
    phi = states[:, 3]
    theta = states[:, 4]
    psi = states[:, 5]
    u = states[:, 6]
    v = states[:, 7]
    w = states[:, 8]
    p = states[:, 9]
    q = states[:, 10]
    r = states[:, 11]

    c_ph, s_ph = np.cos(phi), np.sin(phi)
    c_th, s_th = np.cos(theta), np.sin(theta)
    c_ps, s_ps = np.cos(psi), np.sin(psi)
    c_th_safe = np.where(np.abs(c_th) < 0.08, 0.08 * np.where(c_th >= 0.0, 1.0, -1.0), c_th)
    t_th = s_th / c_th_safe

    x_dot = (
        (c_ps * c_th) * u
        + (c_ps * s_th * s_ph - s_ps * c_ph) * v
        + (c_ps * s_th * c_ph + s_ps * s_ph) * w
    )
    y_dot = (
        (s_ps * c_th) * u
        + (s_ps * s_th * s_ph + c_ps * c_ph) * v
        + (s_ps * s_th * c_ph - c_ps * s_ph) * w
    )
    z_dot = (-s_th) * u + (c_th * s_ph) * v + (c_th * c_ph) * w

    phi_dot = p + s_ph * t_th * q + c_ph * t_th * r
    theta_dot = c_ph * q - s_ph * r
    psi_dot = (s_ph / c_th_safe) * q + (c_ph / c_th_safe) * r

    eta_dot = np.column_stack((x_dot, y_dot, z_dot, phi_dot, theta_dot, psi_dot))

    nu = states[:, 6:12]
    rho_scale = rho / REF_RHO
    m_dry = MASS_DRY
    zg = Z_G

    p_tot = np.column_stack((
        m_dry * (u + q * zg) - rho_scale * X_u_dot * u,
        m_dry * (v - p * zg) - rho_scale * Y_v_dot * v,
        m_dry * w - rho_scale * Z_w_dot * w,
    ))
    pi_tot = np.column_stack((
        (I_XX - rho_scale * K_p_dot) * p - m_dry * zg * v,
        (I_YY - rho_scale * M_q_dot) * q + m_dry * zg * u,
        (I_ZZ - rho_scale * N_r_dot) * r,
    ))
    omega = states[:, 9:12]
    v_lin = states[:, 6:9]
    c_lin = np.cross(omega, p_tot)
    c_ang = np.cross(omega, pi_tot) + np.cross(v_lin, p_tot)
    c_forces = np.concatenate((c_lin, c_ang), axis=1)

    visc_scale = viscosity / REF_VISCOSITY
    d_forces = -(D_LIN * visc_scale * nu + D_QUAD * rho_scale * np.abs(nu) * nu)
    u_fwd = np.maximum(u, 0.0)
    u_spd = np.abs(u)
    d_forces[:, 3] -= 4.0 * rho_scale * u_spd * p
    d_forces[:, 4] -= 95.0 * rho_scale * u_fwd * w + 85.0 * rho_scale * u_spd * q
    d_forces[:, 5] += 95.0 * rho_scale * u_fwd * v - 85.0 * rho_scale * u_spd * r

    W = m_dry * GRAVITY
    B = rho * GRAVITY * (VOLUME_BASE + vbs_vol)
    g_forces = np.zeros_like(nu)
    g_forces[:, 0] = (W - B) * s_th
    g_forces[:, 1] = -(W - B) * c_th * s_ph
    g_forces[:, 2] = -(W - B) * c_th * c_ph
    g_forces[:, 3] = (zg * W - Z_B * B) * c_th * s_ph
    g_forces[:, 4] = (zg * W - Z_B * B) * s_th

    total_forces = (tau_cmd + tau_d_est)[None, :] - c_forces + d_forces - g_forces
    nu_dot = total_forces @ M_rho_inv.T
    return np.concatenate((eta_dot, nu_dot), axis=1)


class UKFStateEstimator:
    """Manages filterpy 12-DOF UKF and seamless SO(3) high-pitch observer mode."""

    def __init__(self, dt: float, initial_x: np.ndarray, fx_cb: Callable[[np.ndarray, float], np.ndarray]) -> None:
        self.dt = float(dt)
        self.quat_obs_active = False
        points = MerweScaledSigmaPoints(12, alpha=0.1, beta=2.0, kappa=1)
        self.ukf = UKF(
            dim_x=12,
            dim_z=12,
            dt=self.dt,
            fx=fx_cb,
            hx=hx_identity,
            points=points,
            x_mean_fn=ukf_state_mean,
            z_mean_fn=ukf_state_mean,
            residual_x=ukf_residual,
            residual_z=ukf_residual,
        )
        self.reset(initial_x)

    def reset(self, initial_x: np.ndarray) -> None:
        """Reset UKF mean and covariance matrices."""
        self.quat_obs_active = False
        self.ukf.x = np.copy(initial_x)
        self.ukf.P = np.diag([0.05] * 6 + [0.02] * 6)
        self.ukf.R = np.diag(SENSOR_NOISE_STD ** 2)
        self.ukf.Q = np.diag(
            [1.2e-2, 1.2e-2, 5.0e-3] + [1.2e-3] * 3 + [1.5e-2, 1.5e-2, 4.0e-3] + [3.0e-3] * 3
        ) ** 2

    def predict_vectorized(
        self,
        tau_cmd: np.ndarray,
        tau_d_hat: np.ndarray,
        rho: float,
        viscosity: float,
        vbs_vol: float,
        M_rho_inv: np.ndarray,
    ) -> None:
        """Propagate all 25 sigma points simultaneously with midpoint integration."""
        dt = self.dt
        sigmas = self.ukf.points_fn.sigma_points(self.ukf.x, self.ukf.P)
        k1 = nominal_derivatives_batch(sigmas, tau_cmd, tau_d_hat, rho, viscosity, vbs_vol, M_rho_inv)
        mid = sigmas + 0.5 * dt * k1
        mid[:, 4] = np.clip(mid[:, 4], -np.radians(85.0), np.radians(85.0))
        k2 = nominal_derivatives_batch(mid, tau_cmd, tau_d_hat, rho, viscosity, vbs_vol, M_rho_inv)
        nxt = sigmas + dt * k2
        nxt[:, 4] = np.clip(nxt[:, 4], -np.radians(85.0), np.radians(85.0))
        nxt[:, 5] = (nxt[:, 5] + np.pi) % (2.0 * np.pi) - np.pi
        self.ukf.sigmas_f = nxt
        self.ukf.x, self.ukf.P = unscented_transform(
            nxt, self.ukf.Wm, self.ukf.Wc, self.ukf.Q, self.ukf.x_mean, self.ukf.residual_x
        )

    def estimate(
        self,
        noisy_measurement: np.ndarray,
        current_x: np.ndarray,
        q_bn: np.ndarray,
        high_pitch_quat_mode: bool,
        tau_cmd: np.ndarray,
        tau_d_hat: np.ndarray,
        rho: float,
        viscosity: float,
        vbs_vol: float,
        M_rho_inv: np.ndarray,
    ) -> np.ndarray:
        """Run one estimation cycle, switching smoothly to SO(3) observer past +/-55 deg pitch."""
        if high_pitch_quat_mode:
            self.ukf.x[0:3] = 0.70 * self.ukf.x[0:3] + 0.30 * noisy_measurement[0:3]
            self.ukf.x[3:6] = quat_to_euler(q_bn)
            self.ukf.x[6:12] = 0.72 * self.ukf.x[6:12] + 0.28 * noisy_measurement[6:12]
            self.quat_obs_active = True
        else:
            if self.quat_obs_active:
                self.ukf.x = np.copy(current_x)
                self.ukf.P = np.diag([0.05] * 6 + [0.02] * 6)
                self.quat_obs_active = False
            self.predict_vectorized(tau_cmd, tau_d_hat, rho, viscosity, vbs_vol, M_rho_inv)
            self.ukf.update(noisy_measurement)
            self.ukf.x = wrap_angles(self.ukf.x)
        return np.copy(self.ukf.x)
