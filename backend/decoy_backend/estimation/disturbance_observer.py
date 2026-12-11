"""Calibrated Nonlinear Disturbance Observer (NDO) for 6-DOF ocean forcing.

Estimates lumped body-frame disturbance wrench tau_d_hat = z + L * M * nu (N, N*m)
using back-calculation anti-windup behind +/-150 N saturation and Nyquist crest smoothing.
"""

from __future__ import annotations

import numpy as np

from ..physics.fossen_dynamics import compute_coriolis, compute_damping, compute_restoring_forces


class NonlinearDisturbanceObserver:
    """6-DOF momentum-based nonlinear disturbance observer with anti-windup."""

    def __init__(self, dt: float = 0.05) -> None:
        self.dt = float(dt)
        # Calibrated bandwidth avoids 10 Hz wave-crest aliasing while rejecting steady currents
        self.gain = np.diag([1.35, 1.35, 1.40, 1.25, 1.25, 1.25])
        self.z = np.zeros(6, dtype=np.float64)
        self.tau_d_hat = np.zeros(6, dtype=np.float64)

    def reset(self) -> None:
        """Reset observer internal state z and estimated disturbance vector."""
        self.z = np.zeros(6, dtype=np.float64)
        self.tau_d_hat = np.zeros(6, dtype=np.float64)

    def update(
        self,
        x_clean: np.ndarray,
        tau_cmd: np.ndarray,
        M_rho: np.ndarray,
        rho: float,
        viscosity: float,
        vbs_vol: float,
    ) -> np.ndarray:
        """Advance observer by dt and return updated 6-DOF disturbance estimate (N, N*m)."""
        eta = x_clean[0:6]
        nu = x_clean[6:12]
        c_vec = compute_coriolis(nu, rho=rho)
        d_vec = compute_damping(nu, rho=rho, viscosity=viscosity)
        g_vec = compute_restoring_forces(eta, rho, vbs_vol)

        model_rhs = tau_cmd + self.tau_d_hat - c_vec + d_vec - g_vec
        z_dot = -self.gain @ model_rhs
        self.z += z_dot * self.dt
        lm_nu = self.gain @ (M_rho @ nu)
        raw_clamped = np.clip(self.z + lm_nu, -150.0, 150.0)
        # Back-calculation anti-windup prevents integrator saturation during extreme storms
        self.z = raw_clamped - lm_nu
        # First-order low-pass filter suppresses 10 Hz wave-crest aliasing
        self.tau_d_hat = 0.42 * raw_clamped + 0.58 * self.tau_d_hat
        return self.tau_d_hat
