"""DRFM acoustic decoy spoofing calculations and 12-DOF sensor noise model."""

from __future__ import annotations

import numpy as np

from ..configuration.parameters import SENSOR_NOISE_STD
from ..physics.math_utils import wrap_angles


def compute_drfm_spoofing(
    f_0: float,
    target_dist: float,
    target_velocity: float,
    true_surge: float,
    sound_speed: float,
) -> tuple[float, float]:
    """Compute Digital Radio Frequency Memory (DRFM) acoustic decoy echo spoofing.

    Args:
        f_0: Incoming hostile sonar carrier frequency (Hz).
        target_dist: Phantom target range offset (m).
        target_velocity: Phantom target radial velocity (m/s).
        true_surge: Decoy true forward surge speed u (m/s).
        sound_speed: Local seawater acoustic velocity c(T, S, z) (m/s).

    Returns:
        (delta_tau, delta_f): Two-way echo delay (s) and compensated Doppler shift (Hz).
    """
    delta_tau = (2.0 * target_dist) / sound_speed
    delta_f = 2.0 * f_0 * ((target_velocity - true_surge) / sound_speed)
    return delta_tau, delta_f


def sample_sensor_measurement(state_x: np.ndarray, add_noise: bool = True) -> np.ndarray:
    """Return a 12-DOF sensor measurement vector with optional Gaussian IMU/DVL/depth noise."""
    if not add_noise:
        return np.copy(state_x)
    noise = np.random.normal(0.0, SENSOR_NOISE_STD)
    return wrap_angles(state_x + noise)
