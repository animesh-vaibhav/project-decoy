import numpy as np
import pandas as pd
import h5py
from tqdm import tqdm
import os

# ==============================================================================
# SOTA 6-DOF HYDRODYNAMIC & CYBER-PHYSICAL CONSTANTS
# ==============================================================================
GRAVITY = 9.80665

# Dry Vehicle Inertial Properties
MASS_DRY = 165.0          # Base dry mass (kg)
VOLUME_BASE = 0.161       # Base displaced volume (m^3), near-neutral in 1025 kg/m^3 water
LENGTH = 2.5              # Total length (m)
DIAMETER = 0.32           # Hull diameter (m)

# Center of Gravity (CG) and Center of Buoyancy (CB) offsets along z-axis (meters)
# Z_G > Z_B creates the passive righting pendulum moment (metacentric stability)
Z_G = 0.025               # CG located 25mm below centerline
Z_B = -0.015              # CB located 15mm above centerline

# Moment of Inertia (Rigid Body: Ixx, Iyy, Izz)
I_XX = 0.85
I_YY = 9.20
I_ZZ = 9.20

# Added Mass Coefficients (SNAME Hydrodynamic Notation)
X_u_dot = -12.0           # Surge added mass (kg)
Y_v_dot = -85.0           # Sway added mass (kg)
Z_w_dot = -85.0           # Heave added mass (kg)
K_p_dot = -0.15           # Roll added inertia (kg*m^2)
M_q_dot = -6.50           # Pitch added inertia (kg*m^2)
N_r_dot = -6.50           # Yaw added inertia (kg*m^2)

# Hydrodynamic Damping: Linear & Quadratic Drag
# Surge, Sway, Heave, Roll, Pitch, Yaw
D_LIN = np.array([12.0, 35.0, 35.0, 0.40, 4.50, 4.50])
D_QUAD = np.array([28.0, 130.0, 130.0, 1.20, 18.0, 18.0])

# Actuator Limits & Exact 9-Unit Symmetrical Propulsion (8 Side Bays + Aft Axial Prop)
# Note: Vehicle dry mass remains 165.0 kg; modest propulsion headroom upgrades recovery
MAX_AFT_RPM = 2500.0          # Main aft brushless DC motor (~1031 N max surge @ zero slip)
MAX_LAT_THRUST = 75.0         # Flush-mounted tunnel thruster (N)
SIDE_FAN_CANT_DEG = 45.0      # 4 circumferential bays at 45/135/225/315 deg (90-deg cylinder symmetry)
SIDE_FAN_PER_UNIT_MAX = 52.0  # 52 N per ducted fan x 8 = symmetric 294.2 N Sway / 294.2 N Heave
SIDE_FAN_MAX_THRUST = 294.2
SIDE_FAN_MAX_RPM = 2100.0
VBS_MAX_DELTA_VOL = 0.005     # Variable Buoyancy maximum bladder displacement (m^3)
VBS_PUMP_RATE = 0.0005        # Bladder fill/drain speed (m^3/s)
MAX_FIN_ANGLE = np.radians(25.0)  # X-stern control surface deflection limit

R_CG_BODY = np.array([0.0, 0.0, Z_G], dtype=np.float64)
SIDE_FAN_X_FWD = 0.42         # Symmetric Fore circumferential ring (+0.42 m)
SIDE_FAN_X_AFT = -0.42        # Symmetric Aft circumferential ring (-0.42 m)
BAY_YZ_OFFSET = 0.215         # r = 0.304 m @ 45/135/225/315 deg -> 90 deg separation around cylinder
_INV_SQRT2 = float(np.sqrt(0.5))

# side_fan[4] holds Lower Port/Stbd pairs (PL_Fwd, PL_Aft, SL_Fwd, SL_Aft)
SIDE_FAN_POSITIONS = np.array([
    [SIDE_FAN_X_FWD, -BAY_YZ_OFFSET,  BAY_YZ_OFFSET],  # Bay 0 Fwd: Port-Lower (+0.42)
    [SIDE_FAN_X_AFT, -BAY_YZ_OFFSET,  BAY_YZ_OFFSET],  # Bay 0 Aft: Port-Lower (-0.42)
    [SIDE_FAN_X_FWD,  BAY_YZ_OFFSET,  BAY_YZ_OFFSET],  # Bay 3 Fwd: Stbd-Lower (+0.42)
    [SIDE_FAN_X_AFT,  BAY_YZ_OFFSET,  BAY_YZ_OFFSET],  # Bay 3 Aft: Stbd-Lower (-0.42)
], dtype=np.float64)
SIDE_FAN_DIRS = np.array([
    [0.0, -_INV_SQRT2, -_INV_SQRT2],  # Tangent CCW around cylinder
    [0.0, -_INV_SQRT2, -_INV_SQRT2],
    [0.0, -_INV_SQRT2,  _INV_SQRT2],
    [0.0, -_INV_SQRT2,  _INV_SQRT2],
], dtype=np.float64)

VERT_FAN_Y_OFFSET = BAY_YZ_OFFSET
VERT_FAN_Z_OFFSET = BAY_YZ_OFFSET
VERT_FAN_PER_UNIT_MAX = SIDE_FAN_PER_UNIT_MAX
# vert_fan[4] holds Upper Port/Stbd pairs (PU_Fwd, PU_Aft, SU_Fwd, SU_Aft)
VERT_FAN_POSITIONS = np.array([
    [SIDE_FAN_X_FWD, -BAY_YZ_OFFSET, -BAY_YZ_OFFSET],  # Bay 1 Fwd: Port-Upper (+0.42)
    [SIDE_FAN_X_AFT, -BAY_YZ_OFFSET, -BAY_YZ_OFFSET],  # Bay 1 Aft: Port-Upper (-0.42)
    [SIDE_FAN_X_FWD,  BAY_YZ_OFFSET, -BAY_YZ_OFFSET],  # Bay 2 Fwd: Stbd-Upper (+0.42)
    [SIDE_FAN_X_AFT,  BAY_YZ_OFFSET, -BAY_YZ_OFFSET],  # Bay 2 Aft: Stbd-Upper (-0.42)
], dtype=np.float64)
VERT_FAN_DIRS = np.array([
    [0.0,  _INV_SQRT2, -_INV_SQRT2],
    [0.0,  _INV_SQRT2, -_INV_SQRT2],
    [0.0,  _INV_SQRT2,  _INV_SQRT2],
    [0.0,  _INV_SQRT2,  _INV_SQRT2],
], dtype=np.float64)


def build_side_thruster_matrix() -> np.ndarray:
    """Build exact 6x4 effectiveness matrix B_side = [d_i; (p_i - r_CG) x d_i]."""
    b_side = np.zeros((6, 4), dtype=np.float64)
    for idx in range(4):
        b_side[0:3, idx] = SIDE_FAN_DIRS[idx]
        b_side[3:6, idx] = np.cross(SIDE_FAN_POSITIONS[idx] - R_CG_BODY, SIDE_FAN_DIRS[idx])
    return b_side


def build_eight_thruster_matrix() -> np.ndarray:
    """
    Build full 6x8 body-frame wrench effectiveness matrix B_8 = [B_side_horiz (4), B_vert (4)].
    Units: [FX, FY, FZ (N); TX, TY, TZ (N*m)] per unit thrust (N) across the 8 ducted side bays.
    Columns 0..3 represent Lower Port/Stbd pairs; columns 4..7 represent Upper Port/Stbd pairs
    at x = +/-0.42 m and 45/135/225/315 deg circumferential angles (r = 0.304 m). Combined with
    the rear axial thruster (+X), the 9-unit propulsion suite achieves full 6-DOF control rank.
    """
    b_eight = np.zeros((6, 8), dtype=np.float64)
    b_eight[:, 0:4] = build_side_thruster_matrix()
    for idx in range(4):
        b_eight[0:3, 4 + idx] = VERT_FAN_DIRS[idx]
        b_eight[3:6, 4 + idx] = np.cross(VERT_FAN_POSITIONS[idx] - R_CG_BODY, VERT_FAN_DIRS[idx])
    return b_eight


B_SIDE_THRUSTERS = build_side_thruster_matrix()
B_EIGHT_THRUSTERS = build_eight_thruster_matrix()
# Precompute regularized pseudo-inverse for 5-DOF wrench [Y, Z, K, M, N] -> 8 symmetrical bays
_B8_YZKMN = B_EIGHT_THRUSTERS[1:6, :]
_B8_PINV_YZKMN = np.linalg.pinv(_B8_YZKMN)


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
    """Convert unit quaternion [w, x, y, z] to 3x3 body-to-NED rotation matrix."""
    w, x, y, z = q
    return np.array([
        [1.0 - 2.0 * (y * y + z * z), 2.0 * (x * y - w * z), 2.0 * (x * z + w * y)],
        [2.0 * (x * y + w * z), 1.0 - 2.0 * (x * x + z * z), 2.0 * (y * z - w * x)],
        [2.0 * (x * z - w * y), 2.0 * (y * z + w * x), 1.0 - 2.0 * (x * x + y * y)],
    ], dtype=np.float64)


def quat_to_euler(q: np.ndarray) -> np.ndarray:
    """Extract NED ZYX Euler [roll, pitch, yaw] from unit quaternion [w, x, y, z]."""
    w, x, y, z = q
    sinr_cosp = 2.0 * (w * x + y * z)
    cosr_cosp = 1.0 - 2.0 * (x * x + y * y)
    roll = np.arctan2(sinr_cosp, cosr_cosp)
    sinp = np.clip(2.0 * (w * y - z * x), -1.0, 1.0)
    pitch = np.arcsin(sinp)
    siny_cosp = 2.0 * (w * z + x * y)
    cosy_cosp = 1.0 - 2.0 * (y * y + z * z)
    yaw = np.arctan2(siny_cosp, cosy_cosp)
    return np.array([roll, pitch, yaw], dtype=np.float64)


def quat_mul(q1: np.ndarray, q2: np.ndarray) -> np.ndarray:
    """Hamilton product of two [w, x, y, z] quaternions."""
    w1, x1, y1, z1 = q1
    w2, x2, y2, z2 = q2
    return np.array([
        w1 * w2 - x1 * x2 - y1 * y2 - z1 * z2,
        w1 * x2 + x1 * w2 + y1 * z2 - z1 * y2,
        w1 * y2 - x1 * z2 + y1 * w2 + z1 * x2,
        w1 * z2 + x1 * y2 - y1 * x2 + z1 * w2,
    ], dtype=np.float64)


def quat_attitude_error_body(q_cur: np.ndarray, q_des: np.ndarray) -> np.ndarray:
    """Compute shortest-arc body-frame rotational error vector [ex, ey, ez] from q_cur to q_des."""
    R_cur = quat_to_rot(q_cur)
    R_des = quat_to_rot(q_des)
    R_err = R_cur.T @ R_des
    return 0.5 * np.array([
        R_err[2, 1] - R_err[1, 2],
        R_err[0, 2] - R_err[2, 0],
        R_err[1, 0] - R_err[0, 1],
    ], dtype=np.float64)

REF_RHO = 1025.0          # Reference seawater density (kg/m^3)
REF_TEMP_C = 15.0         # Reference water temperature (deg C)
REF_SALINITY_PSU = 35.0   # Reference salinity (PSU)


def compute_seawater_density(temp_c: float, salinity_psu: float, depth_m: float) -> float:
    """Compute seawater density rho(T, S, z) in kg/m^3."""
    return 1000.0 + 0.805 * salinity_psu - 0.065 * temp_c - 0.0045 * (temp_c ** 2) + 0.0045 * depth_m


def compute_medwin_sound_speed(temp_c: float, salinity_psu: float, depth_m: float) -> float:
    """Compute seawater sound speed c(T, S, z) in m/s via Medwin's empirical equation."""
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


# ==============================================================================
# PHASE 1: ENVIRONMENTAL SENSING & CTD OCEAN COLUMN
# ==============================================================================
def sample_ocean_environment(depth):
    """
    Computes depth-dependent thermoclines, salinity gradients,
    seawater density, and sound speed (Medwin).
    """
    # Realistic thermocline: warm surface, steep gradient, cold deep water
    T_surface = np.random.uniform(22.0, 28.0)
    T_deep = np.random.uniform(3.5, 5.0)
    z_therm = np.random.uniform(40.0, 80.0)
    w_therm = np.random.uniform(15.0, 25.0)
    T = T_deep + (T_surface - T_deep) / (1.0 + np.exp((depth - z_therm) / w_therm))

    # Salinity profile (PSU) with halocline
    S = 34.5 + 0.8 / (1.0 + np.exp(-(depth - 50.0) / 20.0)) + np.random.normal(0, 0.05)

    rho = compute_seawater_density(T, S, depth)
    c = compute_medwin_sound_speed(T, S, depth)

    return T, S, rho, c

# ==============================================================================
# PHASE 2: 6-DOF NONLINEAR EQUATIONS OF MOTION (FOSSEN MODEL)
# ==============================================================================
def get_mass_matrix(rho: float = REF_RHO):
    """Builds the unified Total Mass Matrix M(rho) = M_RB + M_A(rho) (6x6)."""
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


def compute_coriolis(nu, nu_r=None, rho: float = REF_RHO):
    """
    Computes rigid-body and added mass Coriolis/Centripetal forces:
    C_RB(nu)*nu + C_A(nu_r, rho)*nu_r.
    Includes CG offset Z_G coupling so C_RB(nu) matches M_RB and preserves nu^T C(nu) nu == 0.
    """
    u, v, w, p, q, r = nu
    nu_rel = nu if nu_r is None else nu_r
    ur, vr, wr, pr, qr, rr = nu_rel
    rho_scale = rho / REF_RHO

    # Rigid-body generalized momentum with r_g = [0, 0, Z_G]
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


def compute_damping(nu_r, rho: float = REF_RHO, viscosity: float = REF_VISCOSITY):
    """
    Computes negative hydrodynamic damping force -D(nu_r, rho, mu) * nu_r plus passive
    aft X-fin / Kort-shroud weathervane stabilization opposing added-mass Munk instability.
    Linear skin-friction scales with dynamic viscosity mu(T, S);
    quadratic pressure drag & fin lift scale with seawater density rho(T, S, z).
    """
    visc_scale = viscosity / REF_VISCOSITY
    rho_scale = rho / REF_RHO
    d_lin = D_LIN * visc_scale
    d_quad = D_QUAD * rho_scale
    f_damp = -(d_lin * nu_r + d_quad * np.abs(nu_r) * nu_r)

    # Passive aft tail-shroud & fixed X-fin weathervane restoring + speed-proportional rate damping
    u_fwd = max(float(nu_r[0]), 0.0)
    u_spd = abs(float(nu_r[0]))
    if u_spd > 1e-6:
        f_damp[3] -= 4.0 * rho_scale * u_spd * nu_r[3]
        f_damp[4] -= 95.0 * rho_scale * u_fwd * nu_r[2] + 85.0 * rho_scale * u_spd * nu_r[4]
        f_damp[5] += 95.0 * rho_scale * u_fwd * nu_r[1] - 85.0 * rho_scale * u_spd * nu_r[5]

    return f_damp

def compute_restoring_forces(eta, rho, vbs_volume):
    """
    Computes hydrostatic restoring forces g(eta) accounting for CG/CB separation,
    pitch/roll righting moments, and active Variable Buoyancy Engine displacement.
    """
    phi, theta = eta[3], eta[4]
    
    # Gravitational weight and active buoyant force
    W = MASS_DRY * GRAVITY
    displaced_vol = VOLUME_BASE + vbs_volume
    B = rho * GRAVITY * displaced_vol
    
    # 6-DOF Restoring vector
    g_eta = np.zeros(6)
    g_eta[0] = (W - B) * np.sin(theta)
    g_eta[1] = -(W - B) * np.cos(theta) * np.sin(phi)
    g_eta[2] = -(W - B) * np.cos(theta) * np.cos(phi)
    g_eta[3] = (Z_G * W - Z_B * B) * np.cos(theta) * np.sin(phi)
    g_eta[4] = (Z_G * W - Z_B * B) * np.sin(theta)
    g_eta[5] = 0.0
    
    return g_eta

def compute_rotation_matrix(eta):
    """Compute 3x3 body-to-NED rotation matrix R_b_to_n(phi, theta, psi)."""
    phi, theta, psi = eta[3], eta[4], eta[5]
    c_phi, s_phi = np.cos(phi), np.sin(phi)
    c_th, s_th = np.cos(theta), np.sin(theta)
    c_ps, s_ps = np.cos(psi), np.sin(psi)
    return np.array([
        [c_ps * c_th, c_ps * s_th * s_phi - s_ps * c_phi, c_ps * s_th * c_phi + s_ps * s_phi],
        [s_ps * c_th, s_ps * s_th * s_phi + c_ps * c_phi, s_ps * s_th * c_phi - c_ps * s_phi],
        [-s_th,       c_th * s_phi,                       c_th * c_phi]
    ])


def compute_kinematics(eta, nu):
    """
    Kinematic transformation matrix J(eta) converting Body-fixed velocities (nu)
    to Earth-fixed position and Euler angle derivatives (eta_dot).
    """
    phi, theta = eta[3], eta[4]
    c_phi, s_phi = np.cos(phi), np.sin(phi)
    c_th = np.cos(theta)
    t_th = np.tan(theta)

    R = compute_rotation_matrix(eta)

    # Attitude transformation T_b_to_n
    T = np.array([
        [1.0, s_phi * t_th,  c_phi * t_th],
        [0.0, c_phi,        -s_phi],
        [0.0, s_phi / c_th,  c_phi / c_th]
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
    """
    Compute Airy linear surface-wave orbital velocity in NED (m/s) and
    depth-attenuated Froude-Krylov wave disturbance wrench (N, N*m).
    """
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

    # First-order wave pressure heave and wave-slope pitch/roll excitation
    # Longitudinal pitch scales with hull LENGTH (2.5m); transverse roll scales with beam (0.28*DIAMETER)
    slope = amp * k * atten
    buoy_ref = rho * GRAVITY * VOLUME_BASE
    f_heave = 0.35 * buoy_ref * slope * s_ph
    m_pitch = 0.25 * buoy_ref * LENGTH * slope * c_ph * c_dir
    m_roll = 0.25 * buoy_ref * (0.28 * DIAMETER) * slope * c_ph * s_dir
    tau_wave = np.array([0.0, 0.0, f_heave, m_roll, m_pitch, 0.0], dtype=np.float64)
    return v_wave_ned, tau_wave


def compute_relative_velocity(eta, nu, current_vel_ned):
    """Compute fluid-relative body velocity nu_r = nu - [R^T * v_c_ned, 0, 0, 0]."""
    if current_vel_ned is None:
        return nu
    R = compute_rotation_matrix(eta)
    v_c_body = np.dot(R.T, current_vel_ned[0:3])
    nu_r = np.copy(nu)
    nu_r[0:3] -= v_c_body
    return nu_r

# ==============================================================================
# PHASE 4: ACTUATION DYNAMICS & X-STERN MAPPING
# ==============================================================================
def compute_actuator_forces(nu, control, rho, side_fan_thrust: float = 0.0):
    """
    Computes thrust vectors and control moments for:
    - Main Aft DC Brushless Propeller with slip
    - Lateral flush tunnel thruster with surge cross-flow degradation
    - Optional port/starboard side-integrated ducted fans
    - 4x X-Stern Fins
    """
    u_surge = nu[0]
    aft_rpm, lat_thrust_cmd, delta_1, delta_2, delta_3, delta_4 = control

    # 1. Main Aft Propeller Surge Thrust (Quadratic RPM mapping with slip)
    surge_thrust = 1.65e-4 * aft_rpm * np.abs(aft_rpm) - 1.2 * u_surge * np.abs(u_surge)

    # 2. Flush Tunnel Thruster with surge cross-flow decay factor + optional side duct fans
    crossflow_decay = np.exp(-1.4 * np.abs(u_surge))
    sway_thrust = lat_thrust_cmd * crossflow_decay + side_fan_thrust * np.exp(-0.4 * np.abs(u_surge))

    # 3. Dynamic Pressure on Fin Surfaces q_inf = 0.5 * rho * V^2
    total_speed_sq = np.sum(nu[0:3] ** 2)
    q_dynamic = 0.5 * rho * max(total_speed_sq, 0.05)
    fin_area = 0.024
    fin_lever = 0.95
    fin_torque_const = q_dynamic * fin_area * fin_lever * 1.85

    # X-Stern Allocation: 4 fins configured at 45 degrees
    roll_moment = fin_torque_const * (delta_1 - delta_2 + delta_3 - delta_4) * 0.25
    pitch_moment = fin_torque_const * (delta_1 + delta_2 - delta_3 - delta_4) * 0.25
    yaw_moment = fin_torque_const * (-delta_1 + delta_2 + delta_3 - delta_4) * 0.25

    return np.array([surge_thrust, sway_thrust, 0.0, roll_moment, pitch_moment, yaw_moment])


def estimate_aft_rpm_from_surge(desired_surge_n: float, u_rel: float) -> float:
    """Invert quadratic propeller model to estimate aft motor RPM for a requested surge thrust."""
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
    """
    Map desired 6-DOF generalized wrench tau_des onto physical actuators within limits:
    - Main aft propeller RPM ([-2200, 2200])
    - Flush tunnel thruster ([-75, 75] N) + 4x horizontal side ducted fans ([-140, 140] N)
    - Optional 4x vertical hover/attitude ducted fans (8fan full-rank 6-DOF mode, +/-140 N Z, +/-30.8 Nm K, +/-58.8 Nm M)
    - 4x X-stern fins ([-25, 25] deg) + low-speed side-fan differential yaw assist
    """
    u_rel = float(nu_r[0])

    # 1. Surge allocation
    aft_rpm = estimate_aft_rpm_from_surge(float(tau_des[0]), u_rel)
    max_surge_n = 1.65e-4 * (MAX_AFT_RPM ** 2)

    # 2. Lateral tunnel thruster + 4x Equatorial Side Ducted Fans via exact B_side matrix
    tunnel_decay = float(np.exp(-1.4 * abs(u_rel)))
    side_decay = float(np.exp(-0.4 * abs(u_rel)))
    max_tunnel_eff = MAX_LAT_THRUST * tunnel_decay
    max_side_eff = (SIDE_FAN_MAX_THRUST * side_decay) if enable_side_fans else 0.0
    max_lat_eff = max(max_tunnel_eff + max_side_eff, 1e-6)

    req_sway = float(tau_des[1])
    lat_cmd = float(np.clip(req_sway / max(tunnel_decay, 0.1), -MAX_LAT_THRUST, MAX_LAT_THRUST))
    tunnel_delivered = lat_cmd * tunnel_decay
    rem_sway = req_sway - tunnel_delivered

    # 3. X-Stern Fin allocation (smoothly fade fin deflections at near-zero flow to prevent empty-water chatter)
    v_rel_mag = float(np.linalg.norm(nu_r[0:3]))
    speed_sq = max(v_rel_mag ** 2, 0.05)
    fin_flow_authority = float(np.clip((v_rel_mag - 0.15) / 0.45, 0.0, 1.0)) if (enable_side_fans and actuator_config == "8fan") else 1.0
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

    # 4 & 5. Symmetrical 8-Thruster Circumferential Allocation (B_EIGHT_THRUSTERS, 4 bays x 90 deg x 2 axial)
    # 4fan fallback keeps purely horizontal equatorial Sway/Yaw subset when legacy mode requested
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
        # Solve 5-DOF wrench [Y, Z, K, M, N] across symmetrical 8 circumferential bays with balanced authority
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
        # Drive Lower & Upper Port/Stbd equally in Y to cancel net Z heave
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
    sat_fins = 0.0 if (enable_side_fans and actuator_config == "8fan" and speed_sq < 0.6) else (float(np.max(np.abs(fins_raw))) / MAX_FIN_ANGLE if speed_sq > 1.0 else 0.0)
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


# ==============================================================================
# PHASE 5: ACOUSTIC DRFM SATURATION LOGIC
# ==============================================================================
def compute_drfm_spoofing(f_0, target_dist, target_velocity, true_surge, sound_speed):
    """
    Digital Radio Frequency Memory (DRFM) acoustic decoy algorithm.
    Calculates the spoofed echo time delay Delta_tau and artificial Doppler shift Delta_f.
    """
    # Time Delay: False phantom target at distance d
    delta_tau = (2.0 * target_dist) / sound_speed

    # Artificial Doppler Shift compensating for decoy's true forward surge (u)
    delta_f = 2.0 * f_0 * ((target_velocity - true_surge) / sound_speed)

    return delta_tau, delta_f


# ==============================================================================
# STEP INTEGRATION (RUNGE-KUTTA 4TH ORDER)
# ==============================================================================
def state_derivatives(state, control, tau_disturbance, vbs_vol, rho, current_vel_ned=None, viscosity: float = REF_VISCOSITY):
    eta = state[0:6]
    nu = state[6:12]
    nu_r = compute_relative_velocity(eta, nu, current_vel_ned)

    # Kinematics
    eta_dot = compute_kinematics(eta, nu)

    # Actuator & Hydrodynamic forces
    tau_act = compute_actuator_forces(nu_r, control, rho)
    c_forces = compute_coriolis(nu, nu_r=nu_r, rho=rho)
    d_forces = compute_damping(nu_r, rho=rho, viscosity=viscosity)
    g_forces = compute_restoring_forces(eta, rho, vbs_vol)

    # Acceleration: M(rho) * nu_dot + C(nu, nu_r)*nu + D(nu_r)*nu_r + g(eta) = tau_act + tau_dist
    total_forces = tau_act + tau_disturbance - c_forces + d_forces - g_forces
    M_rho = get_mass_matrix(rho)
    nu_dot = np.linalg.solve(M_rho, total_forces)

    return np.concatenate((eta_dot, nu_dot))


def rk4_step(state, control, tau_dist, vbs_vol, rho, dt, current_vel_ned=None, viscosity: float = REF_VISCOSITY):
    k1 = state_derivatives(state, control, tau_dist, vbs_vol, rho, current_vel_ned, viscosity)
    k2 = state_derivatives(state + 0.5 * dt * k1, control, tau_dist, vbs_vol, rho, current_vel_ned, viscosity)
    k3 = state_derivatives(state + 0.5 * dt * k2, control, tau_dist, vbs_vol, rho, current_vel_ned, viscosity)
    k4 = state_derivatives(state + dt * k3, control, tau_dist, vbs_vol, rho, current_vel_ned, viscosity)
    
    new_state = state + (dt / 6.0) * (k1 + 2.0 * k2 + 2.0 * k3 + k4)
    # Clamp pitch angle away from singular gimbal lock (+/- 85 degrees)
    new_state[4] = np.clip(new_state[4], -np.radians(85.0), np.radians(85.0))
    # Wrap yaw angle psi into [-pi, pi] to prevent unbounded drift over long trajectories
    new_state[5] = (new_state[5] + np.pi) % (2.0 * np.pi) - np.pi
    return new_state

# ==============================================================================
# DATASET SYNTHESIS ENGINE
# ==============================================================================
def generate_sota_dataset(num_samples=100000, dt=0.05, output_format="both"):
    """
    Synthesizes a 100,000+ row dataset encompassing complete 6-DOF states,
    noisy sensor measurements, environmental ocean profiles, and DRFM acoustics.
    """
    print(f"Generating {num_samples} high-fidelity SOTA AUV samples (dt={dt}s)...")
    
    # State: [x, y, z, phi, theta, psi, u, v, w, p, q, r]
    state = np.zeros(12)
    state[2] = 25.0  # Initial depth = 25m
    vbs_volume = 0.0 # Neutral bladder displacement
    
    # Internal actuator memory for smooth continuous ramps (prevents discrete step jumps)
    aft_rpm = 400.0
    lat_thrust = 0.0
    fins = np.zeros(4)
    vbs_target = 0.0
    
    # 1st-Order Gauss-Markov Ocean Disturbance Model (tau_d)
    tau_dist = np.zeros(6)
    dist_decay = 0.985
    
    # Output arrays
    cols = [
        # Ground Truth State (x_k)
        'pos_x', 'pos_y', 'pos_z', 'rot_phi', 'rot_theta', 'rot_psi',
        'vel_u', 'vel_v', 'vel_w', 'rate_p', 'rate_q', 'rate_r',
        # Environmental Variables (CTD)
        'env_T', 'env_S', 'env_rho', 'env_sound_c',
        # VBS State
        'vbs_bladder_vol',
        # Actuation Commands (u_k)
        'cmd_aft_rpm', 'cmd_lat_thrust', 'cmd_fin1', 'cmd_fin2', 'cmd_fin3', 'cmd_fin4',
        # Real Environmental Disturbances hitting hull (tau_d)
        'tau_dist_X', 'tau_dist_Y', 'tau_dist_Z', 'tau_dist_K', 'tau_dist_M', 'tau_dist_N',
        # Acoustic Decoy DRFM Telemetry
        'drfm_ping_f0', 'drfm_false_dist', 'drfm_false_speed', 'drfm_delta_tau', 'drfm_delta_f',
        # Corrupted Sensor Measurements for UKF Training (y_k)
        'sens_pos_z', 'sens_phi', 'sens_theta', 'sens_psi',
        'sens_vel_u', 'sens_vel_v', 'sens_vel_w', 'sens_p', 'sens_q', 'sens_r',
        # Resulting Next State (x_k+1)
        'next_pos_x', 'next_pos_y', 'next_pos_z', 'next_rot_phi', 'next_rot_theta', 'next_rot_psi',
        'next_vel_u', 'next_vel_v', 'next_vel_w', 'next_rate_p', 'next_rate_q', 'next_rate_r'
    ]
    
    chunk_size = 10000
    num_chunks = num_samples // chunk_size
    csv_file = "sota_auv_dataset.csv"
    h5_file = "sota_auv_dataset.h5"
    
    # Reset files
    if os.path.exists(csv_file): os.remove(csv_file)
    if os.path.exists(h5_file): os.remove(h5_file)
    
    if output_format in ["h5", "both"]:
        h5_f = h5py.File(h5_file, 'w')
        dset = h5_f.create_dataset('dataset', shape=(num_samples, len(cols)), dtype='float32')
    
    total_logged = 0
    pbar = tqdm(total=num_samples, desc="Computing Fossen Hydrodynamics")
    
    for chunk_idx in range(num_chunks):
        chunk_data = np.zeros((chunk_size, len(cols)), dtype=np.float32)
        
        for i in range(chunk_size):
            # 1. Update Environmental CTD parameters based on current depth
            depth = max(state[2], 0.1)
            T, S, rho, c = sample_ocean_environment(depth)
            
            # 2. Smoothly Randomize Actuation Commands (Random walk)
            aft_rpm += np.random.normal(0, 30.0)
            aft_rpm = np.clip(aft_rpm, -500.0, MAX_AFT_RPM)
            
            lat_thrust += np.random.normal(0, 4.0)
            lat_thrust = np.clip(lat_thrust, -MAX_LAT_THRUST, MAX_LAT_THRUST)
            
            fins += np.random.normal(0, np.radians(2.0), 4)
            fins = np.clip(fins, -MAX_FIN_ANGLE, MAX_FIN_ANGLE)
            
            # VBS rate limits
            if i % 20 == 0: # Change target volume periodically
                vbs_target = np.random.uniform(-VBS_MAX_DELTA_VOL, VBS_MAX_DELTA_VOL)
            vbs_err = vbs_target - vbs_volume
            vbs_volume += np.clip(vbs_err, -VBS_PUMP_RATE * dt, VBS_PUMP_RATE * dt)
            
            control_input = [aft_rpm, lat_thrust, fins[0], fins[1], fins[2], fins[3]]
            
            # 3. Dynamic Ocean Disturbance Evolution (Gauss-Markov process)
            dist_noise = np.random.normal(0, [15.0, 15.0, 10.0, 1.0, 4.0, 4.0])
            tau_dist = dist_decay * tau_dist + np.sqrt(1 - dist_decay**2) * dist_noise
            
            # 4. Integrate 6-DOF Plant Forward to t + dt (x_k+1)
            next_state = rk4_step(state, control_input, tau_dist, vbs_volume, rho, dt)
            
            # Boundary reset if vehicle ascends above surface or exceeds 500m
            if next_state[2] < 1.0 or next_state[2] > 480.0:
                next_state[2] = np.random.uniform(20.0, 100.0)
                next_state[6:12] = 0.0
            
            # 5. Acoustic Interception & Spoofing Calculation
            f_0 = np.random.uniform(12000.0, 38000.0)    # Sonar frequency (Hz)
            dist_phantom = np.random.uniform(400.0, 2500.0) # Phantom target distance (m)
            v_phantom = np.random.uniform(-10.0, 10.0)      # Phantom target velocity (m/s)
            delta_tau, delta_f = compute_drfm_spoofing(f_0, dist_phantom, v_phantom, state[6], c)
            
            # 6. Synthesize Noisy Sensor Measurements (for UKF training)
            sens_depth = state[2] + np.random.normal(0, 0.08)
            sens_euler = state[3:6] + np.random.normal(0, np.radians(0.4), 3)
            sens_vel   = state[6:9] + np.random.normal(0, 0.03, 3) # DVL noise
            sens_rates = state[9:12] + np.random.normal(0, np.radians(0.2), 3) # Gyro noise
            
            # 7. Pack Full Tuple
            chunk_data[i] = np.concatenate((
                state,                                       # 12 items
                [T, S, rho, c],                              # 4 items
                [vbs_volume],                                # 1 item
                control_input,                               # 6 items
                tau_dist,                                    # 6 items
                [f_0, dist_phantom, v_phantom, delta_tau, delta_f], # 5 items
                [sens_depth], sens_euler, sens_vel, sens_rates,     # 10 items
                next_state                                   # 12 items
            ))
            
            state = next_state
        
        # Write chunks to disk
        if output_format in ["csv", "both"]:
            df_chunk = pd.DataFrame(chunk_data, columns=cols)
            df_chunk.to_csv(csv_file, mode='a', header=(chunk_idx == 0), index=False)
            
        if output_format in ["h5", "both"]:
            start_row = chunk_idx * chunk_size
            dset[start_row : start_row + chunk_size, :] = chunk_data
            
        total_logged += chunk_size
        pbar.update(chunk_size)
        
    pbar.close()
    if output_format in ["h5", "both"]:
        h5_f.close()
        
    print(f"\nDataset Generation Complete.")
    print(f"Total Rows: {total_logged}")
    if output_format in ["csv", "both"]:
        print(f"Generated CSV: {os.path.abspath(csv_file)} (Size: ~{os.path.getsize(csv_file)/(1024*1024):.1f} MB)")
    if output_format in ["h5", "both"]:
        print(f"Generated HDF5: {os.path.abspath(h5_file)} (Size: ~{os.path.getsize(h5_file)/(1024*1024):.1f} MB)")

if __name__ == "__main__":
    generate_sota_dataset(num_samples=250000, dt=0.05, output_format="both")