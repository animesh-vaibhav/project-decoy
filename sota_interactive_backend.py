import argparse
import json
import os
import socket
import struct
import time

os.environ.setdefault("OPENBLAS_NUM_THREADS", "1")
os.environ.setdefault("OMP_NUM_THREADS", "1")

import numpy as np
import onnxruntime as ort
from filterpy.kalman import MerweScaledSigmaPoints, unscented_transform
from filterpy.kalman import UnscentedKalmanFilter as UKF

import sota_auv_generator as fossen
from sota_auv_generator import (
    compute_medwin_sound_speed,
    compute_seawater_density,
    compute_seawater_viscosity,
)

UDP_IP = "127.0.0.1"
UDP_PORT_RECEIVE = 5005  # Listening to Unity 3D UI commands (JSON)
UDP_PORT_SEND = 5006     # Sending 42-float (168-byte) telemetry to Unity 3D
UDP_PORT_SEND_EXT = 5007 # Sending 14-float (56-byte) V3.9 extended guidance/actuator telemetry
HULL_RADIUS_M = 0.5 * fossen.DIAMETER  # 0.16 m cylindrical hull half-height
SEABED_CLEARANCE_M = HULL_RADIUS_M + 0.01  # 0.17 m hull + bottom skeg clearance

BASE_DIR = os.path.dirname(os.path.abspath(__file__))
DEFAULT_CANDIDATE_ONNX = os.path.join(BASE_DIR, "sota_pinn_nndo_v2.onnx")
DEFAULT_BASELINE_ONNX = os.path.join(BASE_DIR, "sota_pinn_nndo.onnx")
DEFAULT_ONNX_PATH = (
    DEFAULT_CANDIDATE_ONNX if os.path.exists(DEFAULT_CANDIDATE_ONNX) else DEFAULT_BASELINE_ONNX
)

# Sensor noise 1-sigma vector across the 12-DOF state:
# [x(m), y(m), z(m), phi(rad), theta(rad), psi(rad), u(m/s), v(m/s), w(m/s), p(rad/s), q(rad/s), r(rad/s)]
SENSOR_NOISE_STD = np.array(
    [0.05, 0.05, 0.02, 0.005, 0.005, 0.005, 0.015, 0.015, 0.015, 0.004, 0.004, 0.004],
    dtype=np.float64,
)
ANGLE_INDICES = (3, 4, 5)


def _wrap_angles(arr: np.ndarray) -> np.ndarray:
    """Wrap Euler angle components at indices [3, 4, 5] into [-pi, pi)."""
    out = np.copy(arr)
    out[..., 3:6] = (out[..., 3:6] + np.pi) % (2.0 * np.pi) - np.pi
    return out


def _ukf_state_mean(sigmas: np.ndarray, Wm: np.ndarray) -> np.ndarray:
    """Compute weighted mean of sigma points using circular mean for Euler angles."""
    mean = np.dot(Wm, sigmas)
    for idx in ANGLE_INDICES:
        s = np.dot(Wm, np.sin(sigmas[:, idx]))
        c = np.dot(Wm, np.cos(sigmas[:, idx]))
        mean[idx] = np.arctan2(s, c)
    return mean


def _ukf_residual(a: np.ndarray, b: np.ndarray) -> np.ndarray:
    """Compute wrapped state/measurement residual (a - b) across Euler angles."""
    diff = a - b
    for idx in ANGLE_INDICES:
        diff[idx] = (diff[idx] + np.pi) % (2.0 * np.pi) - np.pi
    return diff


def _hx(state: np.ndarray) -> np.ndarray:
    """Direct 12-DOF sensor observation model."""
    return state


class AUVSimulationBackend:
    """Real-time 6-DOF Fossen/PINN DO-MPC + NDO + dynamic UKF + DRFM simulation backend."""

    def __init__(
        self,
        dt: float = 0.05,
        onnx_path: str = DEFAULT_ONNX_PATH,
        enable_onnx_diag: bool = True,
        controller_mode: str = "fossen",
        enable_side_fans: bool = True,
    ):
        if controller_mode not in ("fossen", "pinn"):
            raise ValueError(f"Unsupported controller_mode: {controller_mode}")

        self.dt = float(dt)
        self.controller_mode = controller_mode
        self.enable_side_fans = bool(enable_side_fans)

        # Load ONNX model if present (model embeds normalization scalers internally)
        self.ort_session = None
        if (enable_onnx_diag or controller_mode == "pinn") and os.path.exists(onnx_path):
            self.ort_session = ort.InferenceSession(onnx_path, providers=["CPUExecutionProvider"])

        # DO-MPC gains (body-frame generalized acceleration shaping)
        self.Kp = np.diag([1.0, 1.0, 1.2, 1.5, 1.5, 1.5])
        self.Kd = np.diag([3.0, 3.0, 4.0, 2.5, 3.0, 3.0])

        # Nonlinear Disturbance Observer (NDO) gain: tau_d_hat = z + L * M * nu
        # Calibrated bandwidth avoids 10 Hz Nyquist aliasing under shallow storm waves while rejecting steady currents cleanly
        self.ndo_gain = np.diag([1.35, 1.35, 1.40, 1.25, 1.25, 1.25])

        self._cached_rho = None
        self._cached_M_rho = None
        self._cached_M_rho_inv = None

        self.reset()

    def _get_mass_and_inv(self, rho: float) -> tuple[np.ndarray, np.ndarray]:
        """Return cached M(rho) and M(rho)^-1 to avoid repeated 6x6 inversions in UKF/RK4."""
        if self._cached_rho != rho or self._cached_M_rho is None:
            self._cached_rho = rho
            self._cached_M_rho = fossen.get_mass_matrix(rho)
            self._cached_M_rho_inv = np.linalg.inv(self._cached_M_rho)
        return self._cached_M_rho, self._cached_M_rho_inv

    def _plant_derivatives_quat(
        self,
        pos: np.ndarray,
        quat: np.ndarray,
        nu: np.ndarray,
        tau_cmd: np.ndarray,
        real_tau_d: np.ndarray,
        rho: float,
        viscosity: float,
        t_eval: float,
    ) -> tuple[np.ndarray, np.ndarray, np.ndarray]:
        """Quaternion 6-DOF plant derivatives (gimbal-lock-free through +/-90 deg vertical sonar-up)."""
        qn = quat / max(float(np.linalg.norm(quat)), 1e-12)
        R_bn = fossen.quat_to_rot(qn)
        euler = fossen.quat_to_euler(qn)
        eta_tmp = np.array([pos[0], pos[1], pos[2], euler[0], euler[1], euler[2]], dtype=np.float64)
        sub_frac = self._waterline_submerged_fraction(float(pos[2]))

        v_wave_ned, tau_wave = fossen.compute_wave_velocity_and_forces(
            eta_tmp, t_eval, self.wave_height, self.wave_period, self.wave_dir_deg, rho
        )
        v_wave_ned = v_wave_ned * sub_frac
        tau_wave = tau_wave * sub_frac
        total_fluid_ned = self.current_vel_ned + v_wave_ned
        v_c_body = R_bn.T @ total_fluid_ned[0:3]
        nu_r = np.copy(nu)
        nu_r[0:3] -= v_c_body

        pos_dot = R_bn @ nu[0:3]
        omega_quat = np.array([0.0, nu[3], nu[4], nu[5]], dtype=np.float64)
        quat_dot = 0.5 * fossen.quat_mul(qn, omega_quat)

        c_forces = fossen.compute_coriolis(nu, nu_r=nu_r, rho=rho)
        d_forces = fossen.compute_damping(nu_r, rho=rho, viscosity=viscosity) * max(sub_frac, 0.08)

        d_down = R_bn[2, :]  # Earth +Z Down unit vector in body frame (singularity-free!)
        W = fossen.MASS_DRY * fossen.GRAVITY
        B = sub_frac * rho * fossen.GRAVITY * (fossen.VOLUME_BASE + self.current_env[4])
        g_forces = np.array([
            -(W - B) * d_down[0],
            -(W - B) * d_down[1],
            -(W - B) * d_down[2],
            (fossen.Z_G * W - fossen.Z_B * B) * d_down[1],
            -(fossen.Z_G * W - fossen.Z_B * B) * d_down[0],
            0.0,
        ], dtype=np.float64)

        if sub_frac < 0.9999:
            d_forces[2] -= 320.0 * (1.0 - sub_frac) * nu[2]
            d_forces[3] -= 14.0 * (1.0 - sub_frac) * nu[3]
            d_forces[4] -= 38.0 * (1.0 - sub_frac) * nu[4]

        tau_eff = tau_cmd * max(sub_frac, 0.05) if sub_frac < 0.9999 else tau_cmd
        total_forces = tau_eff + real_tau_d * sub_frac + tau_wave - c_forces + d_forces - g_forces
        _, M_rho_inv = self._get_mass_and_inv(rho)
        nu_dot = M_rho_inv @ total_forces
        return pos_dot, quat_dot, nu_dot

    def reset(self) -> None:
        """Reset vehicle state, environment defaults, observer, and UKF covariance."""
        self.sim_time_s = 0.0

        # DRFM acoustic parameters (can be updated from Unity UI JSON)
        self.f_0 = 25000.0          # Incoming hostile sonar ping (Hz)
        self.phantom_dist = 1500.0  # Phantom range (m)
        self.phantom_vel = 5.0      # Phantom speed (m/s)

        # 12-DOF NED State: [x, y, z, phi, theta, psi, u, v, w, p, q, r]
        self.current_x = np.zeros(12, dtype=np.float64)
        self.current_x[2] = 50.0  # Start at 50m depth

        # [temperature (C), salinity (PSU), density (kg/m^3), sound_speed (m/s), vbs_vol (m^3)]
        self.current_env = np.array([15.0, 35.0, 1025.0, 1500.0, 0.0], dtype=np.float64)
        self.viscosity = compute_seawater_viscosity(15.0, 35.0)

        self.target_state = np.zeros(12, dtype=np.float64)
        self.target_state[2] = 50.0

        # Earth-fixed (NED) ocean current velocity [v_cx, v_cy, v_cz] in m/s
        self.current_vel_ned = np.zeros(3, dtype=np.float64)

        # Surface wave conditions (Airy linear wave model)
        self.wave_height = 0.6
        self.wave_period = 6.5
        self.wave_dir_deg = 45.0

        # Explicit external disturbance forces (N) in body X/Y (also used for legacy ocean_current_x/y tests)
        self.injected_cx = 0.0
        self.injected_cy = 0.0

        # Observer & actuator telemetry memory
        self.paused = False
        self.inspection_mode = False
        self.seabed_depth_m = 75.0
        self.seabed_contact = False
        self.surface_contact = False
        self.actuator_config = "8fan"  # "8fan" (4x90-deg x 2 full-rank 6-DOF) or "4fan" (legacy)
        self.guidance_mode = "position"  # "position", "velocity", "attitude", or "manual"
        self.mission_state = "IDLE"      # "IDLE", "PATH_FOLLOWING", "APPROACH", "CAPTURE", "HOLD", "RECOVERY"
        self.waypoint_clamped_safe = False
        self.vertical_sonar_mode = False
        self._vertical_blend_pitch = 0.0
        self.q_bn = fossen.euler_to_quat(0.0, 0.0, 0.0)
        self._quat_obs_active = False
        self.terrain_mode = "flat"
        self.terrain_slope_n = 0.0
        self.terrain_slope_e = 0.0
        self._hold_latched = False
        self._capture_dwell_s = 0.0
        self.path_mode = "waypoint"      # "waypoint", "patrol", or "survey"
        self.path_waypoints: list[list[float]] = []
        self.path_wp_idx = 0
        self.path_completed = False
        self._path_anchor_xy = np.zeros(2, dtype=np.float64)
        self._last_ui_seabed_m = self.seabed_depth_m
        self._last_ui_terrain_mode = self.terrain_mode
        self._last_ui_path_z = 50.0
        self.target_vel_body = np.zeros(3, dtype=np.float64)
        self._vel_sp_ramped = np.zeros(2, dtype=np.float64)
        self.manual_axes = np.zeros(6, dtype=np.float64)  # normalized [-1..1]: surge,sway,heave,roll,pitch,yaw
        self._manual_ramped = np.zeros(6, dtype=np.float64)
        self._manual_z_hold = 50.0
        self._vel_z_hold = 50.0
        self._prev_guidance_mode = "position"
        self._depth_err_int = 0.0
        self._att_err_int = np.zeros(3, dtype=np.float64)
        self._los_y_int = 0.0
        self._leg_start_xy = np.zeros(2, dtype=np.float64)
        self._last_wp_xy = np.zeros(2, dtype=np.float64)
        self._guided_psi = 0.0
        self._prev_u_cmd_est = 0.0
        self._u_cruise_filt = 0.0
        self._pinn_res_filt = np.zeros(6, dtype=np.float64)
        self.last_desired_heading_rad = 0.0
        self.last_cross_track_m = 0.0
        self.last_heading_err_rad = 0.0
        self.ndo_z = np.zeros(6, dtype=np.float64)
        self.tau_d_hat = np.zeros(6, dtype=np.float64)
        self._ndo_wv_filt = np.zeros(6, dtype=np.float64)
        self.last_tau_cmd = np.zeros(6, dtype=np.float64)
        self.last_aft_rpm = 0.0
        self.last_side_fan_rpm = 0.0
        self.last_side_fan_rpms = np.zeros(4, dtype=np.float64)
        self.last_vert_fan_rpms = np.zeros(4, dtype=np.float64)
        self.last_fins = np.zeros(4, dtype=np.float64)
        self.last_saturation = 0.0
        self.last_step_ms = 0.0
        self.last_onnx_ms = 0.0
        self.last_pinn_residual = 0.0
        self.envelope_exceeded = False
        self.weathervaning_active = False
        self._has_prev_step = False
        self._prev_rho = 1025.0
        self._prev_viscosity = self.viscosity

        # Dynamic UKF with circular Euler angle mean/residuals
        points = MerweScaledSigmaPoints(12, alpha=0.1, beta=2.0, kappa=1)
        self.ukf = UKF(
            dim_x=12,
            dim_z=12,
            dt=self.dt,
            fx=self._ukf_fx,
            hx=_hx,
            points=points,
            x_mean_fn=_ukf_state_mean,
            z_mean_fn=_ukf_state_mean,
            residual_x=_ukf_residual,
            residual_z=_ukf_residual,
        )
        self.ukf.x = np.copy(self.current_x)
        self.ukf.P = np.diag([0.05] * 6 + [0.02] * 6)
        self.ukf.R = np.diag(SENSOR_NOISE_STD ** 2)
        # Process noise: horizontal wave/current excursions (x,y,u,v) + quiet vertical velocity filtering (w,z)
        self.ukf.Q = np.diag(
            [1.2e-2, 1.2e-2, 5.0e-3] + [1.2e-3] * 3 + [1.5e-2, 1.5e-2, 4.0e-3] + [3.0e-3] * 3
        ) ** 2

    def _nominal_derivatives_batch(
        self,
        states: np.ndarray,
        tau_cmd: np.ndarray,
        tau_d_est: np.ndarray,
        rho: float,
        viscosity: float,
        M_rho_inv: np.ndarray,
    ) -> np.ndarray:
        """Vectorized (N, 12) nominal Fossen derivatives for fast UKF sigma-point propagation."""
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
        rho_scale = rho / fossen.REF_RHO
        m_dry = fossen.MASS_DRY
        zg = fossen.Z_G

        p_tot = np.column_stack((
            m_dry * (u + q * zg) - rho_scale * fossen.X_u_dot * u,
            m_dry * (v - p * zg) - rho_scale * fossen.Y_v_dot * v,
            m_dry * w - rho_scale * fossen.Z_w_dot * w,
        ))
        pi_tot = np.column_stack((
            (fossen.I_XX - rho_scale * fossen.K_p_dot) * p - m_dry * zg * v,
            (fossen.I_YY - rho_scale * fossen.M_q_dot) * q + m_dry * zg * u,
            (fossen.I_ZZ - rho_scale * fossen.N_r_dot) * r,
        ))
        omega = states[:, 9:12]
        v_lin = states[:, 6:9]
        c_lin = np.cross(omega, p_tot)
        c_ang = np.cross(omega, pi_tot) + np.cross(v_lin, p_tot)
        c_forces = np.concatenate((c_lin, c_ang), axis=1)

        visc_scale = viscosity / fossen.REF_VISCOSITY
        d_forces = -(fossen.D_LIN * visc_scale * nu + fossen.D_QUAD * rho_scale * np.abs(nu) * nu)
        u_fwd = np.maximum(u, 0.0)
        u_spd = np.abs(u)
        d_forces[:, 3] -= 4.0 * rho_scale * u_spd * p
        d_forces[:, 4] -= 95.0 * rho_scale * u_fwd * w + 85.0 * rho_scale * u_spd * q
        d_forces[:, 5] += 95.0 * rho_scale * u_fwd * v - 85.0 * rho_scale * u_spd * r

        W = m_dry * fossen.GRAVITY
        B = rho * fossen.GRAVITY * (fossen.VOLUME_BASE + self.current_env[4])
        g_forces = np.zeros_like(nu)
        g_forces[:, 0] = (W - B) * s_th
        g_forces[:, 1] = -(W - B) * c_th * s_ph
        g_forces[:, 2] = -(W - B) * c_th * c_ph
        g_forces[:, 3] = (zg * W - fossen.Z_B * B) * c_th * s_ph
        g_forces[:, 4] = (zg * W - fossen.Z_B * B) * s_th

        total_forces = (tau_cmd + tau_d_est)[None, :] - c_forces + d_forces - g_forces
        nu_dot = total_forces @ M_rho_inv.T
        return np.concatenate((eta_dot, nu_dot), axis=1)

    def _predict_ukf_vectorized(self, rho: float, viscosity: float) -> None:
        """Vectorized 25-sigma-point midpoint UKF prediction (eliminates Python per-sigma loop)."""
        _, M_rho_inv = self._get_mass_and_inv(rho)
        dt = self.dt
        sigmas = self.ukf.points_fn.sigma_points(self.ukf.x, self.ukf.P)
        k1 = self._nominal_derivatives_batch(sigmas, self.last_tau_cmd, self.tau_d_hat, rho, viscosity, M_rho_inv)
        mid = sigmas + 0.5 * dt * k1
        mid[:, 4] = np.clip(mid[:, 4], -np.radians(85.0), np.radians(85.0))
        k2 = self._nominal_derivatives_batch(mid, self.last_tau_cmd, self.tau_d_hat, rho, viscosity, M_rho_inv)
        nxt = sigmas + dt * k2
        nxt[:, 4] = np.clip(nxt[:, 4], -np.radians(85.0), np.radians(85.0))
        nxt[:, 5] = (nxt[:, 5] + np.pi) % (2.0 * np.pi) - np.pi
        self.ukf.sigmas_f = nxt
        self.ukf.x, self.ukf.P = unscented_transform(
            nxt, self.ukf.Wm, self.ukf.Wc, self.ukf.Q, self.ukf.x_mean, self.ukf.residual_x
        )

    def _ukf_fx(self, state: np.ndarray, dt: float) -> np.ndarray:
        """Scalar fallback for single-state sigma propagation."""
        rho = float(self.current_env[2])
        visc = float(self.viscosity)
        _, M_rho_inv = self._get_mass_and_inv(rho)
        s2 = state.reshape(1, 12)
        k1 = self._nominal_derivatives_batch(s2, self.last_tau_cmd, self.tau_d_hat, rho, visc, M_rho_inv)[0]
        mid = state + 0.5 * dt * k1
        mid[4] = np.clip(mid[4], -np.radians(85.0), np.radians(85.0))
        k2 = self._nominal_derivatives_batch(mid.reshape(1, 12), self.last_tau_cmd, self.tau_d_hat, rho, visc, M_rho_inv)[0]
        nxt = state + dt * k2
        nxt[4] = np.clip(nxt[4], -np.radians(85.0), np.radians(85.0))
        nxt[5] = (nxt[5] + np.pi) % (2.0 * np.pi) - np.pi
        return nxt

    def query_onnx_diagnostics(self, x_clean: np.ndarray, env_data: np.ndarray, control_u: np.ndarray | None = None):
        """Query sota_pinn_nndo.onnx with unnormalized physical inputs (single internal normalization)."""
        if self.ort_session is None:
            return None
        if control_u is None:
            aft_rpm = fossen.estimate_aft_rpm_from_surge(self.last_tau_cmd[0], float(x_clean[6]))
            lat_cmd = float(np.clip(self.last_tau_cmd[1], -fossen.MAX_LAT_THRUST, fossen.MAX_LAT_THRUST))
            u_vec = np.array([[aft_rpm, lat_cmd, 0.0, 0.0, 0.0, 0.0]], dtype=np.float32)
        else:
            u_vec = control_u.reshape(1, 6).astype(np.float32)
        inputs = {
            "state_x": x_clean.reshape(1, 12).astype(np.float32),
            "env_params": env_data.reshape(1, 5).astype(np.float32),
            "control_u": u_vec,
        }
        return self.ort_session.run(None, inputs)

    @staticmethod
    def _waterline_submerged_fraction(z_m: float) -> float:
        """Fraction [0..1] of hull volume submerged across free water surface z in [-R, +R]."""
        if z_m >= HULL_RADIUS_M:
            return 1.0
        if z_m <= -HULL_RADIUS_M:
            return 0.0
        return float(np.clip((z_m + HULL_RADIUS_M) / (2.0 * HULL_RADIUS_M), 0.0, 1.0))

    MAP_BOUND_XY = 26.0
    COASTAL_ROCKS = ((5.4, -6.2, 1.45), (8.2, 7.4, 1.45), (-4.8, -10.5, 1.55), (-7.2, 5.8, 1.45), (2.8, 13.2, 1.45))
    NORMAL_ROCKS = ((8.8, -5.5, 1.8), (-7.5, 7.2, 1.8), (4.2, 12.0, 1.7), (-9.5, -6.5, 1.8))
    DEEP_ROCKS = ((7.5, 0.0, 2.0), (-5.2, 6.8, 2.0), (-6.8, -6.4, 2.0), (2.4, -10.2, 1.8), (10.5, 8.5, 2.0))

    def _get_active_obstacles(self, z_m: float) -> tuple[tuple[float, float, float], ...]:
        """Return active seabed obstacle landmarks matching the scene depth envelope and cruise depth."""
        if self.seabed_depth_m <= 18.0:
            return self.COASTAL_ROCKS
        if self.seabed_depth_m <= 95.0:
            return self.NORMAL_ROCKS if z_m >= (self.seabed_depth_m - 12.0) else ()
        return self.DEEP_ROCKS if z_m >= (self.seabed_depth_m - 14.0) else ()

    @classmethod
    def _generate_path_waypoints(cls, path_mode: str, anchor_x: float, anchor_y: float, depth_z: float) -> list[list[float]]:
        """Generate bounded Patrol (closed loop) or Survey (lawnmower grid) waypoints strictly inside map bounds."""
        # Clamp route origin so outer loop corners stay strictly inside operational map [-26..+26 m]
        if path_mode == "patrol":
            cx = float(np.clip(anchor_x, -21.0, 13.0))
            cy = float(np.clip(anchor_y, -17.0, 17.0))
            z = float(depth_z)
            return [
                [cx + 12.0, cy - 8.0, z],
                [cx + 12.0, cy + 8.0, z],
                [cx - 4.0, cy + 8.0, z],
                [cx - 4.0, cy - 8.0, z],
            ]
        if path_mode == "survey":
            cx = float(np.clip(anchor_x, -23.0, 15.0))
            cy = float(np.clip(anchor_y, -17.0, 17.0))
            z = float(depth_z)
            return [
                [cx + 10.0, cy - 8.0, z],
                [cx + 10.0, cy + 8.0, z],
                [cx + 4.0, cy + 8.0, z],
                [cx + 4.0, cy - 8.0, z],
                [cx - 2.0, cy - 8.0, z],
                [cx - 2.0, cy + 8.0, z],
            ]
        return []

    def _segment_detours(self, p0: list[float], p1: list[float]) -> list[list[float]]:
        """Return ordered smooth detour nodes around any obstacle encroaching on segment p0 -> p1."""
        obstacles = self._get_active_obstacles(0.5 * (p0[2] + p1[2]))
        if not obstacles:
            return []
        vx, vy = p1[0] - p0[0], p1[1] - p0[1]
        seg_sq = vx * vx + vy * vy
        if seg_sq < 1.0:
            return []
        seg_len = float(np.sqrt(seg_sq))
        nx_perp, ny_perp = -vy / seg_len, vx / seg_len
        hits: list[tuple[float, list[float]]] = []
        for rx, ry, rad in obstacles:
            t = float(np.clip(((rx - p0[0]) * vx + (ry - p0[1]) * vy) / seg_sq, 0.0, 1.0))
            cx_seg, cy_seg = p0[0] + t * vx, p0[1] + t * vy
            dx, dy = cx_seg - rx, cy_seg - ry
            dist = float(np.hypot(dx, dy))
            clr = rad + 2.15
            if 0.03 < t < 0.97 and dist < clr:
                if dist > 0.12:
                    ux, uy = dx / dist, dy / dist
                else:
                    side = 1.0 if ((rx - p0[0]) * ny_perp - (ry - p0[1]) * nx_perp) <= 0.0 else -1.0
                    ux, uy = side * nx_perp, side * ny_perp
                det_x = float(np.clip(rx + (clr + 0.55) * ux, -self.MAP_BOUND_XY, self.MAP_BOUND_XY))
                det_y = float(np.clip(ry + (clr + 0.55) * uy, -self.MAP_BOUND_XY, self.MAP_BOUND_XY))
                hits.append((t, self.plan_safe_waypoint(det_x, det_y, 0.5 * (p0[2] + p1[2]), is_path_mode=True)))
        hits.sort(key=lambda item: item[0])
        return [h[1] for h in hits]

    def _plan_path_sequence(self, raw_wps: list[list[float]], start_xy: tuple[float, float] | None = None) -> list[list[float]]:
        """Adjust waypoints to safe terrain clearance and insert smooth obstacle detours around seabed boulders."""
        safe_nodes = [self.plan_safe_waypoint(wp[0], wp[1], wp[2], is_path_mode=True) for wp in raw_wps]
        if len(safe_nodes) < 2:
            return safe_nodes

        routed: list[list[float]] = []
        if start_xy is not None:
            entry_p0 = [float(start_xy[0]), float(start_xy[1]), safe_nodes[0][2]]
            routed.extend(self._segment_detours(entry_p0, safe_nodes[0]))

        n_nodes = len(safe_nodes)
        for i in range(n_nodes):
            p0 = safe_nodes[i]
            routed.append(p0)
            if i == n_nodes - 1 and self.path_mode != "patrol":
                continue
            p1 = safe_nodes[(i + 1) % n_nodes]
            routed.extend(self._segment_detours(p0, p1))
        return routed

    def evaluate_seabed_depth(self, n: float, e: float) -> float:
        """Compute local seabed depth D_seabed(N, E) accounting for slope or uneven terrain undulations."""
        base = float(self.seabed_depth_m)
        if self.terrain_mode == "sloping":
            d = base + self.terrain_slope_n * n + self.terrain_slope_e * e
        elif self.terrain_mode == "uneven":
            d = base - 1.15 * np.sin(0.18 * n) * np.cos(0.16 * e) - 0.65 * np.sin(0.34 * n + 0.28 * e)
        else:
            d = base
        return float(np.clip(d, 2.2, 260.0))

    def get_safe_depth_bounds(self, n: float, e: float, enforce_surface_margin: bool = False) -> tuple[float, float]:
        """Compute [min_safe_z, max_safe_z] honoring hull+DVL keel clearance and free-surface headroom."""
        local_seabed = self.evaluate_seabed_depth(n, e)
        # Hull radius (0.16) + DVL pod (0.21) + dynamic pitch/maneuvering safety margin
        safe_clearance = 1.25 if local_seabed >= 4.5 else max(0.65, 0.28 * local_seabed)
        min_z = 0.55 if (enforce_surface_margin and local_seabed >= 3.0) else (0.16 if enforce_surface_margin else 0.05)
        max_z = max(min_z + 0.20, local_seabed - safe_clearance)
        return float(min_z), float(max_z)

    def plan_safe_waypoint(self, n: float, e: float, z: float, is_path_mode: bool = False) -> list[float]:
        """Validate/adjust waypoint depth & obstacle rock clearance so AUV never scrapes seabed or collides."""
        nx, ny, nz = float(n), float(e), float(z)
        obstacles = self._get_active_obstacles(nz)
        for rx, ry, rad in obstacles:
            dx, dy = nx - rx, ny - ry
            d_r = float(np.hypot(dx, dy))
            if d_r < rad + 1.15:
                push = rad + 1.25
                ang = float(np.arctan2(dy, dx)) if d_r > 1e-3 else 0.0
                nx = rx + push * float(np.cos(ang))
                ny = ry + push * float(np.sin(ang))
                self.waypoint_clamped_safe = True

        min_z, max_z = self.get_safe_depth_bounds(nx, ny, enforce_surface_margin=is_path_mode)
        if is_path_mode and nz > max_z - 0.10:
            # Deep or near-bottom preset requested in shallow sea -> fly safe mid-water column cruise depth
            nz = float(np.clip(0.48 * self.evaluate_seabed_depth(nx, ny), min_z, max_z))
            self.waypoint_clamped_safe = True
        elif nz > max_z and (is_path_mode or self.seabed_depth_m <= 18.0):
            nz = max_z
            self.waypoint_clamped_safe = True
        elif nz < min_z and is_path_mode:
            nz = min_z
            self.waypoint_clamped_safe = True
        return [nx, ny, nz]

    def apply_ui_payload(self, payload: dict) -> None:
        """Apply a UI JSON command packet from Unity."""
        if payload.get("reset_sim"):
            prev_seabed = self.seabed_depth_m
            prev_insp = self.inspection_mode
            self.reset()
            self.seabed_depth_m = prev_seabed
            self.inspection_mode = prev_insp
        if "seabed_depth_m" in payload:
            self.seabed_depth_m = float(np.clip(payload["seabed_depth_m"], 2.5, 250.0))
        if "terrain_mode" in payload and payload["terrain_mode"] in ("flat", "sloping", "uneven"):
            self.terrain_mode = str(payload["terrain_mode"])
        if "terrain_slope_n" in payload:
            self.terrain_slope_n = float(np.clip(payload["terrain_slope_n"], -0.25, 0.25))
        if "terrain_slope_e" in payload:
            self.terrain_slope_e = float(np.clip(payload["terrain_slope_e"], -0.25, 0.25))
        if "vertical_sonar_mode" in payload:
            self.vertical_sonar_mode = bool(payload["vertical_sonar_mode"])
        if "init_z" in payload:
            max_z = max(self.seabed_depth_m - SEABED_CLEARANCE_M, 1.5)
            z_init = float(np.clip(payload["init_z"], 0.16, max_z))
            self.current_x[2] = z_init
            self.ukf.x[2] = z_init
            self.target_state[2] = z_init
            self._manual_z_hold = z_init
            self._vel_z_hold = z_init
        if "inspection_mode" in payload:
            self.inspection_mode = bool(payload["inspection_mode"])
        if "actuator_config" in payload and payload["actuator_config"] in ("4fan", "8fan"):
            self.actuator_config = str(payload["actuator_config"])

        mode = payload.get("controller_mode")
        if mode in ("fossen", "pinn"):
            if mode == "pinn" and self.ort_session is None:
                pass
            else:
                self.controller_mode = mode

        if any(k in payload for k in ("target_x", "target_y", "target_z", "seabed_depth_m", "terrain_mode", "path_mode")):
            self.waypoint_clamped_safe = False
        raw_tx = float(payload.get("target_x", self.target_state[0]))
        raw_ty = float(payload.get("target_y", self.target_state[1]))
        raw_tz = float(payload.get("target_z", self.target_state[2]))

        p_mode = payload.get("path_mode")
        active_p_mode = p_mode if p_mode in ("waypoint", "patrol", "survey") else self.path_mode
        seabed_changed = "seabed_depth_m" in payload and abs(self.seabed_depth_m - self._last_ui_seabed_m) > 0.05
        terrain_changed = "terrain_mode" in payload and self.terrain_mode != self._last_ui_terrain_mode
        path_z_changed = "target_z" in payload and abs(raw_tz - self._last_ui_path_z) > 0.05
        mode_switched = p_mode in ("waypoint", "patrol", "survey") and p_mode != self.path_mode

        if active_p_mode == "waypoint":
            if any(k in payload for k in ("target_x", "target_y", "target_z", "seabed_depth_m", "terrain_mode")):
                safe_wp = self.plan_safe_waypoint(raw_tx, raw_ty, raw_tz, is_path_mode=False)
                self.target_state[0:3] = safe_wp
            else:
                self.target_state[0:3] = [raw_tx, raw_ty, raw_tz]

        if mode_switched or (active_p_mode in ("patrol", "survey") and (seabed_changed or terrain_changed or path_z_changed)):
            self.path_mode = active_p_mode
            if active_p_mode == "waypoint":
                self.path_waypoints = []
                self.path_wp_idx = 0
                self.path_completed = False
                safe_wp = self.plan_safe_waypoint(raw_tx, raw_ty, raw_tz, is_path_mode=False)
                self.target_state[0:3] = safe_wp
            else:
                if mode_switched:
                    # Anchor route ONCE at mode activation so 20 Hz UDP heartbeats NEVER drag the route across the map
                    self._path_anchor_xy = np.clip(self.current_x[0:2], -14.0, 14.0)
                    self.path_wp_idx = 0
                    self.path_completed = False
                ref_z = raw_tz if ("target_z" in payload) else float(self.target_state[2])
                raw_wps = self._generate_path_waypoints(
                    active_p_mode, float(self._path_anchor_xy[0]), float(self._path_anchor_xy[1]), ref_z
                )
                self.path_waypoints = self._plan_path_sequence(raw_wps, start_xy=(float(self.current_x[0]), float(self.current_x[1])))
                if self.path_waypoints:
                    idx = min(self.path_wp_idx, len(self.path_waypoints) - 1)
                    self.path_wp_idx = idx
                    self.target_state[0:3] = self.path_waypoints[idx]

        self._last_ui_seabed_m = self.seabed_depth_m
        self._last_ui_terrain_mode = self.terrain_mode
        if "target_z" in payload:
            self._last_ui_path_z = raw_tz

        g_mode = payload.get("guidance_mode")
        if g_mode in ("position", "velocity", "attitude", "manual"):
            if g_mode != self.guidance_mode:
                self._manual_z_hold = float(self.current_x[2])
                self._vel_z_hold = float(self.current_x[2])
                self._att_err_int[:] = 0.0
                self._guided_psi = float(self.current_x[5])
            self.guidance_mode = g_mode
        if "target_vx" in payload or "target_vy" in payload or "target_vz" in payload:
            self.target_vel_body[0] = float(np.clip(payload.get("target_vx", self.target_vel_body[0]), -2.8, 2.8))
            self.target_vel_body[1] = float(np.clip(payload.get("target_vy", self.target_vel_body[1]), -1.5, 1.5))
            self.target_vel_body[2] = float(np.clip(payload.get("target_vz", self.target_vel_body[2]), -1.2, 1.2))
        if "target_roll_deg" in payload:
            self.target_state[3] = float(np.radians(np.clip(payload["target_roll_deg"], -85.0, 85.0)))
        if "target_pitch_deg" in payload:
            self.target_state[4] = float(np.radians(np.clip(payload["target_pitch_deg"], -90.0, 90.0)))
        if "target_yaw_deg" in payload:
            yaw_rad = float(np.radians(payload["target_yaw_deg"]))
            self.target_state[5] = float((yaw_rad + np.pi) % (2.0 * np.pi) - np.pi)
        for ax_idx, key in enumerate(
            ("manual_surge", "manual_sway", "manual_heave", "manual_roll", "manual_pitch", "manual_yaw")
        ):
            if key in payload:
                self.manual_axes[ax_idx] = float(np.clip(payload[key], -1.0, 1.0))

        temp_c = float(payload.get("temperature", self.current_env[0]))
        salinity_psu = float(payload.get("salinity", self.current_env[1]))
        depth_m = max(float(self.current_x[2]), 0.1)

        self.current_env[0] = temp_c
        self.current_env[1] = salinity_psu
        self.current_env[2] = compute_seawater_density(temp_c, salinity_psu, depth_m)
        self.current_env[3] = compute_medwin_sound_speed(temp_c, salinity_psu, depth_m)
        self.viscosity = compute_seawater_viscosity(temp_c, salinity_psu)

        # True fluid ocean current velocity (NED m/s) via cartesian or polar speed+dir
        if "current_speed" in payload and "current_dir_deg" in payload and "current_vx" not in payload:
            c_spd = float(np.clip(payload["current_speed"], 0.0, 2.5))
            c_rad = np.radians(float(payload["current_dir_deg"]))
            self.current_vel_ned[0] = c_spd * float(np.cos(c_rad))
            self.current_vel_ned[1] = c_spd * float(np.sin(c_rad))
        else:
            self.current_vel_ned[0] = float(payload.get("current_vx", self.current_vel_ned[0]))
            self.current_vel_ned[1] = float(payload.get("current_vy", self.current_vel_ned[1]))

        # Explicit disturbance forces (N): accept new dist_force_x/y or legacy ocean_current_x/y
        if "dist_force_x" in payload:
            self.injected_cx = float(payload["dist_force_x"])
        elif "ocean_current_x" in payload:
            self.injected_cx = float(payload["ocean_current_x"])

        if "dist_force_y" in payload:
            self.injected_cy = float(payload["dist_force_y"])
        elif "ocean_current_y" in payload:
            self.injected_cy = float(payload["ocean_current_y"])

        self.f_0 = float(payload.get("drfm_freq_hz", self.f_0))
        self.phantom_dist = float(payload.get("drfm_dist_m", self.phantom_dist))
        self.phantom_vel = float(payload.get("drfm_vel_mps", self.phantom_vel))

        self.wave_height = float(np.clip(payload.get("wave_height", self.wave_height), 0.0, 5.0))
        self.wave_period = float(np.clip(payload.get("wave_period", self.wave_period), 1.5, 20.0))
        self.wave_dir_deg = float(payload.get("wave_direction_deg", self.wave_dir_deg))
        if "enable_side_fans" in payload:
            self.enable_side_fans = bool(payload["enable_side_fans"])
        if "paused" in payload:
            self.paused = bool(payload["paused"])

    def compute_do_mpc(self, x_clean: np.ndarray, rho: float) -> np.ndarray:
        """
        Compute cascaded Adaptive ILOS guidance + DO-MPC generalized acceleration command, then map
        onto the 9-unit propulsion suite + X-stern fins + Variable Buoyancy System (VBS).

        Frames & units:
          - x_clean[0:3]: Inertial NED position [N, E, D] in meters (D > 0 underwater).
          - x_clean[3:6]: ZYX Euler attitude [roll, pitch, yaw] in radians.
          - x_clean[6:9]: Body-fixed linear velocity [u_surge, v_sway, w_heave] in m/s.
          - x_clean[9:12]: Body-fixed angular rates [p, q, r] in rad/s.
          - Returned tau_cmd: [X, Y, Z (N), K, M, N (N*m)] bounded within actuator limits.
        """
        eta = x_clean[0:6]
        nu = x_clean[6:12]

        # Advance multi-waypoint Patrol (closed loop) / Survey (bounded coverage with clean completion)
        if self.guidance_mode == "position" and self.path_mode in ("patrol", "survey") and self.path_waypoints:
            n_wps = len(self.path_waypoints)
            if self.path_mode == "survey" and self.path_completed:
                self.target_state[0:3] = self.plan_safe_waypoint(*self.path_waypoints[-1], is_path_mode=True)
            else:
                idx = self.path_wp_idx % n_wps
                wp_cur = self.plan_safe_waypoint(*self.path_waypoints[idx], is_path_mode=True)
                wp_prev = self.plan_safe_waypoint(*self.path_waypoints[(idx - 1) % n_wps], is_path_mode=True)
                self.target_state[0:3] = wp_cur
                seg_dx = float(wp_cur[0] - wp_prev[0])
                seg_dy = float(wp_cur[1] - wp_prev[1])
                seg_len = float(np.hypot(seg_dx, seg_dy))
                dist_wp_2d = float(np.hypot(wp_cur[0] - eta[0], wp_cur[1] - eta[1]))
                is_last_survey = (self.path_mode == "survey" and idx == n_wps - 1)
                switch_radius = 1.15 if is_last_survey else (min(2.4, 0.28 * seg_len) if seg_len > 4.0 else 1.65)
                if dist_wp_2d < switch_radius and abs(wp_cur[2] - eta[2]) < 1.8:
                    if is_last_survey:
                        self.path_completed = True
                    else:
                        self.path_wp_idx = (idx + 1) % n_wps
                        self._leg_start_xy = np.copy(eta[0:2])
                        self._los_y_int = 0.0
                        self.target_state[0:3] = self.plan_safe_waypoint(*self.path_waypoints[self.path_wp_idx], is_path_mode=True)

        # Track leg origin and reset capture latch whenever target XY moves
        if float(np.hypot(self.target_state[0] - self._last_wp_xy[0], self.target_state[1] - self._last_wp_xy[1])) > 0.5:
            self._leg_start_xy = np.copy(eta[0:2])
            self._last_wp_xy = np.copy(self.target_state[0:2])
            self._los_y_int = 0.0
            if self.path_mode == "waypoint":
                self._hold_latched = False
                self._capture_dwell_s = 0.0

        c_ps, s_ps = np.cos(eta[5]), np.sin(eta[5])
        err_pos = self.target_state[0:3] - eta[0:3]
        dist_xy = float(np.hypot(err_pos[0], err_pos[1]))
        in_transit = False

        if self.guidance_mode == "velocity":
            self.mission_state = "IDLE"
            self.weathervaning_active = False
            self.last_cross_track_m = 0.0
            self.last_desired_heading_rad = float(eta[5])
            self.last_heading_err_rad = 0.0
            if abs(self.target_vel_body[2]) >= 0.02:
                self._vel_z_hold = float(eta[2])
                w_ref = float(self.target_vel_body[2])
                self._depth_err_int = float(np.clip(self._depth_err_int * 0.92, -25.0, 25.0))
                vbs_target = float(np.clip(-0.0015 * w_ref, -fossen.VBS_MAX_DELTA_VOL, fossen.VBS_MAX_DELTA_VOL))
            else:
                z_err_vel = self._vel_z_hold - float(eta[2])
                self._depth_err_int = float(np.clip(self._depth_err_int + z_err_vel * self.dt, -25.0, 25.0))
                z_dot_cmd = float(np.clip(1.1 * z_err_vel, -0.5, 0.5))
                w_ref = (
                    z_dot_cmd + np.sin(eta[4]) * nu[0] - np.cos(eta[4]) * np.sin(eta[3]) * nu[1]
                ) / max(float(np.cos(eta[4]) * np.cos(eta[3])), 0.25)
                vbs_target = float(
                    np.clip(-0.0022 * z_err_vel - 0.0003 * self._depth_err_int, -fossen.VBS_MAX_DELTA_VOL, fossen.VBS_MAX_DELTA_VOL)
                )

            # Slew-limit step velocity changes within physical thruster acceleration envelope
            self._vel_sp_ramped[0] += float(np.clip(self.target_vel_body[0] - self._vel_sp_ramped[0], -1.8 * self.dt, 1.8 * self.dt))
            self._vel_sp_ramped[1] += float(np.clip(self.target_vel_body[1] - self._vel_sp_ramped[1], -0.85 * self.dt, 0.85 * self.dt))
            v_ref_body = np.array([self._vel_sp_ramped[0], self._vel_sp_ramped[1], w_ref], dtype=np.float64)
            att_err = np.array([self.target_state[3] - eta[3], self.target_state[4] - eta[4], 0.0], dtype=np.float64)
            att_err = (att_err + np.pi) % (2.0 * np.pi) - np.pi
            self._att_err_int[0:2] = np.clip(self._att_err_int[0:2] + att_err[0:2] * self.dt, -0.35, 0.35)
            nu_dot_ref = np.zeros(6, dtype=np.float64)
            nu_dot_ref[0:3] = np.array([2.2, 2.0, 3.2]) * (v_ref_body - nu[0:3])
            nu_dot_ref[3:6] = (
                np.array([12.0, 10.0, 0.0]) * att_err
                + np.array([2.5, 2.0, 0.0]) * self._att_err_int
                - np.array([5.5, 5.2, 2.8]) * nu[3:6]
            )
        elif self.guidance_mode == "attitude":
            self.mission_state = "IDLE"
            # Hold XYZ cleanly while decoupling Roll/Pitch/Yaw setpoints (quaternion error handles +/-90 deg)
            self._depth_err_int = float(np.clip(self._depth_err_int + err_pos[2] * self.dt, -25.0, 25.0))
            vbs_target = float(
                np.clip(-0.0020 * err_pos[2] - 0.0002 * self._depth_err_int, -fossen.VBS_MAX_DELTA_VOL, fossen.VBS_MAX_DELTA_VOL)
            )
            self.weathervaning_active = False
            self.last_cross_track_m = 0.0
            self.last_desired_heading_rad = float(self.target_state[5])
            target_pitch = float(np.radians(90.0)) if self.vertical_sonar_mode else float(self.target_state[4])
            q_des = fossen.euler_to_quat(float(self.target_state[3]), target_pitch, float(self.target_state[5]))
            q_cur = self.q_bn if (self.vertical_sonar_mode or abs(target_pitch) > np.radians(55.0) or abs(eta[4]) > np.radians(55.0)) else fossen.euler_to_quat(float(eta[3]), float(eta[4]), float(eta[5]))
            rot_err_body = fossen.quat_attitude_error_body(q_cur, q_des)
            R_cur = fossen.quat_to_rot(q_cur)
            err_body_lin = R_cur.T @ err_pos
            self.last_heading_err_rad = float(rot_err_body[2])
            self._att_err_int = np.clip(self._att_err_int + rot_err_body * self.dt, -0.4, 0.4)
            pos_smooth_lin = np.tanh(err_body_lin) * np.minimum(np.abs(err_body_lin), 2.0)
            att_smooth = np.tanh(rot_err_body * 2.2)
            att_kp_lin = np.array([1.2, 1.2, 1.8], dtype=np.float64)
            att_kp_rot = np.array([4.8, 4.8, 4.4], dtype=np.float64)
            att_ki_rot = np.array([2.2, 2.2, 1.0], dtype=np.float64)
            att_kd = np.array([3.0, 3.0, 4.2, 3.4, 3.8, 3.4], dtype=np.float64)
            nu_dot_ref = np.concatenate((
                att_kp_lin * pos_smooth_lin,
                att_kp_rot * att_smooth + att_ki_rot * self._att_err_int,
            )) - att_kd * nu
        elif self.guidance_mode == "manual":
            self.mission_state = "IDLE"
            # Fly-by-wire 6-axis pilot control: slew-shaped surge, CG decoupling, Earth depth-hold, Pitch/Roll SAS
            for ax_idx in range(6):
                target_ax = self.manual_axes[ax_idx]
                rate = 6.0 if abs(target_ax) < abs(self._manual_ramped[ax_idx]) else 2.8
                max_step = rate * self.dt
                self._manual_ramped[ax_idx] += float(np.clip(target_ax - self._manual_ramped[ax_idx], -max_step, max_step))

            if abs(self._manual_ramped[2]) >= 0.05:
                self._manual_z_hold = float(eta[2])
                self._depth_err_int = 0.0
                vbs_target = float(np.clip(-0.0025 * self._manual_ramped[2], -fossen.VBS_MAX_DELTA_VOL, fossen.VBS_MAX_DELTA_VOL))
                heave_sas = 0.0
            else:
                z_err_man = self._manual_z_hold - float(eta[2])
                self._depth_err_int = float(np.clip(self._depth_err_int + z_err_man * self.dt, -20.0, 20.0))
                z_dot_man = (-np.sin(eta[4]) * nu[0] + np.cos(eta[4]) * np.sin(eta[3]) * nu[1] + np.cos(eta[4]) * np.cos(eta[3]) * nu[2])
                vbs_target = float(np.clip(-0.0020 * z_err_man - 0.0002 * self._depth_err_int, -fossen.VBS_MAX_DELTA_VOL, fossen.VBS_MAX_DELTA_VOL))
                heave_sas = 110.0 * np.tanh(z_err_man) - 180.0 * z_dot_man

            self.weathervaning_active = False
            self.last_cross_track_m = 0.0
            self.last_desired_heading_rad = float(eta[5])
            self.last_heading_err_rad = 0.0

            manual_scales = np.array([360.0, 165.0, 95.0, 22.0, 34.0, 48.0], dtype=np.float64)
            u_dot_est = (nu[0] - self._prev_u_cmd_est) / max(self.dt, 1e-3)
            self._prev_u_cmd_est = float(nu[0])
            cg_pitch_ff = fossen.MASS_DRY * fossen.Z_G * float(np.clip(u_dot_est, -3.5, 3.5))
            c_rot_stab = fossen.compute_coriolis(nu, rho=rho)[3:6]

            sway_sas = -65.0 * nu[1] if abs(self._manual_ramped[1]) < 0.05 else -18.0 * nu[1]
            roll_trim = (-95.0 * eta[3] - 26.0 * nu[3]) if abs(self._manual_ramped[3]) < 0.05 else -12.0 * nu[3]
            pitch_trim = (-140.0 * eta[4] - 42.0 * nu[4] + cg_pitch_ff) if abs(self._manual_ramped[4]) < 0.05 else (-18.0 * nu[4] + cg_pitch_ff)
            yaw_sas = -45.0 * nu[5] if abs(self._manual_ramped[5]) < 0.05 else -14.0 * nu[5]

            tau_manual = manual_scales * self._manual_ramped - np.array([42.0, 0.0, 28.0, 6.0, 12.0, 0.0]) * nu
            tau_manual[1] += sway_sas
            tau_manual[2] += heave_sas
            tau_manual[3] += roll_trim
            tau_manual[4] += pitch_trim
            tau_manual[5] += yaw_sas
            tau_manual[3:6] += c_rot_stab

            g_passive = fossen.compute_restoring_forces(eta, rho, 0.0)
            g_passive[3:6] = 0.0
            vbs_delta = float(np.clip(vbs_target - self.current_env[4], -fossen.VBS_PUMP_RATE * self.dt, fossen.VBS_PUMP_RATE * self.dt))
            self.current_env[4] += vbs_delta
            alloc = fossen.allocate_actuators(
                tau_manual + g_passive,
                nu,
                rho,
                enable_side_fans=self.enable_side_fans,
                actuator_config=self.actuator_config,
            )
            tau_cmd = np.copy(alloc["tau_actual"])
            tau_cmd[0:3] = np.clip(tau_cmd[0:3], -800.0, 800.0)
            tau_cmd[3:6] = np.clip(tau_cmd[3:6], -120.0, 120.0)
            self.last_tau_cmd = tau_cmd
            self.last_aft_rpm = alloc["aft_rpm"]
            self.last_side_fan_rpm = alloc["side_fan_rpm"]
            self.last_side_fan_rpms = alloc["side_fan_rpms"]
            self.last_vert_fan_rpms = alloc["vert_fan_rpms"]
            self.last_fins = alloc["fins"]
            self.last_saturation = alloc["saturation"]
            self.last_onnx_ms = 0.0
            self.last_pinn_residual = 0.0
            self.envelope_exceeded = bool(alloc["saturation"] >= 0.99)
            return self.last_tau_cmd
        else:
            # Outer guidance: Adaptive ILOS for transit (>= 2.2m) + precision station-keeping (< 2.2m)
            self._depth_err_int = float(np.clip(self._depth_err_int + err_pos[2] * self.dt, -25.0, 25.0))
            vbs_target = float(
                np.clip(-0.0020 * err_pos[2] - 0.0002 * self._depth_err_int, -fossen.VBS_MAX_DELTA_VOL, fossen.VBS_MAX_DELTA_VOL)
            )
            tau_d_ned_x = c_ps * self.tau_d_hat[0] - s_ps * self.tau_d_hat[1]
            tau_d_ned_y = s_ps * self.tau_d_hat[0] + c_ps * self.tau_d_hat[1]
            lat_cap = 160.0 if self.enable_side_fans else 55.0

            leg_dx = float(self.target_state[0] - self._leg_start_xy[0])
            leg_dy = float(self.target_state[1] - self._leg_start_xy[1])
            leg_len = float(np.hypot(leg_dx, leg_dy))
            if leg_len >= 1.0:
                alpha_k = float(np.arctan2(leg_dy, leg_dx))
                y_e = float(-(eta[0] - self._leg_start_xy[0]) * np.sin(alpha_k) + (eta[1] - self._leg_start_xy[1]) * np.cos(alpha_k))
            else:
                alpha_k = float(np.arctan2(err_pos[1], err_pos[0])) if dist_xy > 0.25 else float(self.target_state[5])
                y_e = 0.0
            self.last_cross_track_m = y_e

            # Adaptive ILOS + Braking Approach + Hysteresis Capture & Station-Keeping State Machine
            dist_3d = float(np.linalg.norm(err_pos))
            v_horiz = float(np.hypot(nu[0], nu[1]))
            h_target_err = abs(float(((self.target_state[5] - eta[5] + np.pi) % (2.0 * np.pi)) - np.pi))

            guided_target = np.copy(self.target_state)
            if self.path_mode in ("patrol", "survey"):
                if self.path_mode == "survey" and self.path_completed:
                    self.mission_state = "HOLD" if float(np.linalg.norm(err_pos)) < 1.35 else "CAPTURE"
                    self._hold_latched = self.mission_state == "HOLD"
                    in_transit = False
                else:
                    self.mission_state = "PATH_FOLLOWING"
                    self._hold_latched = False
                    in_transit = dist_xy >= 1.2
            else:
                if self._hold_latched:
                    if dist_3d > 1.35:
                        self._hold_latched = False
                        self._capture_dwell_s = 0.0
                        self.mission_state = "RECOVERY"
                        in_transit = dist_xy >= 1.25
                    else:
                        self.mission_state = "HOLD"
                        in_transit = False
                elif dist_xy > 5.0:
                    self.mission_state = "PATH_FOLLOWING"
                    self._capture_dwell_s = 0.0
                    in_transit = True
                elif dist_xy > 0.95:
                    self.mission_state = "APPROACH"
                    self._capture_dwell_s = 0.0
                    in_transit = True
                else:
                    self.mission_state = "CAPTURE"
                    in_transit = False
                    if dist_3d <= 0.60 and v_horiz <= 0.25 and h_target_err <= np.radians(12.0):
                        self._capture_dwell_s += self.dt
                        if self._capture_dwell_s >= 0.50:
                            self._hold_latched = True
                            self.mission_state = "HOLD"
                    else:
                        self._capture_dwell_s = max(0.0, self._capture_dwell_s - 0.5 * self.dt)

            self._ndo_wv_filt = 0.06 * self.tau_d_hat + 0.94 * self._ndo_wv_filt
            wv_ned_x = c_ps * self._ndo_wv_filt[0] - s_ps * self._ndo_wv_filt[1]
            wv_ned_y = s_ps * self._ndo_wv_filt[0] + c_ps * self._ndo_wv_filt[1]
            wv_lat_abs = abs(float(self._ndo_wv_filt[1]))
            wv_hi = (0.65 if in_transit else 0.85) * lat_cap
            wv_lo = 0.45 * lat_cap

            if in_transit:
                delta = float(np.clip(0.85 * dist_xy, 2.5, 5.5))
                along_overshoot = float(-err_pos[0] * np.cos(alpha_k) - err_pos[1] * np.sin(alpha_k))
                if (self.path_mode == "waypoint" and along_overshoot > -0.25) or along_overshoot > 0.35:
                    # Vehicle is past or abeam of waypoint endpoint: steer bearing directly back to target
                    psi_los = float(np.arctan2(err_pos[1], err_pos[0]))
                    self._los_y_int = 0.0
                else:
                    self._los_y_int = float(
                        np.clip(self._los_y_int + y_e * self.dt * (delta / max(np.hypot(delta, y_e), 1e-3)), -5.0, 5.0)
                    )
                    psi_los = alpha_k + float(np.arctan(-(y_e + 0.14 * self._los_y_int) / delta))
                if wv_lat_abs > wv_hi or (self.weathervaning_active and wv_lat_abs > wv_lo):
                    req_x = err_pos[0] * 18.0 - wv_ned_x
                    req_y = err_pos[1] * 18.0 - wv_ned_y
                    if np.hypot(req_x, req_y) > 1.0:
                        psi_los = float(np.arctan2(req_y, req_x))
                        self.weathervaning_active = True
                else:
                    self.weathervaning_active = False

                yaw_step = float(((psi_los - self._guided_psi + np.pi) % (2.0 * np.pi)) - np.pi)
                max_yaw_step = np.radians(28.0 if self.path_mode in ("patrol", "survey") else 32.0) * self.dt
                self._guided_psi = float(((self._guided_psi + np.clip(yaw_step, -max_yaw_step, max_yaw_step) + np.pi) % (2.0 * np.pi)) - np.pi)
                guided_target[5] = self._guided_psi
            elif (wv_lat_abs > 0.85 * lat_cap and dist_xy > 0.55) or (self.weathervaning_active and wv_lat_abs > 0.55 * lat_cap and dist_xy > 0.30):
                # Smoothly weathervane nose into strong sustained cross-current without instantaneous 100+ deg snapping
                req_x = err_pos[0] * 18.0 - wv_ned_x
                req_y = err_pos[1] * 18.0 - wv_ned_y
                psi_des = float(self._guided_psi)
                if np.hypot(req_x, req_y) > 1.0:
                    psi_des = float(np.arctan2(req_y, req_x))
                    self.weathervaning_active = True
                yaw_step = float(((psi_des - self._guided_psi + np.pi) % (2.0 * np.pi)) - np.pi)
                max_yaw_step = np.radians(32.0) * self.dt
                self._guided_psi = float(((self._guided_psi + np.clip(yaw_step, -max_yaw_step, max_yaw_step) + np.pi) % (2.0 * np.pi)) - np.pi)
                guided_target[5] = self._guided_psi
            else:
                self.weathervaning_active = False
                yaw_step = float(((self.target_state[5] - self._guided_psi + np.pi) % (2.0 * np.pi)) - np.pi)
                max_yaw_step = np.radians(34.0) * self.dt
                self._guided_psi = float(((self._guided_psi + np.clip(yaw_step, -max_yaw_step, max_yaw_step) + np.pi) % (2.0 * np.pi)) - np.pi)
                guided_target[5] = self._guided_psi

            err_eta = guided_target[0:6] - eta
            err_eta[3:6] = (err_eta[3:6] + np.pi) % (2.0 * np.pi) - np.pi
            self.last_desired_heading_rad = float(guided_target[5])
            self.last_heading_err_rad = float(err_eta[5])
            err_body = np.copy(err_eta)
            err_body[0] = c_ps * err_eta[0] + s_ps * err_eta[1]
            err_body[1] = -s_ps * err_eta[0] + c_ps * err_eta[1]

            if self.vertical_sonar_mode:
                # Vertical Sonar-Up 6-DOF Station-Keeping & Maneuvering Mode (+90 deg pitch without gimbal lock)
                target_pitch = float(np.radians(90.0))
                self._vertical_blend_pitch += float(np.clip(target_pitch - self._vertical_blend_pitch, -np.radians(24.0) * self.dt, np.radians(24.0) * self.dt))
                q_des = fossen.euler_to_quat(0.0, self._vertical_blend_pitch, float(self.target_state[5]))
                rot_err = fossen.quat_attitude_error_body(self.q_bn, q_des)
                R_cur = fossen.quat_to_rot(self.q_bn)
                err_body_3d = R_cur.T @ err_pos
                self.mission_state = "HOLD" if float(np.linalg.norm(err_pos)) <= 0.75 else "APPROACH"
                self.weathervaning_active = False
                self.last_desired_heading_rad = float(self.target_state[5])
                self.last_heading_err_rad = float(rot_err[2])
                pos_s = np.tanh(err_body_3d) * np.minimum(np.abs(err_body_3d), 2.0)
                rot_s = np.tanh(rot_err * 2.4)
                if float(np.linalg.norm(rot_err)) > 0.18:
                    # Prioritize 8-fan attitude torque during large pitch transitions rather than fighting body-Z lateral drag
                    pos_s[1:3] *= 0.35
                nu_dot_ref = np.array([
                    1.65 * pos_s[0] - 3.2 * nu[0],
                    1.45 * pos_s[1] - 3.2 * nu[1],
                    1.45 * pos_s[2] - 3.2 * nu[2],
                    4.8 * rot_s[0] - 3.6 * nu[3],
                    5.2 * rot_s[1] - 4.0 * nu[4],
                    4.0 * rot_s[2] - 3.4 * nu[5],
                ], dtype=np.float64)
            else:
                self._vertical_blend_pitch = float(eta[4])
                pos_smooth = np.tanh(err_body) * np.minimum(np.abs(err_body), 2.0)
                pos_smooth[3:6] = np.tanh(err_body[3:6] * 2.0)
                kp_eff = np.array([1.25, 1.35, 1.45, 3.2, 3.2, 3.0], dtype=np.float64)
                kd_eff = np.array([3.2, 3.2, 4.2, 3.2, 3.6, 3.4], dtype=np.float64)
                nu_dot_hold = kp_eff * pos_smooth - kd_eff * nu
                nu_dot_hold[2] = 4.2 * (1.30 * float(np.tanh(0.30 * err_body[2])) - nu[2])
                if abs(eta[4]) > np.radians(55.0):
                    rot_lvl = fossen.quat_attitude_error_body(self.q_bn, fossen.euler_to_quat(0.0, 0.0, float(guided_target[5])))
                    nu_dot_hold[3:6] = 4.6 * np.tanh(rot_lvl * 2.2) - np.array([3.8, 4.0, 3.4]) * nu[3:6]

                if in_transit:
                    cos_raw = float(np.cos(err_eta[5]))
                    heading_cos = max(0.0, cos_raw)
                    cos_factor = max(0.32, heading_cos) if cos_raw >= 0.0 else max(0.0, 0.32 * (1.0 + cos_raw))
                    if self.path_mode in ("patrol", "survey"):
                        u_target = min(1.65, max(0.75, 0.62 * dist_xy)) * (max(0.28, heading_cos) if cos_raw >= 0.0 else 0.0)
                    else:
                        u_brake = float(np.sqrt(2.0 * 0.56 * max(dist_xy - 0.25, 0.0)))
                        u_mag = min(2.25, u_brake, 0.80 * dist_xy)
                        if self.weathervaning_active and err_body[0] < -0.15:
                            u_target = -min(0.65, 0.55 * abs(float(err_body[0])))
                        else:
                            u_target = u_mag * cos_factor
                    self._u_cruise_filt += float(np.clip(u_target - self._u_cruise_filt, -2.4 * self.dt, 2.4 * self.dt))
                    u_cruise = self._u_cruise_filt
                    nu_dot_transit = np.zeros(6, dtype=np.float64)
                    nu_dot_transit[0] = 2.6 * (u_cruise - nu[0])
                    nu_dot_transit[1] = 1.35 * float(np.tanh(err_body[1])) - 3.4 * nu[1]
                    nu_dot_transit[2] = 4.2 * (1.30 * float(np.tanh(0.30 * err_body[2])) - nu[2])
                    if abs(eta[4]) > np.radians(55.0):
                        rot_lvl = fossen.quat_attitude_error_body(self.q_bn, fossen.euler_to_quat(0.0, 0.0, float(guided_target[5])))
                        nu_dot_transit[3] = 5.0 * float(np.tanh(rot_lvl[0] * 2.2)) - 4.2 * nu[3]
                        nu_dot_transit[4] = 5.4 * float(np.tanh(rot_lvl[1] * 2.2)) - 4.4 * nu[4]
                        nu_dot_transit[5] = 3.2 * float(np.tanh(rot_lvl[2] * 2.0)) - 3.4 * nu[5]
                    else:
                        nu_dot_transit[3] = 7.5 * (-eta[3]) - 4.8 * nu[3]
                        nu_dot_transit[4] = 8.5 * (-eta[4]) - 5.2 * nu[4]
                        nu_dot_transit[5] = 2.6 * float(np.tanh(err_eta[5] * 1.7)) - 3.4 * nu[5]
                    # C0 continuous blend across transit entry [1.25..2.50 m] removes abrupt recovery braking walls
                    t_blend = 1.0 if self.path_mode in ("patrol", "survey") else float(np.clip((dist_xy - 1.25) / 1.25, 0.0, 1.0))
                    nu_dot_ref = (1.0 - t_blend) * nu_dot_hold + t_blend * nu_dot_transit
                else:
                    self._u_cruise_filt = float(nu[0])
                    nu_dot_ref = nu_dot_hold

        if self.vertical_sonar_mode or abs(eta[4]) > np.radians(45.0):
            vbs_target = 0.0
        vbs_delta = float(np.clip(vbs_target - self.current_env[4], -fossen.VBS_PUMP_RATE * self.dt, fossen.VBS_PUMP_RATE * self.dt))
        self.current_env[4] += vbs_delta

        # Continuous C1 VBS compensation ramp near hover eliminates +/-50N step jump at 0.08m
        if self.guidance_mode == "position" and not (self.vertical_sonar_mode or abs(eta[4]) > np.radians(45.0)):
            vbs_blend = float(np.clip(1.0 - abs(err_pos[2]) / 0.45, 0.0, 1.0))
            g_ctrl_vol = vbs_blend * self.current_env[4]
        else:
            g_ctrl_vol = 0.0
        q_ctrl = self.q_bn if (self.vertical_sonar_mode or abs(eta[4]) > np.radians(55.0)) else fossen.euler_to_quat(float(eta[3]), float(eta[4]), float(eta[5]))
        d_ctrl = fossen.quat_to_rot(q_ctrl)[2, :]
        W_p = fossen.MASS_DRY * fossen.GRAVITY
        B_p = rho * fossen.GRAVITY * (fossen.VOLUME_BASE + g_ctrl_vol)
        g_passive = np.array([
            -(W_p - B_p) * d_ctrl[0],
            -(W_p - B_p) * d_ctrl[1],
            -(W_p - B_p) * d_ctrl[2],
            (fossen.Z_G * W_p - fossen.Z_B * B_p) * d_ctrl[1],
            -(fossen.Z_G * W_p - fossen.Z_B * B_p) * d_ctrl[0],
            0.0,
        ], dtype=np.float64)
        M_rho, M_rho_inv = self._get_mass_and_inv(rho)
        c_fossen = fossen.compute_coriolis(nu, rho=rho)
        d_fossen = -fossen.compute_damping(nu, rho=rho, viscosity=self.viscosity)
        tau_fossen = M_rho @ nu_dot_ref + c_fossen + d_fossen + g_passive

        if self.controller_mode == "pinn" and self.ort_session is not None:
            t_onnx0 = time.perf_counter()
            M_dyn, C_dyn, D_dyn, _ = self.query_onnx_diagnostics(x_clean, self.current_env)
            self.last_onnx_ms = (time.perf_counter() - t_onnx0) * 1000.0
            M_mat = M_dyn[0].astype(np.float64)
            C_mat = C_dyn[0].astype(np.float64)
            D_mat = D_dyn[0].astype(np.float64)
            if (
                np.all(np.isfinite(M_mat))
                and np.all(np.isfinite(C_mat))
                and np.all(np.isfinite(D_mat))
                and np.all(np.linalg.eigvalsh(0.5 * (M_mat + M_mat.T)) > 0.0)
            ):
                # Isolate learned residual vs training-domain diagonal Fossen terms so aft tail weathervane physics is never dropped
                visc_sc = self.viscosity / fossen.REF_VISCOSITY
                rho_sc = rho / fossen.REF_RHO
                d_diag_base = (fossen.D_LIN * visc_sc + fossen.D_QUAD * rho_sc * np.abs(nu)) * nu
                tau_nn_base = M_mat @ nu_dot_ref + (C_mat @ nu) + (D_mat @ nu)
                tau_diag_ref = M_rho @ nu_dot_ref + c_fossen + d_diag_base
                raw_res = tau_nn_base - tau_diag_ref
                bounded_res = np.concatenate([
                    np.clip(raw_res[0:3], -15.0, 15.0),
                    np.clip(raw_res[3:6], -3.0, 3.0),
                ])
                # Smoothly attenuate PINN rotational residual in high-pitch OOD regime (>35 deg / sonar-up)
                pitch_abs = abs(float(eta[4]))
                ood_rot_gate = 0.0 if self.vertical_sonar_mode else float(np.clip(1.0 - (pitch_abs - np.radians(35.0)) / np.radians(20.0), 0.0, 1.0))
                bounded_res[3:6] *= ood_rot_gate
                self._pinn_res_filt = 0.22 * bounded_res + 0.78 * self._pinn_res_filt
                tau_mpc = tau_fossen + self._pinn_res_filt
                self.last_pinn_residual = float(np.linalg.norm(M_rho_inv @ (tau_mpc - tau_fossen)))
            else:
                self.last_pinn_residual = 0.0
                tau_mpc = tau_fossen
        else:
            self.last_onnx_ms = 0.0
            self.last_pinn_residual = 0.0
            self._pinn_res_filt *= 0.8
            tau_mpc = tau_fossen

        tau_des = tau_mpc - self.tau_d_hat
        alloc = fossen.allocate_actuators(
            tau_des,
            nu,
            rho,
            enable_side_fans=self.enable_side_fans,
            actuator_config=self.actuator_config,
        )
        tau_cmd = np.copy(alloc["tau_actual"])
        tau_cmd[0:3] = np.clip(tau_cmd[0:3], -1080.0, 1080.0)
        tau_cmd[3:6] = np.clip(tau_cmd[3:6], -140.0, 140.0)

        self.last_tau_cmd = tau_cmd
        self.last_aft_rpm = alloc["aft_rpm"]
        self.last_side_fan_rpm = alloc["side_fan_rpm"]
        self.last_side_fan_rpms = alloc["side_fan_rpms"]
        self.last_vert_fan_rpms = alloc["vert_fan_rpms"]
        # Realistic waterproof fin-servo slew limit (140 deg/s) prevents sharp sensor-noise steps
        max_fin_delta = np.radians(140.0) * self.dt
        self.last_fins = self.last_fins + np.clip(alloc["fins"] - self.last_fins, -max_fin_delta, max_fin_delta)
        self.last_saturation = alloc["saturation"]
        if self.guidance_mode == "velocity":
            self.envelope_exceeded = bool(alloc["saturation"] >= 0.99 and np.linalg.norm(self.target_vel_body - nu[0:3]) > 0.4)
        else:
            transient_turn = in_transit and dist_xy > 1.2 and abs(self.injected_cx) < 300.0 and np.linalg.norm(self.current_vel_ned[0:2]) < 1.2
            self.envelope_exceeded = bool(alloc["saturation"] >= 0.99 and np.linalg.norm(err_pos) > 1.2 and not transient_turn)
        return self.last_tau_cmd

    def _update_ndo(self, x_clean: np.ndarray, tau_cmd: np.ndarray, rho: float, viscosity: float) -> None:
        """Update nonlinear disturbance observer estimate tau_d_hat = z + L * M * nu."""
        eta = x_clean[0:6]
        nu = x_clean[6:12]
        M_rho, _ = self._get_mass_and_inv(rho)
        c_vec = fossen.compute_coriolis(nu, rho=rho)
        d_vec = fossen.compute_damping(nu, rho=rho, viscosity=viscosity)  # -D(nu)*nu
        g_vec = fossen.compute_restoring_forces(eta, rho, self.current_env[4])

        model_rhs = tau_cmd + self.tau_d_hat - c_vec + d_vec - g_vec
        z_dot = -self.ndo_gain @ model_rhs
        self.ndo_z += z_dot * self.dt
        lm_nu = self.ndo_gain @ (M_rho @ nu)
        raw_clamped = np.clip(self.ndo_z + lm_nu, -150.0, 150.0)
        # Anti-windup back-calculation prevents integral windup behind +-150 N saturation
        self.ndo_z = raw_clamped - lm_nu
        # Smooth 10 Hz wave-crest Nyquist aliasing while tracking sustained currents in ~0.4 s
        self.tau_d_hat = 0.42 * raw_clamped + 0.58 * self.tau_d_hat

    def _plant_derivatives(
        self,
        state: np.ndarray,
        tau_cmd: np.ndarray,
        real_tau_d: np.ndarray,
        rho: float,
        viscosity: float,
        t_eval: float | None = None,
    ) -> np.ndarray:
        """Compute true 6-DOF plant derivatives using ocean currents, waves, and free-surface hydrostatics."""
        eta = state[0:6]
        nu = state[6:12]
        t_cur = self.sim_time_s if t_eval is None else t_eval
        sub_frac = self._waterline_submerged_fraction(float(eta[2]))

        v_wave_ned, tau_wave = fossen.compute_wave_velocity_and_forces(
            eta, t_cur, self.wave_height, self.wave_period, self.wave_dir_deg, rho
        )
        v_wave_ned = v_wave_ned * sub_frac
        tau_wave = tau_wave * sub_frac

        total_fluid_ned = self.current_vel_ned + v_wave_ned
        nu_r = fossen.compute_relative_velocity(eta, nu, total_fluid_ned)

        eta_dot = fossen.compute_kinematics(eta, nu)
        c_forces = fossen.compute_coriolis(nu, nu_r=nu_r, rho=rho)
        d_forces = fossen.compute_damping(nu_r, rho=rho, viscosity=viscosity) * max(sub_frac, 0.08)

        # Partial-submergence surface hydrostatics at free surface (z <= HULL_RADIUS_M)
        if sub_frac < 0.9999:
            W = fossen.MASS_DRY * fossen.GRAVITY
            B = sub_frac * rho * fossen.GRAVITY * (fossen.VOLUME_BASE + self.current_env[4])
            phi, theta = eta[3], eta[4]
            g_forces = np.zeros(6, dtype=np.float64)
            g_forces[0] = (W - B) * np.sin(theta)
            g_forces[1] = -(W - B) * np.cos(theta) * np.sin(phi)
            g_forces[2] = -(W - B) * np.cos(theta) * np.cos(phi)
            g_forces[3] = (fossen.Z_G * W - fossen.Z_B * B) * np.cos(theta) * np.sin(phi)
            g_forces[4] = (fossen.Z_G * W - fossen.Z_B * B) * np.sin(theta)
            d_forces[2] -= 320.0 * (1.0 - sub_frac) * nu[2]
            d_forces[3] -= 14.0 * (1.0 - sub_frac) * nu[3]
            d_forces[4] -= 38.0 * (1.0 - sub_frac) * nu[4]
        else:
            g_forces = fossen.compute_restoring_forces(eta, rho, self.current_env[4])

        # Hydrodynamic actuators lose submerged efficiency when surfacing above waterline
        tau_eff = tau_cmd * max(sub_frac, 0.05) if sub_frac < 0.9999 else tau_cmd
        total_forces = tau_eff + real_tau_d * sub_frac + tau_wave - c_forces + d_forces - g_forces
        _, M_rho_inv = self._get_mass_and_inv(rho)
        nu_dot = M_rho_inv @ total_forces
        return np.concatenate((eta_dot, nu_dot))

    def _pack_telemetry(self) -> bytes:
        """Pack 42 floats (168 bytes): preserves all slots 0..41 with V3.9 flags."""
        clean_state = self.ukf.x
        c_sound = float(self.current_env[3])
        rho = float(self.current_env[2])
        spoof_delay = (2.0 * self.phantom_dist) / c_sound
        spoof_doppler = 2.0 * self.f_0 * ((self.phantom_vel - float(clean_state[6])) / c_sound)
        m_state_id = {"IDLE": 0, "PATH_FOLLOWING": 1, "APPROACH": 2, "CAPTURE": 3, "HOLD": 4, "RECOVERY": 5}.get(self.mission_state, 0)
        flags = float(
            (1 if self.enable_side_fans else 0)
            | (2 if self.envelope_exceeded else 0)
            | (4 if self.weathervaning_active else 0)
            | (8 if self.paused else 0)
            | (16 if self.seabed_contact else 0)
            | (32 if self.surface_contact else 0)
            | (64 if self.inspection_mode else 0)
            | (128 if self.actuator_config == "8fan" else 0)
            | ((m_state_id & 7) << 8)
            | (2048 if self.vertical_sonar_mode else 0)
            | (4096 if self.waypoint_clamped_safe else 0)
        )
        return struct.pack(
            "42f",
            float(self.current_x[0]),
            float(self.current_x[1]),
            float(self.current_x[2]),
            float(self.current_x[3]),
            float(self.current_x[4]),
            float(self.current_x[5]),
            float(self.current_x[6]),
            float(self.current_x[7]),
            float(spoof_delay),
            float(spoof_doppler),
            float(self.last_tau_cmd[0]),
            float(self.last_tau_cmd[1]),
            float(self.last_tau_cmd[2]),
            float(clean_state[0]),
            float(clean_state[1]),
            float(clean_state[2]),
            float(self.tau_d_hat[0]),
            float(self.tau_d_hat[1]),
            float(self.tau_d_hat[2]),
            float(rho),
            float(c_sound),
            float(self.current_x[8]),
            float(self.last_aft_rpm),
            float(self.sim_time_s),
            float(self.last_fins[0]),
            float(self.last_fins[1]),
            float(self.last_fins[2]),
            float(self.last_fins[3]),
            float(self.last_side_fan_rpm),
            float(self.current_env[4]),
            float(self.last_saturation),
            flags,
            float(self.last_side_fan_rpms[0]),
            float(self.last_side_fan_rpms[1]),
            float(self.last_side_fan_rpms[2]),
            float(self.last_side_fan_rpms[3]),
            float(self.last_step_ms),
            float(self.current_x[9]),
            float(self.current_x[10]),
            float(self.current_x[11]),
            float(self.last_onnx_ms),
            float(self.last_pinn_residual),
        )

    def _pack_ext_telemetry(self) -> bytes:
        """Pack 14 floats (56 bytes) on port 5007 with guidance, vertical fans, and seabed boundaries."""
        path_id = 0.0 if self.path_mode == "waypoint" else (1.0 if self.path_mode == "patrol" else 2.0)
        return struct.pack(
            "14f",
            float(self.last_vert_fan_rpms[0]),
            float(self.last_vert_fan_rpms[1]),
            float(self.last_vert_fan_rpms[2]),
            float(self.last_vert_fan_rpms[3]),
            float(np.degrees(self.last_desired_heading_rad)),
            float(self.last_cross_track_m),
            float(np.degrees(self.last_heading_err_rad)),
            float(self.seabed_depth_m),
            path_id,
            float(self.path_wp_idx),
            float(len(self.path_waypoints)),
            float(self.target_state[0]),
            float(self.target_state[1]),
            float(self.target_state[2]),
        )

    def step(self, add_sensor_noise: bool = True) -> bytes:
        """Advance UKF, NDO, DO-MPC, 6-DOF RK4 plant, contact boundaries, and DRFM by dt."""
        t_step_start = time.perf_counter()
        depth_m = max(float(self.current_x[2]), 0.1)
        self.current_env[2] = compute_seawater_density(self.current_env[0], self.current_env[1], depth_m)
        self.current_env[3] = compute_medwin_sound_speed(self.current_env[0], self.current_env[1], depth_m)
        self.viscosity = compute_seawater_viscosity(self.current_env[0], self.current_env[1])
        rho = float(self.current_env[2])
        visc = float(self.viscosity)

        if self.inspection_mode:
            self.current_x[3:12] = 0.0
            self.q_bn = fossen.euler_to_quat(0.0, 0.0, 0.0)
            self.ukf.x = np.copy(self.current_x)
            self.last_tau_cmd[:] = 0.0
            self.last_aft_rpm = 0.0
            self.last_side_fan_rpm = 0.0
            self.last_side_fan_rpms[:] = 0.0
            self.last_vert_fan_rpms[:] = 0.0
            self.last_fins[:] = 0.0
            self.last_saturation = 0.0
            self.envelope_exceeded = False
            self.weathervaning_active = False
            self.seabed_contact = False
            self.surface_contact = False
            self.last_step_ms = (time.perf_counter() - t_step_start) * 1000.0
            return self._pack_telemetry()

        if self.paused:
            self.last_step_ms = (time.perf_counter() - t_step_start) * 1000.0
            return self._pack_telemetry()

        # 1. Sensor measurement & singularity-safe state estimation (SO(3) observer past +-55 deg pitch)
        if add_sensor_noise:
            noise = np.random.normal(0.0, SENSOR_NOISE_STD)
            noisy_measurement = _wrap_angles(self.current_x + noise)
        else:
            noisy_measurement = np.copy(self.current_x)

        high_pitch_quat_mode = bool(
            self.vertical_sonar_mode
            or abs(self.target_state[4]) > np.radians(55.0)
            or abs(self.current_x[4]) > np.radians(55.0)
        )
        if high_pitch_quat_mode:
            # Avoid Euler tan(theta) singularity & 180 deg circular-mean flips when pitch nears +/-90 deg
            self.ukf.x[0:3] = 0.70 * self.ukf.x[0:3] + 0.30 * noisy_measurement[0:3]
            self.ukf.x[3:6] = fossen.quat_to_euler(self.q_bn)
            self.ukf.x[6:12] = 0.72 * self.ukf.x[6:12] + 0.28 * noisy_measurement[6:12]
            self._quat_obs_active = True
        else:
            if self._quat_obs_active:
                self.ukf.x = np.copy(self.current_x)
                self.ukf.P = np.diag([0.05] * 6 + [0.02] * 6)
                self._quat_obs_active = False
            self._predict_ukf_vectorized(rho, visc)
            self.ukf.update(noisy_measurement)
            self.ukf.x = _wrap_angles(self.ukf.x)
        clean_state = np.copy(self.ukf.x)

        # 2. Update NDO using post-step clean_state and previous step's applied tau_cmd
        if self._has_prev_step:
            self._update_ndo(clean_state, self.last_tau_cmd, self._prev_rho, self._prev_viscosity)

        # 3. DO-MPC control command + physical actuator allocation
        tau_cmd = self.compute_do_mpc(clean_state, rho)

        # 4. 6-DOF Quaternion-Euler RK4 plant step (gimbal-lock free even at +90 deg sonar-up)
        real_tau_d = np.array([self.injected_cx, self.injected_cy, 0.0, 0.0, 0.0, 0.0], dtype=np.float64)
        dt = self.dt
        t0 = self.sim_time_s
        p0 = np.copy(self.current_x[0:3])
        if not (self.vertical_sonar_mode or abs(self.target_state[4]) > np.radians(55.0) or abs(self.current_x[4]) > np.radians(55.0)):
            self.q_bn = fossen.euler_to_quat(float(self.current_x[3]), float(self.current_x[4]), float(self.current_x[5]))
        q0 = np.copy(self.q_bn)
        n0 = np.copy(self.current_x[6:12])

        kp1, kq1, kn1 = self._plant_derivatives_quat(p0, q0, n0, tau_cmd, real_tau_d, rho, visc, t0)
        kp2, kq2, kn2 = self._plant_derivatives_quat(p0 + 0.5 * dt * kp1, q0 + 0.5 * dt * kq1, n0 + 0.5 * dt * kn1, tau_cmd, real_tau_d, rho, visc, t0 + 0.5 * dt)
        kp3, kq3, kn3 = self._plant_derivatives_quat(p0 + 0.5 * dt * kp2, q0 + 0.5 * dt * kq2, n0 + 0.5 * dt * kn2, tau_cmd, real_tau_d, rho, visc, t0 + 0.5 * dt)
        kp4, kq4, kn4 = self._plant_derivatives_quat(p0 + dt * kp3, q0 + dt * kq3, n0 + dt * kn3, tau_cmd, real_tau_d, rho, visc, t0 + dt)

        self.current_x[0:3] = p0 + (dt / 6.0) * (kp1 + 2.0 * kp2 + 2.0 * kp3 + kp4)
        q_next = q0 + (dt / 6.0) * (kq1 + 2.0 * kq2 + 2.0 * kq3 + kq4)
        self.q_bn = q_next / max(float(np.linalg.norm(q_next)), 1e-12)
        self.current_x[3:6] = fossen.quat_to_euler(self.q_bn)
        self.current_x[6:12] = n0 + (dt / 6.0) * (kn1 + 2.0 * kn2 + 2.0 * kn3 + kn4)

        # 5. Terrain-aware solid seabed normal reaction + sliding friction + free-surface flag
        local_seabed = self.evaluate_seabed_depth(float(self.current_x[0]), float(self.current_x[1]))
        z_contact = max(local_seabed - SEABED_CLEARANCE_M, 0.5)
        if self.current_x[2] >= z_contact:
            self.seabed_contact = True
            self.current_x[2] = z_contact
            R_bn = fossen.quat_to_rot(self.q_bn)
            v_ned = R_bn @ self.current_x[6:9]
            if v_ned[2] > 0.0:
                v_ned[2] = 0.0
            v_ned[0] *= 0.65
            v_ned[1] *= 0.65
            self.current_x[6:9] = R_bn.T @ v_ned
            self.current_x[3] *= 0.90
            self.current_x[4] *= 0.90
            self.current_x[9] *= 0.75
            self.current_x[10] *= 0.75
            self.q_bn = fossen.euler_to_quat(float(self.current_x[3]), float(self.current_x[4]), float(self.current_x[5]))
        else:
            self.seabed_contact = False

        self.surface_contact = bool(self.current_x[2] <= HULL_RADIUS_M + 0.03)
        self.ukf.x[2] = float(np.clip(self.ukf.x[2], -2.0, z_contact))

        self.sim_time_s += dt
        self._has_prev_step = True
        self._prev_rho = rho
        self._prev_viscosity = visc

        self.last_step_ms = (time.perf_counter() - t_step_start) * 1000.0
        return self._pack_telemetry()


def drain_latest_ui_packets(sock: socket.socket, backend: AUVSimulationBackend) -> int:
    """Drain queued UDP JSON packets, preserve discrete events (reset, init_z), and apply latest values."""
    latest_payload = None
    reset_seen = False
    init_z_seen = None
    count = 0
    while True:
        try:
            data, _ = sock.recvfrom(4096)
            parsed = json.loads(data.decode("utf-8"))
            if isinstance(parsed, dict):
                if parsed.get("reset_sim"):
                    reset_seen = True
                if "init_z" in parsed:
                    init_z_seen = parsed["init_z"]
                latest_payload = parsed
                count += 1
        except (BlockingIOError, ConnectionResetError):
            break
        except (UnicodeDecodeError, json.JSONDecodeError):
            continue

    if latest_payload is not None:
        if reset_seen or init_z_seen is not None:
            latest_payload = dict(latest_payload)
            if reset_seen:
                latest_payload["reset_sim"] = True
            if init_z_seen is not None and "init_z" not in latest_payload:
                latest_payload["init_z"] = init_z_seen
        backend.apply_ui_payload(latest_payload)
    return count


def main() -> None:
    parser = argparse.ArgumentParser(description="SOTA AUV DO-MPC Cyber-Physical UDP Backend")
    parser.add_argument("--controller", choices=["fossen", "pinn"], default="fossen")
    args = parser.parse_args()

    sock = socket.socket(socket.AF_INET, socket.SOCK_DGRAM)
    sock.bind((UDP_IP, UDP_PORT_RECEIVE))
    sock.setblocking(False)

    backend = AUVSimulationBackend(dt=0.05, controller_mode=args.controller)
    print(
        f"SOTA DO-MPC Backend active (controller={args.controller}, dt={backend.dt}s). "
        f"Listening on UDP {UDP_PORT_RECEIVE}, sending to {UDP_PORT_SEND}..."
    )

    next_tick = time.perf_counter()
    try:
        while True:
            drain_latest_ui_packets(sock, backend)
            packet = backend.step(add_sensor_noise=True)
            ext_packet = backend._pack_ext_telemetry()
            try:
                sock.sendto(packet, (UDP_IP, UDP_PORT_SEND))
                sock.sendto(ext_packet, (UDP_IP, UDP_PORT_SEND_EXT))
            except ConnectionResetError:
                pass

            next_tick += backend.dt
            sleep_time = next_tick - time.perf_counter()
            if sleep_time > 0:
                time.sleep(sleep_time)
            else:
                next_tick = time.perf_counter()
    except KeyboardInterrupt:
        print("\nBackend Terminated.")
    finally:
        sock.close()


if __name__ == "__main__":
    main()
