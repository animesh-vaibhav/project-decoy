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
        self.ndo_gain = np.diag([1.8, 1.8, 1.8, 1.5, 1.5, 1.5])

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
        self.guidance_mode = "position"  # "position", "velocity", "attitude", or "manual"
        self.target_vel_body = np.zeros(3, dtype=np.float64)
        self.manual_axes = np.zeros(6, dtype=np.float64)  # normalized [-1..1]: surge,sway,heave,roll,pitch,yaw
        self._depth_err_int = 0.0
        self.ndo_z = np.zeros(6, dtype=np.float64)
        self.tau_d_hat = np.zeros(6, dtype=np.float64)
        self.last_tau_cmd = np.zeros(6, dtype=np.float64)
        self.last_aft_rpm = 0.0
        self.last_side_fan_rpm = 0.0
        self.last_side_fan_rpms = np.zeros(4, dtype=np.float64)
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
        self.ukf.Q = np.diag([2e-4] * 3 + [5e-5] * 3 + [2e-3] * 6) ** 2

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
        t_th = np.tan(theta)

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
        psi_dot = (s_ph / c_th) * q + (c_ph / c_th) * r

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

    def apply_ui_payload(self, payload: dict) -> None:
        """Apply a UI JSON command packet from Unity."""
        if payload.get("reset_sim"):
            self.reset()
        if "init_z" in payload:
            z_init = float(np.clip(payload["init_z"], 1.5, 120.0))
            self.current_x[2] = z_init
            self.ukf.x[2] = z_init
            self.target_state[2] = z_init

        mode = payload.get("controller_mode")
        if mode in ("fossen", "pinn"):
            if mode == "pinn" and self.ort_session is None:
                pass
            else:
                self.controller_mode = mode

        self.target_state[0] = float(payload.get("target_x", self.target_state[0]))
        self.target_state[1] = float(payload.get("target_y", self.target_state[1]))
        self.target_state[2] = float(payload.get("target_z", self.target_state[2]))

        g_mode = payload.get("guidance_mode")
        if g_mode in ("position", "velocity", "attitude", "manual"):
            self.guidance_mode = g_mode
        if "target_vx" in payload or "target_vy" in payload or "target_vz" in payload:
            self.target_vel_body[0] = float(np.clip(payload.get("target_vx", self.target_vel_body[0]), -2.8, 2.8))
            self.target_vel_body[1] = float(np.clip(payload.get("target_vy", self.target_vel_body[1]), -1.5, 1.5))
            self.target_vel_body[2] = float(np.clip(payload.get("target_vz", self.target_vel_body[2]), -1.2, 1.2))
        if "target_roll_deg" in payload:
            self.target_state[3] = float(np.radians(np.clip(payload["target_roll_deg"], -45.0, 45.0)))
        if "target_pitch_deg" in payload:
            self.target_state[4] = float(np.radians(np.clip(payload["target_pitch_deg"], -45.0, 45.0)))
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
        Compute cascaded guidance + DO-MPC generalized command, then map onto
        physical actuators (main prop, tunnel thruster, 4 side duct fans, X-stern fins, VBS).
        """
        eta = x_clean[0:6]
        nu = x_clean[6:12]

        c_ps, s_ps = np.cos(eta[5]), np.sin(eta[5])
        err_pos = self.target_state[0:3] - eta[0:3]
        dist_xy = float(np.hypot(err_pos[0], err_pos[1]))

        if self.guidance_mode == "velocity":
            self._depth_err_int = float(np.clip(self._depth_err_int * 0.95, -25.0, 25.0))
            vbs_target = float(np.clip(-0.0015 * self.target_vel_body[2], -fossen.VBS_MAX_DELTA_VOL, fossen.VBS_MAX_DELTA_VOL))
            self.weathervaning_active = False
            att_err = np.array([self.target_state[3] - eta[3], self.target_state[4] - eta[4], 0.0], dtype=np.float64)
            att_err = (att_err + np.pi) % (2.0 * np.pi) - np.pi
            nu_dot_ref = np.zeros(6, dtype=np.float64)
            nu_dot_ref[0:3] = np.array([2.2, 2.0, 2.4]) * (self.target_vel_body - nu[0:3])
            nu_dot_ref[3:6] = np.array([1.5, 1.5, 0.0]) * att_err - np.array([2.5, 3.0, 2.5]) * nu[3:6]
        elif self.guidance_mode == "attitude":
            # Hold XYZ softly around target waypoint while tracking user Roll/Pitch/Yaw setpoints
            self._depth_err_int = float(np.clip(self._depth_err_int + err_pos[2] * self.dt, -25.0, 25.0))
            vbs_target = float(
                np.clip(-0.0020 * err_pos[2] - 0.0002 * self._depth_err_int, -fossen.VBS_MAX_DELTA_VOL, fossen.VBS_MAX_DELTA_VOL)
            )
            self.weathervaning_active = False
            err_eta = self.target_state[0:6] - eta
            err_eta[3:6] = (err_eta[3:6] + np.pi) % (2.0 * np.pi) - np.pi
            err_body = np.copy(err_eta)
            err_body[0] = c_ps * err_eta[0] + s_ps * err_eta[1]
            err_body[1] = -s_ps * err_eta[0] + c_ps * err_eta[1]
            pos_smooth = np.tanh(err_body) * np.minimum(np.abs(err_body), 2.0)
            pos_smooth[3:6] = np.tanh(err_body[3:6] * 2.0)  # Linear near 0 deg (zero quadratic deadband)
            att_gains = np.array([1.0, 1.0, 1.2, 3.2, 3.2, 3.6], dtype=np.float64)
            nu_dot_ref = att_gains * pos_smooth - self.Kd @ nu
        elif self.guidance_mode == "manual":
            # Direct 6-axis pilot control routed through allocator with fly-by-wire SAS (Munk-moment + attitude trim)
            self._depth_err_int = 0.0
            vbs_target = float(np.clip(-0.0025 * self.manual_axes[2], -fossen.VBS_MAX_DELTA_VOL, fossen.VBS_MAX_DELTA_VOL))
            self.weathervaning_active = False
            manual_scales = np.array([450.0, 160.0, 60.0, 18.0, 24.0, 38.0], dtype=np.float64)
            # Counteract rotational Munk destabilization + level roll/pitch when sticks are centered
            c_rot_stab = fossen.compute_coriolis(nu, rho=rho)[3:6]
            sway_sas = -45.0 * nu[1] if abs(self.manual_axes[1]) < 0.05 else -12.0 * nu[1]
            roll_trim = -30.0 * eta[3] if abs(self.manual_axes[3]) < 0.05 else 0.0
            pitch_trim = -42.0 * eta[4] if abs(self.manual_axes[4]) < 0.05 else 0.0
            yaw_sas = -30.0 * nu[5] if abs(self.manual_axes[5]) < 0.05 else -8.0 * nu[5]
            tau_manual = manual_scales * self.manual_axes - np.array([15.0, 0.0, 20.0, 6.0, 12.0, 0.0]) * nu
            tau_manual[1] += sway_sas
            tau_manual[3] += roll_trim
            tau_manual[4] += pitch_trim
            tau_manual[5] += yaw_sas
            tau_manual[3:6] += c_rot_stab
            # Compensate net heave buoyancy bias (g_passive[0:3]) while preserving natural metacentric Roll/Pitch stability
            g_passive = fossen.compute_restoring_forces(eta, rho, 0.0)
            g_passive[3:6] = 0.0
            vbs_delta = float(np.clip(vbs_target - self.current_env[4], -fossen.VBS_PUMP_RATE * self.dt, fossen.VBS_PUMP_RATE * self.dt))
            self.current_env[4] += vbs_delta
            alloc = fossen.allocate_actuators(tau_manual + g_passive, nu, rho, enable_side_fans=self.enable_side_fans)
            tau_cmd = np.copy(alloc["tau_actual"])
            tau_cmd[0:3] = np.clip(tau_cmd[0:3], -800.0, 800.0)
            tau_cmd[3:6] = np.clip(tau_cmd[3:6], -45.0, 45.0)
            self.last_tau_cmd = tau_cmd
            self.last_aft_rpm = alloc["aft_rpm"]
            self.last_side_fan_rpm = alloc["side_fan_rpm"]
            self.last_side_fan_rpms = alloc["side_fan_rpms"]
            self.last_fins = alloc["fins"]
            self.last_saturation = alloc["saturation"]
            self.last_onnx_ms = 0.0
            self.last_pinn_residual = 0.0
            self.envelope_exceeded = bool(alloc["saturation"] >= 0.99)
            return self.last_tau_cmd
        else:
            # Outer guidance: update VBS target with integral trim for zero steady-state depth error
            self._depth_err_int = float(np.clip(self._depth_err_int + err_pos[2] * self.dt, -25.0, 25.0))
            vbs_target = float(
                np.clip(-0.0020 * err_pos[2] - 0.0002 * self._depth_err_int, -fossen.VBS_MAX_DELTA_VOL, fossen.VBS_MAX_DELTA_VOL)
            )
            tau_d_ned_x = c_ps * self.tau_d_hat[0] - s_ps * self.tau_d_hat[1]
            tau_d_ned_y = s_ps * self.tau_d_hat[0] + c_ps * self.tau_d_hat[1]
            lat_cap = 160.0 if self.enable_side_fans else 55.0

            guided_target = np.copy(self.target_state)
            if abs(self.tau_d_hat[1]) > 0.85 * lat_cap or (dist_xy > 2.5 and abs(self.tau_d_hat[1]) > 0.4 * lat_cap):
                req_x = err_pos[0] * 18.0 - tau_d_ned_x
                req_y = err_pos[1] * 18.0 - tau_d_ned_y
                if np.hypot(req_x, req_y) > 1.0:
                    guided_target[5] = float(np.arctan2(req_y, req_x))
                    self.weathervaning_active = True
            else:
                self.weathervaning_active = False

            err_eta = guided_target[0:6] - eta
            err_eta[3:6] = (err_eta[3:6] + np.pi) % (2.0 * np.pi) - np.pi
            err_body = np.copy(err_eta)
            err_body[0] = c_ps * err_eta[0] + s_ps * err_eta[1]
            err_body[1] = -s_ps * err_eta[0] + c_ps * err_eta[1]
            pos_smooth = np.tanh(err_body) * np.minimum(np.abs(err_body), 2.0)
            nu_dot_ref = self.Kp @ pos_smooth - self.Kd @ nu

        vbs_delta = float(np.clip(vbs_target - self.current_env[4], -fossen.VBS_PUMP_RATE * self.dt, fossen.VBS_PUMP_RATE * self.dt))
        self.current_env[4] += vbs_delta

        # Cancel only passive hull weight-buoyancy offset (vbs=0) so active VBS assists vertical recovery
        g_passive = fossen.compute_restoring_forces(eta, rho, 0.0)
        M_rho, M_rho_inv = self._get_mass_and_inv(rho)
        c_fossen = fossen.compute_coriolis(nu, rho=rho)
        d_fossen = -fossen.compute_damping(nu, rho=rho, viscosity=self.viscosity)
        tau_fossen = M_rho @ nu_dot_ref + c_fossen + d_fossen + g_passive

        if self.controller_mode == "pinn" and self.ort_session is not None:
            t_onnx0 = time.perf_counter()
            M_dyn, C_dyn, D_dyn, _ = self.query_onnx_diagnostics(x_clean, self.current_env)
            self.last_onnx_ms = (time.perf_counter() - t_onnx0) * 1000.0
            M_mat = M_dyn[0].astype(np.float64)
            c_vec = C_dyn[0].astype(np.float64) @ nu
            d_vec = D_dyn[0].astype(np.float64) @ nu
            tau_mpc = M_mat @ nu_dot_ref + c_vec + d_vec + g_passive
            self.last_pinn_residual = float(np.linalg.norm(M_rho_inv @ (tau_mpc - tau_fossen)))
        else:
            self.last_onnx_ms = 0.0
            self.last_pinn_residual = 0.0
            tau_mpc = tau_fossen

        tau_des = tau_mpc - self.tau_d_hat
        alloc = fossen.allocate_actuators(tau_des, nu, rho, enable_side_fans=self.enable_side_fans)
        tau_cmd = np.copy(alloc["tau_actual"])
        tau_cmd[0:3] = np.clip(tau_cmd[0:3], -800.0, 800.0)
        tau_cmd[3:6] = np.clip(tau_cmd[3:6], -45.0, 45.0)

        self.last_tau_cmd = tau_cmd
        self.last_aft_rpm = alloc["aft_rpm"]
        self.last_side_fan_rpm = alloc["side_fan_rpm"]
        self.last_side_fan_rpms = alloc["side_fan_rpms"]
        self.last_fins = alloc["fins"]
        self.last_saturation = alloc["saturation"]
        if self.guidance_mode == "velocity":
            self.envelope_exceeded = bool(alloc["saturation"] >= 0.99 and np.linalg.norm(self.target_vel_body - nu[0:3]) > 0.4)
        else:
            self.envelope_exceeded = bool(alloc["saturation"] >= 0.99 and np.linalg.norm(err_pos) > 1.2)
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
        self.tau_d_hat = np.clip(self.ndo_z + self.ndo_gain @ (M_rho @ nu), -150.0, 150.0)

    def _plant_derivatives(
        self,
        state: np.ndarray,
        tau_cmd: np.ndarray,
        real_tau_d: np.ndarray,
        rho: float,
        viscosity: float,
        t_eval: float | None = None,
    ) -> np.ndarray:
        """Compute true 6-DOF plant derivatives using ocean currents + Airy surface waves."""
        eta = state[0:6]
        nu = state[6:12]
        t_cur = self.sim_time_s if t_eval is None else t_eval
        v_wave_ned, tau_wave = fossen.compute_wave_velocity_and_forces(
            eta, t_cur, self.wave_height, self.wave_period, self.wave_dir_deg, rho
        )
        total_fluid_ned = self.current_vel_ned + v_wave_ned
        nu_r = fossen.compute_relative_velocity(eta, nu, total_fluid_ned)

        eta_dot = fossen.compute_kinematics(eta, nu)
        c_forces = fossen.compute_coriolis(nu, nu_r=nu_r, rho=rho)
        d_forces = fossen.compute_damping(nu_r, rho=rho, viscosity=viscosity)
        g_forces = fossen.compute_restoring_forces(eta, rho, self.current_env[4])
        total_forces = tau_cmd + real_tau_d + tau_wave - c_forces + d_forces - g_forces
        _, M_rho_inv = self._get_mass_and_inv(rho)
        nu_dot = M_rho_inv @ total_forces
        return np.concatenate((eta_dot, nu_dot))

    def _pack_telemetry(self) -> bytes:
        """Pack 37 floats (148 bytes): first 32 floats preserve offsets 0..124."""
        clean_state = self.ukf.x
        c_sound = float(self.current_env[3])
        rho = float(self.current_env[2])
        spoof_delay = (2.0 * self.phantom_dist) / c_sound
        spoof_doppler = 2.0 * self.f_0 * ((self.phantom_vel - float(clean_state[6])) / c_sound)
        flags = float(
            (1 if self.enable_side_fans else 0)
            | (2 if self.envelope_exceeded else 0)
            | (4 if self.weathervaning_active else 0)
            | (8 if self.paused else 0)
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

    def step(self, add_sensor_noise: bool = True) -> bytes:
        """Advance UKF, NDO, DO-MPC, 6-DOF RK4 plant, and DRFM by dt and pack 148-byte telemetry."""
        t_step_start = time.perf_counter()
        depth_m = max(float(self.current_x[2]), 0.1)
        self.current_env[2] = compute_seawater_density(self.current_env[0], self.current_env[1], depth_m)
        self.current_env[3] = compute_medwin_sound_speed(self.current_env[0], self.current_env[1], depth_m)
        self.viscosity = compute_seawater_viscosity(self.current_env[0], self.current_env[1])
        rho = float(self.current_env[2])
        visc = float(self.viscosity)

        if self.paused:
            self.last_step_ms = (time.perf_counter() - t_step_start) * 1000.0
            return self._pack_telemetry()

        # 1. Sensor measurement & vectorized dynamic UKF state estimation
        if add_sensor_noise:
            noise = np.random.normal(0.0, SENSOR_NOISE_STD)
            noisy_measurement = _wrap_angles(self.current_x + noise)
        else:
            noisy_measurement = np.copy(self.current_x)
        self._predict_ukf_vectorized(rho, visc)
        self.ukf.update(noisy_measurement)
        self.ukf.x = _wrap_angles(self.ukf.x)
        clean_state = np.copy(self.ukf.x)

        # 2. Update NDO using post-step clean_state and previous step's applied tau_cmd
        if self._has_prev_step:
            self._update_ndo(clean_state, self.last_tau_cmd, self._prev_rho, self._prev_viscosity)

        # 3. DO-MPC control command + physical actuator allocation
        tau_cmd = self.compute_do_mpc(clean_state, rho)

        # 4. 6-DOF RK4 plant step with fluid currents, surface waves, and explicit external disturbances
        real_tau_d = np.array([self.injected_cx, self.injected_cy, 0.0, 0.0, 0.0, 0.0], dtype=np.float64)
        dt = self.dt
        t0 = self.sim_time_s
        k1 = self._plant_derivatives(self.current_x, tau_cmd, real_tau_d, rho, visc, t0)
        k2 = self._plant_derivatives(self.current_x + 0.5 * dt * k1, tau_cmd, real_tau_d, rho, visc, t0 + 0.5 * dt)
        k3 = self._plant_derivatives(self.current_x + 0.5 * dt * k2, tau_cmd, real_tau_d, rho, visc, t0 + 0.5 * dt)
        k4 = self._plant_derivatives(self.current_x + dt * k3, tau_cmd, real_tau_d, rho, visc, t0 + dt)
        self.current_x = self.current_x + (dt / 6.0) * (k1 + 2.0 * k2 + 2.0 * k3 + k4)
        self.current_x[3] = (self.current_x[3] + np.pi) % (2.0 * np.pi) - np.pi
        self.current_x[4] = np.clip(self.current_x[4], -np.radians(85.0), np.radians(85.0))
        self.current_x[5] = (self.current_x[5] + np.pi) % (2.0 * np.pi) - np.pi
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
            try:
                sock.sendto(packet, (UDP_IP, UDP_PORT_SEND))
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
