"""9-unit symmetrical propulsion geometry, X-stern fin model, and actuator allocator.

Propulsion layout:
  1. Main aft brushless axial propeller (+X surge, up to +/-2500 RPM, ~1031 N bollard thrust).
  2. Flush bow/mid lateral tunnel thruster (sway, +/-75 N with surge crossflow decay).
  3. Eight symmetrical ducted side thrusters arranged at 45/135/225/315 deg around the
     cylindrical hull in two axial rings (x = +0.42 m forward, x = -0.42 m aft),
     delivering full-rank 5-DOF [Y, Z, K, M, N] authority for hover and vertical sonar-up.
  4. Four X-stern control fins at +/-25 deg for high-speed hydrodynamic pitch/roll/yaw.
"""

from __future__ import annotations

import numpy as np

from ..configuration.parameters import (
    BAY_YZ_OFFSET,
    MAX_AFT_RPM,
    MAX_FIN_ANGLE,
    MAX_LAT_THRUST,
    R_CG_BODY,
    SIDE_FAN_MAX_RPM,
    SIDE_FAN_MAX_THRUST,
    SIDE_FAN_PER_UNIT_MAX,
    SIDE_FAN_X_AFT,
    SIDE_FAN_X_FWD,
)

_INV_SQRT2 = float(np.sqrt(0.5))

# Lower Port/Starboard circumferential thruster pairs: (PL_Fwd, PL_Aft, SL_Fwd, SL_Aft)
SIDE_FAN_POSITIONS = np.array([
    [SIDE_FAN_X_FWD, -BAY_YZ_OFFSET,  BAY_YZ_OFFSET],  # Bay 0 Fwd: Port-Lower (+0.42 m)
    [SIDE_FAN_X_AFT, -BAY_YZ_OFFSET,  BAY_YZ_OFFSET],  # Bay 0 Aft: Port-Lower (-0.42 m)
    [SIDE_FAN_X_FWD,  BAY_YZ_OFFSET,  BAY_YZ_OFFSET],  # Bay 3 Fwd: Stbd-Lower (+0.42 m)
    [SIDE_FAN_X_AFT,  BAY_YZ_OFFSET,  BAY_YZ_OFFSET],  # Bay 3 Aft: Stbd-Lower (-0.42 m)
], dtype=np.float64)

SIDE_FAN_DIRS = np.array([
    [0.0, -_INV_SQRT2, -_INV_SQRT2],  # Tangent CCW around cylindrical hull
    [0.0, -_INV_SQRT2, -_INV_SQRT2],
    [0.0, -_INV_SQRT2,  _INV_SQRT2],
    [0.0, -_INV_SQRT2,  _INV_SQRT2],
], dtype=np.float64)

# Upper Port/Starboard circumferential thruster pairs: (PU_Fwd, PU_Aft, SU_Fwd, SU_Aft)
VERT_FAN_POSITIONS = np.array([
    [SIDE_FAN_X_FWD, -BAY_YZ_OFFSET, -BAY_YZ_OFFSET],  # Bay 1 Fwd: Port-Upper (+0.42 m)
    [SIDE_FAN_X_AFT, -BAY_YZ_OFFSET, -BAY_YZ_OFFSET],  # Bay 1 Aft: Port-Upper (-0.42 m)
    [SIDE_FAN_X_FWD,  BAY_YZ_OFFSET, -BAY_YZ_OFFSET],  # Bay 2 Fwd: Stbd-Upper (+0.42 m)
    [SIDE_FAN_X_AFT,  BAY_YZ_OFFSET, -BAY_YZ_OFFSET],  # Bay 2 Aft: Stbd-Upper (-0.42 m)
], dtype=np.float64)

VERT_FAN_DIRS = np.array([
    [0.0,  _INV_SQRT2, -_INV_SQRT2],
    [0.0,  _INV_SQRT2, -_INV_SQRT2],
    [0.0,  _INV_SQRT2,  _INV_SQRT2],
    [0.0,  _INV_SQRT2,  _INV_SQRT2],
], dtype=np.float64)


def build_side_thruster_matrix() -> np.ndarray:
    """Build 6x4 wrench effectiveness matrix B_side = [d_i; (p_i - r_CG) x d_i]."""
    b_side = np.zeros((6, 4), dtype=np.float64)
    for idx in range(4):
        b_side[0:3, idx] = SIDE_FAN_DIRS[idx]
        b_side[3:6, idx] = np.cross(SIDE_FAN_POSITIONS[idx] - R_CG_BODY, SIDE_FAN_DIRS[idx])
    return b_side


def build_eight_thruster_matrix() -> np.ndarray:
    """Build 6x8 body-frame wrench effectiveness matrix B_8 = [B_side_lower (4), B_upper (4)].

    Units: [FX, FY, FZ (N); TX, TY, TZ (N*m)] per 1 N of fan thrust.
    Combined with the rear axial propeller (+X), the 9-unit propulsion suite has rank 6.
    """
    b_eight = np.zeros((6, 8), dtype=np.float64)
    b_eight[:, 0:4] = build_side_thruster_matrix()
    for idx in range(4):
        b_eight[0:3, 4 + idx] = VERT_FAN_DIRS[idx]
        b_eight[3:6, 4 + idx] = np.cross(VERT_FAN_POSITIONS[idx] - R_CG_BODY, VERT_FAN_DIRS[idx])
    return b_eight


B_SIDE_THRUSTERS = build_side_thruster_matrix()
B_EIGHT_THRUSTERS = build_eight_thruster_matrix()
# Precomputed Moore-Penrose pseudoinverse for 5-DOF wrench [Y, Z, K, M, N] -> 8 side bays
_B8_YZKMN = B_EIGHT_THRUSTERS[1:6, :]
_B8_PINV_YZKMN = np.linalg.pinv(_B8_YZKMN)


def compute_actuator_forces(nu, control, rho: float, side_fan_thrust: float = 0.0) -> np.ndarray:
    """Compute generalized body wrench [FX, FY, FZ, TX, TY, TZ] from raw actuator commands.

    Args:
        nu: Body-relative velocity [u, v, w, p, q, r] (m/s, rad/s).
        control: [aft_rpm, lat_thrust_N, delta_1, delta_2, delta_3, delta_4] (RPM, N, rad).
        rho: Seawater density (kg/m^3).
        side_fan_thrust: Optional aggregate horizontal side-fan thrust (N).
    """
    u_surge = nu[0]
    aft_rpm, lat_thrust_cmd, delta_1, delta_2, delta_3, delta_4 = control

    # Quadratic propeller thrust minus forward inflow slip loss
    surge_thrust = 1.65e-4 * aft_rpm * np.abs(aft_rpm) - 1.2 * u_surge * np.abs(u_surge)

    # Tunnel thruster crossflow degradation as forward speed increases
    crossflow_decay = np.exp(-1.4 * np.abs(u_surge))
    sway_thrust = lat_thrust_cmd * crossflow_decay + side_fan_thrust * np.exp(-0.4 * np.abs(u_surge))

    # Dynamic pressure on X-stern fins: q_inf = 0.5 * rho * |V|^2 (floored at 0.05 to avoid div-by-zero)
    total_speed_sq = np.sum(nu[0:3] ** 2)
    q_dynamic = 0.5 * rho * max(total_speed_sq, 0.05)
    fin_area = 0.024
    fin_lever = 0.95
    fin_torque_const = q_dynamic * fin_area * fin_lever * 1.85

    # 45-deg X-stern differential fin mixing into roll (K), pitch (M), and yaw (N)
    roll_moment = fin_torque_const * (delta_1 - delta_2 + delta_3 - delta_4) * 0.25
    pitch_moment = fin_torque_const * (delta_1 + delta_2 - delta_3 - delta_4) * 0.25
    yaw_moment = fin_torque_const * (-delta_1 + delta_2 + delta_3 - delta_4) * 0.25

    return np.array([surge_thrust, sway_thrust, 0.0, roll_moment, pitch_moment, yaw_moment])


def estimate_aft_rpm_from_surge(desired_surge_n: float, u_rel: float) -> float:
    """Invert the quadratic propeller model to solve aft motor RPM for desired surge force (N)."""
    required_prop = float(desired_surge_n) + 1.2 * float(u_rel) * abs(float(u_rel))
    if abs(required_prop) < 0.20:
        return 0.0
    rpm = np.sign(required_prop) * np.sqrt(abs(required_prop) / 1.65e-4)
    return float(np.clip(rpm, -MAX_AFT_RPM, MAX_AFT_RPM))


def allocate_actuators(
    tau_des: np.ndarray,
    nu_r: np.ndarray,
    rho: float,
    enable_side_fans: bool = True,
    actuator_config: str = "8fan",
) -> dict:
    """Map desired 6-DOF wrench tau_des onto physical actuators respecting saturation limits.

    Allocates:
      1. Main aft propeller RPM ([-2500, 2500]) for surge X.
      2. Lateral tunnel thruster ([-75, 75] N) for low-speed sway Y.
      3. 4x X-stern fins ([-25, 25] deg) faded smoothly at near-zero flow to avoid chatter.
      4. 8x symmetrical ducted side bays (or legacy 4fan mode) for residual [Y, Z, K, M, N].
    """
    u_rel = float(nu_r[0])

    # 1. Surge allocation
    aft_rpm = estimate_aft_rpm_from_surge(float(tau_des[0]), u_rel)
    max_surge_n = 1.65e-4 * (MAX_AFT_RPM ** 2)

    # 2. Tunnel thruster allocation
    tunnel_decay = float(np.exp(-1.4 * abs(u_rel)))
    side_decay = float(np.exp(-0.4 * abs(u_rel)))
    max_tunnel_eff = MAX_LAT_THRUST * tunnel_decay
    max_side_eff = (SIDE_FAN_MAX_THRUST * side_decay) if enable_side_fans else 0.0
    _ = max(max_tunnel_eff + max_side_eff, 1e-6)

    req_sway = float(tau_des[1])
    lat_cmd = float(np.clip(req_sway / max(tunnel_decay, 0.1), -MAX_LAT_THRUST, MAX_LAT_THRUST))
    tunnel_delivered = lat_cmd * tunnel_decay
    rem_sway = req_sway - tunnel_delivered

    # 3. X-stern fin allocation
    v_rel_mag = float(np.linalg.norm(nu_r[0:3]))
    speed_sq = max(v_rel_mag ** 2, 0.05)
    fin_flow_authority = (
        float(np.clip((v_rel_mag - 0.15) / 0.45, 0.0, 1.0))
        if (enable_side_fans and actuator_config == "8fan")
        else 1.0
    )
    fin_k = 0.5 * rho * speed_sq * 0.024 * 0.95 * 1.85
    d_K = (float(tau_des[3]) / fin_k) * fin_flow_authority
    d_M = (float(tau_des[4]) / fin_k) * fin_flow_authority
    d_N = (float(tau_des[5]) / fin_k) * fin_flow_authority

    fins_raw = np.array(
        [
            d_K + d_M - d_N,
            -d_K + d_M + d_N,
            d_K - d_M + d_N,
            -d_K - d_M - d_N,
        ],
        dtype=np.float64,
    )
    fins = np.clip(fins_raw, -MAX_FIN_ANGLE, MAX_FIN_ANGLE)

    control = np.array([aft_rpm, lat_cmd, fins[0], fins[1], fins[2], fins[3]], dtype=np.float64)
    tau_base = compute_actuator_forces(nu_r, control, rho, side_fan_thrust=0.0)

    # 4 & 5. Symmetrical 8-thruster circumferential allocation (or legacy 4fan horizontal pair)
    req_heave = float(tau_des[2])
    req_roll_rem = float(tau_des[3] - tau_base[3])
    req_pitch_rem = float(tau_des[4] - tau_base[4])
    req_yaw_rem = float(tau_des[5] - tau_base[5])
    vert_fan_rpms = np.zeros(4, dtype=np.float64)
    tau_vert = np.zeros(6, dtype=np.float64)
    tau_side = np.zeros(6, dtype=np.float64)
    side_fan_rpms = np.zeros(4, dtype=np.float64)
    side_fan_cmd = 0.0
    side_fan_rpm = 0.0
    tau_nozzle_yaw = 0.0

    if enable_side_fans and actuator_config == "8fan":
        inv_decay = 1.0 / max(side_decay, 0.30)
        # Prioritize attitude authority (capped at 55% per bay) before adding translational sway/heave
        w_rot = np.array([0.0, 0.0, req_roll_rem, req_pitch_rem, req_yaw_rem], dtype=np.float64) * inv_decay
        f_rot = _B8_PINV_YZKMN @ w_rot
        att_budget = 0.55 * SIDE_FAN_PER_UNIT_MAX
        max_rot = float(np.max(np.abs(f_rot)))
        if max_rot > att_budget:
            f_rot = f_rot * (att_budget / max_rot)

        w_trans = np.array([rem_sway, req_heave, 0.0, 0.0, 0.0], dtype=np.float64) * inv_decay
        f_trans = _B8_PINV_YZKMN @ w_trans
        f_tot_raw = f_rot + f_trans
        max_tot = float(np.max(np.abs(f_tot_raw)))
        if max_tot > SIDE_FAN_PER_UNIT_MAX:
            f_tot_raw = f_tot_raw * (SIDE_FAN_PER_UNIT_MAX / max_tot)

        f_all_cmd = np.where(np.abs(f_tot_raw) < 0.05, 0.0, f_tot_raw)
        tau_eight = B_EIGHT_THRUSTERS @ (f_all_cmd * side_decay)
        tau_side = tau_eight
        yaw_deficit = float(np.clip(req_yaw_rem - float(tau_eight[5]), -38.5, 38.5))
        tau_nozzle_yaw = yaw_deficit

        all_rpms = (f_all_cmd / SIDE_FAN_PER_UNIT_MAX) * SIDE_FAN_MAX_RPM
        side_fan_rpms = all_rpms[0:4]
        vert_fan_rpms = all_rpms[4:8]
        side_fan_cmd = float(np.sum(np.abs(f_all_cmd)))
        side_fan_rpm = float(np.mean(np.abs(all_rpms)))
    elif enable_side_fans:
        inv_decay = 1.0 / max(side_decay, 0.2)
        low_speed_yaw_req = float(np.clip(req_yaw_rem, -58.8, 58.8))
        tot_y_cmd = rem_sway * inv_decay
        tot_n_cmd = low_speed_yaw_req * inv_decay
        lever_span = SIDE_FAN_X_FWD - SIDE_FAN_X_AFT
        pair_cap = 2.0 * SIDE_FAN_PER_UNIT_MAX * _INV_SQRT2
        f_sway_common = float(np.clip(0.5 * tot_y_cmd, -pair_cap, pair_cap))
        yaw_headroom = pair_cap - abs(f_sway_common)
        f_yaw_diff = float(np.clip(tot_n_cmd / lever_span, -yaw_headroom, yaw_headroom))
        # Drive Lower & Upper Port/Stbd equally in Y so net Z heave cancels
        fy_pair_vec = np.array([f_sway_common + f_yaw_diff, f_sway_common - f_yaw_diff])
        f_eight_4 = np.array([
            -0.5 * fy_pair_vec[0] / _INV_SQRT2,
            -0.5 * fy_pair_vec[1] / _INV_SQRT2,
            -0.5 * fy_pair_vec[0] / _INV_SQRT2,
            -0.5 * fy_pair_vec[1] / _INV_SQRT2,
             0.5 * fy_pair_vec[0] / _INV_SQRT2,
             0.5 * fy_pair_vec[1] / _INV_SQRT2,
             0.5 * fy_pair_vec[0] / _INV_SQRT2,
             0.5 * fy_pair_vec[1] / _INV_SQRT2,
        ], dtype=np.float64) * 0.5
        f_eight_4 = np.clip(f_eight_4, -SIDE_FAN_PER_UNIT_MAX, SIDE_FAN_PER_UNIT_MAX)
        f_eight_4 = np.where(np.abs(f_eight_4) < 0.05, 0.0, f_eight_4)
        tau_side = B_EIGHT_THRUSTERS @ (f_eight_4 * side_decay)
        tau_nozzle_yaw = float(np.clip(low_speed_yaw_req - float(tau_side[5]), -38.5, 38.5))
        side_fan_rpms = (f_eight_4[0:4] / SIDE_FAN_PER_UNIT_MAX) * SIDE_FAN_MAX_RPM
        vert_fan_rpms = (f_eight_4[4:8] / SIDE_FAN_PER_UNIT_MAX) * SIDE_FAN_MAX_RPM
        side_fan_cmd = float(np.sum(np.abs(f_eight_4)))
        side_fan_rpm = float(np.mean(np.abs(side_fan_rpms)))
        prop_flow_heave = 20.0 + 25.0 * min(abs(aft_rpm) / 800.0, 1.0)
        tau_vert[2] = float(np.clip(req_heave, -prop_flow_heave, prop_flow_heave))
    else:
        tau_nozzle_yaw = float(np.clip(req_yaw_rem, -12.0, 12.0))
        tau_vert[2] = float(np.clip(req_heave, -25.0, 25.0))

    tau_actual = tau_base + tau_side + tau_vert
    tau_actual[5] += tau_nozzle_yaw

    sat_surge = abs(float(tau_des[0])) / max_surge_n
    max_eight_lat = 8.0 * SIDE_FAN_PER_UNIT_MAX * _INV_SQRT2 * side_decay
    sat_sway = abs(req_sway) / max(max_tunnel_eff + (max_eight_lat if enable_side_fans else 0.0), 1e-6)
    sat_fins = (
        0.0
        if (enable_side_fans and actuator_config == "8fan" and speed_sq < 0.6)
        else (float(np.max(np.abs(fins_raw))) / MAX_FIN_ANGLE if speed_sq > 1.0 else 0.0)
    )
    sat_heave = abs(req_heave) / max(max_eight_lat, 35.0)
    saturation = float(np.clip(max(sat_surge, sat_sway, sat_fins, sat_heave), 0.0, 2.0))

    return {
        "control": control,
        "tau_actual": tau_actual,
        "aft_rpm": aft_rpm,
        "side_fan_cmd": side_fan_cmd,
        "side_fan_rpm": side_fan_rpm,
        "side_fan_rpms": side_fan_rpms,
        "vert_fan_rpms": vert_fan_rpms,
        "fins": fins,
        "saturation": saturation,
        "actuator_config": actuator_config,
    }
