"""Closed-loop 20 Hz AUV digital-twin orchestrator combining physics, estimation,
navigation, control, ML inference, and UDP telemetry packing.
"""

from __future__ import annotations

import time

import numpy as np

from ..communication.udp_bridge import pack_extended_telemetry, pack_primary_telemetry
from ..configuration.parameters import (
    COASTAL_ROCKS,
    DEEP_ROCKS,
    DEFAULT_ONNX_PATH,
    GRAVITY,
    HULL_RADIUS_M,
    MAP_BOUND_XY,
    MASS_DRY,
    NORMAL_ROCKS,
    SEABED_CLEARANCE_M,
    VOLUME_BASE,
    Z_B,
    Z_G,
)
from ..control.do_mpc_controller import compute_do_mpc_command
from ..estimation.disturbance_observer import NonlinearDisturbanceObserver
from ..estimation.ukf_observer import UKFStateEstimator, nominal_derivatives_batch
from ..ml_inference.pinn_onnx_runtime import PinnOnnxRuntime
from ..navigation.guidance_planner import (
    evaluate_seabed_depth as nav_evaluate_seabed_depth,
    generate_path_waypoints,
    get_active_obstacles as nav_get_active_obstacles,
    get_safe_depth_bounds as nav_get_safe_depth_bounds,
    plan_path_sequence,
    plan_safe_waypoint as nav_plan_safe_waypoint,
)
from ..physics.fossen_dynamics import (
    compute_coriolis,
    compute_damping,
    compute_kinematics,
    compute_relative_velocity,
    compute_restoring_forces,
    compute_wave_velocity_and_forces,
    get_mass_matrix,
    waterline_submerged_fraction,
)
from ..physics.math_utils import (
    compute_medwin_sound_speed,
    compute_seawater_density,
    compute_seawater_viscosity,
    euler_to_quat,
    quat_mul,
    quat_to_euler,
    quat_to_rot,
)
from ..sensors.acoustic_drfm import sample_sensor_measurement


class AUVSimulationBackend:
    """Real-time 6-DOF Fossen/PINN DO-MPC + NDO + dynamic UKF + DRFM simulation backend."""

    MAP_BOUND_XY = MAP_BOUND_XY
    COASTAL_ROCKS = COASTAL_ROCKS
    NORMAL_ROCKS = NORMAL_ROCKS
    DEEP_ROCKS = DEEP_ROCKS

    def __init__(
        self,
        dt: float = 0.05,
        onnx_path: str = DEFAULT_ONNX_PATH,
        enable_onnx_diag: bool = True,
        controller_mode: str = "fossen",
        enable_side_fans: bool = True,
    ) -> None:
        if controller_mode not in ("fossen", "pinn"):
            raise ValueError(f"Unsupported controller_mode: {controller_mode}")

        self.dt = float(dt)
        self.controller_mode = controller_mode
        self.enable_side_fans = bool(enable_side_fans)

        self._pinn_runtime = PinnOnnxRuntime(
            onnx_path=onnx_path,
            enabled=bool(enable_onnx_diag or controller_mode == "pinn"),
        )
        self.ort_session = self._pinn_runtime.session

        # DO-MPC nominal gain matrices (preserved for inspection compatibility)
        self.Kp = np.diag([1.0, 1.0, 1.2, 1.5, 1.5, 1.5])
        self.Kd = np.diag([3.0, 3.0, 4.0, 2.5, 3.0, 3.0])

        self._ndo = NonlinearDisturbanceObserver(dt=self.dt)
        self._cached_rho: float | None = None
        self._cached_M_rho: np.ndarray | None = None
        self._cached_M_rho_inv: np.ndarray | None = None

        self.reset()

    @property
    def ndo_gain(self) -> np.ndarray:
        return self._ndo.gain

    @ndo_gain.setter
    def ndo_gain(self, value: np.ndarray) -> None:
        self._ndo.gain = value

    @property
    def ndo_z(self) -> np.ndarray:
        return self._ndo.z

    @ndo_z.setter
    def ndo_z(self, value: np.ndarray) -> None:
        self._ndo.z = value

    @property
    def tau_d_hat(self) -> np.ndarray:
        return self._ndo.tau_d_hat

    @tau_d_hat.setter
    def tau_d_hat(self, value: np.ndarray) -> None:
        self._ndo.tau_d_hat = value

    def _get_mass_and_inv(self, rho: float) -> tuple[np.ndarray, np.ndarray]:
        """Return cached M(rho) and M(rho)^-1 to avoid repeated 6x6 inversions."""
        if self._cached_rho != rho or self._cached_M_rho is None:
            self._cached_rho = rho
            self._cached_M_rho = get_mass_matrix(rho)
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
        """Quaternion 6-DOF plant derivatives (gimbal-lock-free through +/-90 deg pitch)."""
        qn = quat / max(float(np.linalg.norm(quat)), 1e-12)
        R_bn = quat_to_rot(qn)
        euler = quat_to_euler(qn)
        eta_tmp = np.array([pos[0], pos[1], pos[2], euler[0], euler[1], euler[2]], dtype=np.float64)
        sub_frac = self._waterline_submerged_fraction(float(pos[2]))

        v_wave_ned, tau_wave = compute_wave_velocity_and_forces(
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
        quat_dot = 0.5 * quat_mul(qn, omega_quat)

        c_forces = compute_coriolis(nu, nu_r=nu_r, rho=rho)
        d_forces = compute_damping(nu_r, rho=rho, viscosity=viscosity) * max(sub_frac, 0.08)

        d_down = R_bn[2, :]  # Earth +Z Down unit vector expressed in body frame
        W = MASS_DRY * GRAVITY
        B = sub_frac * rho * GRAVITY * (VOLUME_BASE + self.current_env[4])
        g_forces = np.array([
            -(W - B) * d_down[0],
            -(W - B) * d_down[1],
            -(W - B) * d_down[2],
            (Z_G * W - Z_B * B) * d_down[1],
            -(Z_G * W - Z_B * B) * d_down[0],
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
        """Reset vehicle state, environment defaults, observers, and controller memory."""
        self.sim_time_s = 0.0
        self.f_0 = 25000.0
        self.phantom_dist = 1500.0
        self.phantom_vel = 5.0

        # 12-DOF NED State: [x, y, z, phi, theta, psi, u, v, w, p, q, r]
        self.current_x = np.zeros(12, dtype=np.float64)
        self.current_x[2] = 50.0

        # [temperature (C), salinity (PSU), density (kg/m^3), sound_speed (m/s), vbs_vol (m^3)]
        self.current_env = np.array([15.0, 35.0, 1025.0, 1500.0, 0.0], dtype=np.float64)
        self.viscosity = compute_seawater_viscosity(15.0, 35.0)

        self.target_state = np.zeros(12, dtype=np.float64)
        self.target_state[2] = 50.0
        self.current_vel_ned = np.zeros(3, dtype=np.float64)

        self.wave_height = 0.6
        self.wave_period = 6.5
        self.wave_dir_deg = 45.0
        self.injected_cx = 0.0
        self.injected_cy = 0.0

        self.paused = False
        self.inspection_mode = False
        self.seabed_depth_m = 75.0
        self.seabed_contact = False
        self.surface_contact = False
        self.actuator_config = "8fan"
        self.guidance_mode = "position"
        self.mission_state = "IDLE"
        self.waypoint_clamped_safe = False
        self.vertical_sonar_mode = False
        self._vertical_blend_pitch = 0.0
        self.q_bn = euler_to_quat(0.0, 0.0, 0.0)
        self._quat_obs_active = False
        self.terrain_mode = "flat"
        self.terrain_slope_n = 0.0
        self.terrain_slope_e = 0.0
        self._hold_latched = False
        self._capture_dwell_s = 0.0
        self.path_mode = "waypoint"
        self.path_waypoints: list[list[float]] = []
        self.path_wp_idx = 0
        self.path_completed = False
        self._path_anchor_xy = np.zeros(2, dtype=np.float64)
        self._last_ui_seabed_m = self.seabed_depth_m
        self._last_ui_terrain_mode = self.terrain_mode
        self._last_ui_path_z = 50.0
        self.target_vel_body = np.zeros(3, dtype=np.float64)
        self._vel_sp_ramped = np.zeros(2, dtype=np.float64)
        self.manual_axes = np.zeros(6, dtype=np.float64)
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
        self._pinn_runtime.reset()
        self.last_desired_heading_rad = 0.0
        self.last_cross_track_m = 0.0
        self.last_heading_err_rad = 0.0
        self._ndo.reset()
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

        self._ukf_estimator = UKFStateEstimator(self.dt, self.current_x, self._ukf_fx)
        self.ukf = self._ukf_estimator.ukf

    def _ukf_fx(self, state: np.ndarray, dt: float) -> np.ndarray:
        """Scalar fallback for single-state sigma propagation."""
        rho = float(self.current_env[2])
        visc = float(self.viscosity)
        _, M_rho_inv = self._get_mass_and_inv(rho)
        s2 = state.reshape(1, 12)
        k1 = nominal_derivatives_batch(
            s2, self.last_tau_cmd, self.tau_d_hat, rho, visc, float(self.current_env[4]), M_rho_inv
        )[0]
        mid = state + 0.5 * dt * k1
        mid[4] = np.clip(mid[4], -np.radians(85.0), np.radians(85.0))
        k2 = nominal_derivatives_batch(
            mid.reshape(1, 12), self.last_tau_cmd, self.tau_d_hat, rho, visc, float(self.current_env[4]), M_rho_inv
        )[0]
        nxt = state + dt * k2
        nxt[4] = np.clip(nxt[4], -np.radians(85.0), np.radians(85.0))
        nxt[5] = (nxt[5] + np.pi) % (2.0 * np.pi) - np.pi
        return nxt

    def query_onnx_diagnostics(self, x_clean: np.ndarray, env_data: np.ndarray, control_u: np.ndarray | None = None):
        """Query loaded ONNX PINN model with physical inputs."""
        return self._pinn_runtime.query(x_clean, env_data, self.last_tau_cmd, control_u=control_u)

    @staticmethod
    def _waterline_submerged_fraction(z_m: float) -> float:
        return waterline_submerged_fraction(z_m)

    def _get_active_obstacles(self, z_m: float) -> tuple[tuple[float, float, float], ...]:
        return nav_get_active_obstacles(self.seabed_depth_m, z_m)

    @classmethod
    def _generate_path_waypoints(cls, path_mode: str, anchor_x: float, anchor_y: float, depth_z: float) -> list[list[float]]:
        return generate_path_waypoints(path_mode, anchor_x, anchor_y, depth_z)

    def _plan_path_sequence(self, raw_wps: list[list[float]], start_xy: tuple[float, float] | None = None) -> list[list[float]]:
        routed, clamped = plan_path_sequence(
            raw_wps,
            self.path_mode,
            self.seabed_depth_m,
            self.terrain_mode,
            self.terrain_slope_n,
            self.terrain_slope_e,
            start_xy=start_xy,
        )
        if clamped:
            self.waypoint_clamped_safe = True
        return routed

    def evaluate_seabed_depth(self, n: float, e: float) -> float:
        return nav_evaluate_seabed_depth(
            n, e, self.seabed_depth_m, self.terrain_mode, self.terrain_slope_n, self.terrain_slope_e
        )

    def get_safe_depth_bounds(self, n: float, e: float, enforce_surface_margin: bool = False) -> tuple[float, float]:
        return nav_get_safe_depth_bounds(
            n,
            e,
            self.seabed_depth_m,
            self.terrain_mode,
            self.terrain_slope_n,
            self.terrain_slope_e,
            enforce_surface_margin=enforce_surface_margin,
        )

    def plan_safe_waypoint(self, n: float, e: float, z: float, is_path_mode: bool = False) -> list[float]:
        wp, clamped = nav_plan_safe_waypoint(
            n,
            e,
            z,
            self.seabed_depth_m,
            self.terrain_mode,
            self.terrain_slope_n,
            self.terrain_slope_e,
            is_path_mode=is_path_mode,
        )
        if clamped:
            self.waypoint_clamped_safe = True
        return wp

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
        if mode in ("fossen", "pinn") and not (mode == "pinn" and self.ort_session is None):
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
                self.target_state[0:3] = self.plan_safe_waypoint(raw_tx, raw_ty, raw_tz, is_path_mode=False)
            else:
                self.target_state[0:3] = [raw_tx, raw_ty, raw_tz]

        if mode_switched or (active_p_mode in ("patrol", "survey") and (seabed_changed or terrain_changed or path_z_changed)):
            self.path_mode = active_p_mode
            if active_p_mode == "waypoint":
                self.path_waypoints = []
                self.path_wp_idx = 0
                self.path_completed = False
                self.target_state[0:3] = self.plan_safe_waypoint(raw_tx, raw_ty, raw_tz, is_path_mode=False)
            else:
                if mode_switched:
                    self._path_anchor_xy = np.clip(self.current_x[0:2], -14.0, 14.0)
                    self.path_wp_idx = 0
                    self.path_completed = False
                ref_z = raw_tz if ("target_z" in payload) else float(self.target_state[2])
                raw_wps = self._generate_path_waypoints(
                    active_p_mode, float(self._path_anchor_xy[0]), float(self._path_anchor_xy[1]), ref_z
                )
                self.path_waypoints = self._plan_path_sequence(
                    raw_wps, start_xy=(float(self.current_x[0]), float(self.current_x[1]))
                )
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

        if "current_speed" in payload and "current_dir_deg" in payload and "current_vx" not in payload:
            c_spd = float(np.clip(payload["current_speed"], 0.0, 2.5))
            c_rad = np.radians(float(payload["current_dir_deg"]))
            self.current_vel_ned[0] = c_spd * float(np.cos(c_rad))
            self.current_vel_ned[1] = c_spd * float(np.sin(c_rad))
        else:
            self.current_vel_ned[0] = float(payload.get("current_vx", self.current_vel_ned[0]))
            self.current_vel_ned[1] = float(payload.get("current_vy", self.current_vel_ned[1]))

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
        return compute_do_mpc_command(self, x_clean, rho)

    def _update_ndo(self, x_clean: np.ndarray, tau_cmd: np.ndarray, rho: float, viscosity: float) -> None:
        M_rho, _ = self._get_mass_and_inv(rho)
        self._ndo.update(x_clean, tau_cmd, M_rho, rho, viscosity, float(self.current_env[4]))

    def _plant_derivatives(
        self,
        state: np.ndarray,
        tau_cmd: np.ndarray,
        real_tau_d: np.ndarray,
        rho: float,
        viscosity: float,
        t_eval: float | None = None,
    ) -> np.ndarray:
        """Compute Euler 6-DOF plant derivatives (maintained for diagnostic compatibility)."""
        eta = state[0:6]
        nu = state[6:12]
        t_cur = self.sim_time_s if t_eval is None else t_eval
        sub_frac = self._waterline_submerged_fraction(float(eta[2]))

        v_wave_ned, tau_wave = compute_wave_velocity_and_forces(
            eta, t_cur, self.wave_height, self.wave_period, self.wave_dir_deg, rho
        )
        v_wave_ned = v_wave_ned * sub_frac
        tau_wave = tau_wave * sub_frac

        total_fluid_ned = self.current_vel_ned + v_wave_ned
        nu_r = compute_relative_velocity(eta, nu, total_fluid_ned)

        eta_dot = compute_kinematics(eta, nu)
        c_forces = compute_coriolis(nu, nu_r=nu_r, rho=rho)
        d_forces = compute_damping(nu_r, rho=rho, viscosity=viscosity) * max(sub_frac, 0.08)

        if sub_frac < 0.9999:
            W = MASS_DRY * GRAVITY
            B = sub_frac * rho * GRAVITY * (VOLUME_BASE + self.current_env[4])
            phi, theta = eta[3], eta[4]
            g_forces = np.zeros(6, dtype=np.float64)
            g_forces[0] = (W - B) * np.sin(theta)
            g_forces[1] = -(W - B) * np.cos(theta) * np.sin(phi)
            g_forces[2] = -(W - B) * np.cos(theta) * np.cos(phi)
            g_forces[3] = (Z_G * W - Z_B * B) * np.cos(theta) * np.sin(phi)
            g_forces[4] = (Z_G * W - Z_B * B) * np.sin(theta)
            d_forces[2] -= 320.0 * (1.0 - sub_frac) * nu[2]
            d_forces[3] -= 14.0 * (1.0 - sub_frac) * nu[3]
            d_forces[4] -= 38.0 * (1.0 - sub_frac) * nu[4]
        else:
            g_forces = compute_restoring_forces(eta, rho, self.current_env[4])

        tau_eff = tau_cmd * max(sub_frac, 0.05) if sub_frac < 0.9999 else tau_cmd
        total_forces = tau_eff + real_tau_d * sub_frac + tau_wave - c_forces + d_forces - g_forces
        _, M_rho_inv = self._get_mass_and_inv(rho)
        nu_dot = M_rho_inv @ total_forces
        return np.concatenate((eta_dot, nu_dot))

    def _pack_telemetry(self) -> bytes:
        return pack_primary_telemetry(self)

    def _pack_ext_telemetry(self) -> bytes:
        return pack_extended_telemetry(self)

    def step(self, add_sensor_noise: bool = True) -> bytes:
        """Advance estimation, NDO, DO-MPC/PINN, 6-DOF RK4 plant, and contact bounds by dt."""
        t_step_start = time.perf_counter()
        depth_m = max(float(self.current_x[2]), 0.1)
        self.current_env[2] = compute_seawater_density(self.current_env[0], self.current_env[1], depth_m)
        self.current_env[3] = compute_medwin_sound_speed(self.current_env[0], self.current_env[1], depth_m)
        self.viscosity = compute_seawater_viscosity(self.current_env[0], self.current_env[1])
        rho = float(self.current_env[2])
        visc = float(self.viscosity)

        if self.inspection_mode:
            self.current_x[3:12] = 0.0
            self.q_bn = euler_to_quat(0.0, 0.0, 0.0)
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

        noisy_measurement = sample_sensor_measurement(self.current_x, add_noise=add_sensor_noise)
        high_pitch_quat_mode = bool(
            self.vertical_sonar_mode
            or abs(self.target_state[4]) > np.radians(55.0)
            or abs(self.current_x[4]) > np.radians(55.0)
        )
        _, M_rho_inv = self._get_mass_and_inv(rho)
        clean_state = self._ukf_estimator.estimate(
            noisy_measurement=noisy_measurement,
            current_x=self.current_x,
            q_bn=self.q_bn,
            high_pitch_quat_mode=high_pitch_quat_mode,
            tau_cmd=self.last_tau_cmd,
            tau_d_hat=self.tau_d_hat,
            rho=rho,
            viscosity=visc,
            vbs_vol=float(self.current_env[4]),
            M_rho_inv=M_rho_inv,
        )
        self._quat_obs_active = self._ukf_estimator.quat_obs_active

        if self._has_prev_step:
            self._update_ndo(clean_state, self.last_tau_cmd, self._prev_rho, self._prev_viscosity)

        tau_cmd = self.compute_do_mpc(clean_state, rho)

        real_tau_d = np.array([self.injected_cx, self.injected_cy, 0.0, 0.0, 0.0, 0.0], dtype=np.float64)
        dt = self.dt
        t0 = self.sim_time_s
        p0 = np.copy(self.current_x[0:3])
        if not high_pitch_quat_mode:
            self.q_bn = euler_to_quat(float(self.current_x[3]), float(self.current_x[4]), float(self.current_x[5]))
        q0 = np.copy(self.q_bn)
        n0 = np.copy(self.current_x[6:12])

        kp1, kq1, kn1 = self._plant_derivatives_quat(p0, q0, n0, tau_cmd, real_tau_d, rho, visc, t0)
        kp2, kq2, kn2 = self._plant_derivatives_quat(
            p0 + 0.5 * dt * kp1, q0 + 0.5 * dt * kq1, n0 + 0.5 * dt * kn1, tau_cmd, real_tau_d, rho, visc, t0 + 0.5 * dt
        )
        kp3, kq3, kn3 = self._plant_derivatives_quat(
            p0 + 0.5 * dt * kp2, q0 + 0.5 * dt * kq2, n0 + 0.5 * dt * kn2, tau_cmd, real_tau_d, rho, visc, t0 + 0.5 * dt
        )
        kp4, kq4, kn4 = self._plant_derivatives_quat(
            p0 + dt * kp3, q0 + dt * kq3, n0 + dt * kn3, tau_cmd, real_tau_d, rho, visc, t0 + dt
        )

        self.current_x[0:3] = p0 + (dt / 6.0) * (kp1 + 2.0 * kp2 + 2.0 * kp3 + kp4)
        q_next = q0 + (dt / 6.0) * (kq1 + 2.0 * kq2 + 2.0 * kq3 + kq4)
        self.q_bn = q_next / max(float(np.linalg.norm(q_next)), 1e-12)
        self.current_x[3:6] = quat_to_euler(self.q_bn)
        self.current_x[6:12] = n0 + (dt / 6.0) * (kn1 + 2.0 * kn2 + 2.0 * kn3 + kn4)

        local_seabed = self.evaluate_seabed_depth(float(self.current_x[0]), float(self.current_x[1]))
        z_contact = max(local_seabed - SEABED_CLEARANCE_M, 0.5)
        if self.current_x[2] >= z_contact:
            self.seabed_contact = True
            self.current_x[2] = z_contact
            R_bn = quat_to_rot(self.q_bn)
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
            self.q_bn = euler_to_quat(float(self.current_x[3]), float(self.current_x[4]), float(self.current_x[5]))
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
