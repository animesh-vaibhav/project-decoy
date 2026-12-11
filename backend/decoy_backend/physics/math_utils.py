"""Quaternion attitude algebra, angle wrapping, and seawater CTD equations.

Coordinate conventions:
  - Inertial frame: NED [North (+X), East (+Y), Down (+Z)].
  - Euler order: ZYX (yaw psi, then pitch theta, then roll phi) in radians.
  - Quaternions: scalar-first [w, x, y, z] unit quaternions avoiding gimbal lock at +/-90 deg pitch.
"""

from __future__ import annotations

import numpy as np

from ..configuration.parameters import REF_SALINITY_PSU, REF_TEMP_C


def wrap_angles(arr: np.ndarray) -> np.ndarray:
    """Wrap Euler angle components at indices [3, 4, 5] into [-pi, pi)."""
    out = np.copy(arr)
    out[..., 3:6] = (out[..., 3:6] + np.pi) % (2.0 * np.pi) - np.pi
    return out


def euler_to_quat(roll: float, pitch: float, yaw: float) -> np.ndarray:
    """Convert NED ZYX Euler angles (rad) to unit quaternion [w, x, y, z]."""
    cr, sr = np.cos(0.5 * roll), np.sin(0.5 * roll)
    cp, sp = np.cos(0.5 * pitch), np.sin(0.5 * pitch)
    cy, sy = np.cos(0.5 * yaw), np.sin(0.5 * yaw)
    q = np.array([
        cr * cp * cy + sr * sp * sy,
        sr * cp * cy - cr * sp * sy,
        cr * sp * cy + sr * cp * sy,
        cr * cp * sy - sr * sp * cy,
    ], dtype=np.float64)
    n = np.linalg.norm(q)
    return q / max(n, 1e-12)


def quat_to_rot(q: np.ndarray) -> np.ndarray:
    """Convert unit quaternion [w, x, y, z] to 3x3 body-to-NED rotation matrix R_bn."""
    w, x, y, z = q
    return np.array([
        [1.0 - 2.0 * (y * y + z * z), 2.0 * (x * y - w * z), 2.0 * (x * z + w * y)],
        [2.0 * (x * y + w * z), 1.0 - 2.0 * (x * x + z * z), 2.0 * (y * z - w * x)],
        [2.0 * (x * z - w * y), 2.0 * (y * z + w * x), 1.0 - 2.0 * (x * x + y * y)],
    ], dtype=np.float64)


def quat_to_euler(q: np.ndarray) -> np.ndarray:
    """Extract NED ZYX Euler [roll, pitch, yaw] (rad) from unit quaternion [w, x, y, z]."""
    w, x, y, z = q
    sinr_cosp = 2.0 * (w * x + y * z)
    cosr_cosp = 1.0 - 2.0 * (x * x + y * y)
    roll = np.arctan2(sinr_cosp, cosr_cosp)

    # Clamp sin(pitch) to [-1, 1] to prevent NaN from tiny floating-point overshoot near +/-90 deg.
    sinp = np.clip(2.0 * (w * y - z * x), -1.0, 1.0)
    pitch = np.arcsin(sinp)

    siny_cosp = 2.0 * (w * z + x * y)
    cosy_cosp = 1.0 - 2.0 * (y * y + z * z)
    yaw = np.arctan2(siny_cosp, cosy_cosp)
    return np.array([roll, pitch, yaw], dtype=np.float64)


def quat_mul(q1: np.ndarray, q2: np.ndarray) -> np.ndarray:
    """Compute Hamilton product q1 * q2 for two [w, x, y, z] quaternions."""
    w1, x1, y1, z1 = q1
    w2, x2, y2, z2 = q2
    return np.array([
        w1 * w2 - x1 * x2 - y1 * y2 - z1 * z2,
        w1 * x2 + x1 * w2 + y1 * z2 - z1 * y2,
        w1 * y2 - x1 * z2 + y1 * w2 + z1 * x2,
        w1 * z2 + x1 * y2 - y1 * x2 + z1 * w2,
    ], dtype=np.float64)


def quat_attitude_error_body(q_cur: np.ndarray, q_des: np.ndarray) -> np.ndarray:
    """Compute shortest-arc SO(3) body-frame rotation error [ex, ey, ez] from q_cur to q_des.

    Uses the vee-map of 0.5 * (R_err - R_err^T), where R_err = R_cur^T * R_des.
    This avoids Euler gimbal lock and +/-180 deg wrap discontinuities even at +90 deg pitch.
    """
    R_cur = quat_to_rot(q_cur)
    R_des = quat_to_rot(q_des)
    R_err = R_cur.T @ R_des
    return 0.5 * np.array([
        R_err[2, 1] - R_err[1, 2],
        R_err[0, 2] - R_err[2, 0],
        R_err[1, 0] - R_err[0, 1],
    ], dtype=np.float64)


def compute_seawater_density(temp_c: float, salinity_psu: float, depth_m: float) -> float:
    """Compute seawater density rho(T, S, z) in kg/m^3 via linearized ocean equation of state."""
    return 1000.0 + 0.805 * salinity_psu - 0.065 * temp_c - 0.0045 * (temp_c ** 2) + 0.0045 * depth_m


def compute_medwin_sound_speed(temp_c: float, salinity_psu: float, depth_m: float) -> float:
    """Compute acoustic sound speed c(T, S, z) in m/s via Medwin's empirical formula."""
    return (
        1449.2
        + 4.6 * temp_c
        - 0.055 * (temp_c ** 2)
        + 0.00029 * (temp_c ** 3)
        + (1.34 - 0.01 * temp_c) * (salinity_psu - 35.0)
        + 0.016 * depth_m
    )


def compute_seawater_viscosity(temp_c: float, salinity_psu: float) -> float:
    """Compute seawater dynamic viscosity mu(T, S) in Pa*s (Sharqawy-style empirical fit)."""
    t = max(float(temp_c), -2.0)
    mu_fresh = 1.791e-3 / (1.0 + 0.03368 * t + 0.000221 * (t ** 2))
    return mu_fresh * (1.0 + 0.0014 * max(float(salinity_psu), 0.0))


REF_VISCOSITY = compute_seawater_viscosity(REF_TEMP_C, REF_SALINITY_PSU)


def sample_ocean_environment(depth: float) -> tuple[float, float, float, float]:
    """Sample a realistic CTD water column profile at depth (m).

    Returns (temperature_C, salinity_PSU, density_kg_m3, sound_speed_m_s).
    """
    T_surface = np.random.uniform(22.0, 28.0)
    T_deep = np.random.uniform(3.5, 5.0)
    z_therm = np.random.uniform(40.0, 80.0)
    w_therm = np.random.uniform(15.0, 25.0)
    T = T_deep + (T_surface - T_deep) / (1.0 + np.exp((depth - z_therm) / w_therm))

    S = 34.5 + 0.8 / (1.0 + np.exp(-(depth - 50.0) / 20.0)) + np.random.normal(0, 0.05)

    rho = compute_seawater_density(T, S, depth)
    c = compute_medwin_sound_speed(T, S, depth)
    return T, S, rho, c
