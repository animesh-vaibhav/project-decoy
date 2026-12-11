"""Centralized physical, propulsion, sensor, navigation, and network constants.

Every constant in this module uses explicit SI units and the NED (North-East-Down)
body/world coordinate convention unless documented otherwise:
  - World frame (NED): +X = North (m), +Y = East (m), +Z = Down/Depth (m).
  - Body frame: +X = Bow/Surge, +Y = Starboard/Sway, +Z = Keel/Heave.
  - Euler angles: [roll (phi), pitch (theta), yaw (psi)] in radians (ZYX convention).
"""

from __future__ import annotations

import os
import numpy as np

# ---------------------------------------------------------------------------
# Filesystem paths (resolved relative to repository root; never hard-coded)
# ---------------------------------------------------------------------------
_CONFIG_DIR = os.path.dirname(os.path.abspath(__file__))
_PACKAGE_DIR = os.path.dirname(_CONFIG_DIR)
BACKEND_DIR = os.path.dirname(_PACKAGE_DIR)
PROJECT_ROOT = os.path.dirname(BACKEND_DIR)

MODELS_DIR = os.path.join(BACKEND_DIR, "models")
PINN_MODEL_DIR = os.path.join(MODELS_DIR, "pinn_onnx")
DATASETS_DIR = os.path.join(PROJECT_ROOT, "datasets")

# Active ONNX model (Conditioned PINN v2) with v1 baseline fallback.
# Note: External-data filenames (*.onnx.data) are embedded inside the ONNX graph
# and must stay beside their matching .onnx files under their original names.
DEFAULT_CANDIDATE_ONNX = os.path.join(PINN_MODEL_DIR, "sota_pinn_nndo_v2.onnx")
DEFAULT_BASELINE_ONNX = os.path.join(PINN_MODEL_DIR, "v1_baseline", "sota_pinn_nndo.onnx")
# Legacy root fallback in case a test or script is invoked mid-migration.
_LEGACY_CANDIDATE_ONNX = os.path.join(PROJECT_ROOT, "sota_pinn_nndo_v2.onnx")
_LEGACY_BASELINE_ONNX = os.path.join(PROJECT_ROOT, "sota_pinn_nndo.onnx")

if os.path.exists(DEFAULT_CANDIDATE_ONNX):
    DEFAULT_ONNX_PATH = DEFAULT_CANDIDATE_ONNX
elif os.path.exists(DEFAULT_BASELINE_ONNX):
    DEFAULT_ONNX_PATH = DEFAULT_BASELINE_ONNX
elif os.path.exists(_LEGACY_CANDIDATE_ONNX):
    DEFAULT_ONNX_PATH = _LEGACY_CANDIDATE_ONNX
else:
    DEFAULT_ONNX_PATH = _LEGACY_BASELINE_ONNX

# ---------------------------------------------------------------------------
# UDP communication ports (localhost loopback between Python and Unity)
# ---------------------------------------------------------------------------
UDP_IP = "127.0.0.1"
UDP_PORT_RECEIVE = 5005   # Python listens for Unity UI JSON command packets
UDP_PORT_SEND = 5006      # Python sends 42-float (168-byte) primary telemetry
UDP_PORT_SEND_EXT = 5007  # Python sends 14-float (56-byte) extended nav/fan telemetry

# ---------------------------------------------------------------------------
# Environmental reference properties & physical constants
# ---------------------------------------------------------------------------
GRAVITY = 9.80665          # Standard gravitational acceleration (m/s^2)
REF_RHO = 1025.0           # Reference seawater density (kg/m^3)
REF_TEMP_C = 15.0          # Reference water temperature (deg C)
REF_SALINITY_PSU = 35.0    # Reference practical salinity (PSU)

# ---------------------------------------------------------------------------
# Rigid-body vehicle geometry & inertial properties (Fossen 6-DOF plant)
# ---------------------------------------------------------------------------
MASS_DRY = 165.0           # Dry vehicle mass (kg); preserved across propulsion upgrades
VOLUME_BASE = 0.161        # Nominal displaced hull volume (m^3); near-neutral at 1025 kg/m^3
LENGTH = 2.5               # Total hull length (m)
DIAMETER = 0.32            # Hull outer diameter (m)
HULL_RADIUS_M = 0.5 * DIAMETER       # 0.16 m cylindrical half-height
SEABED_CLEARANCE_M = HULL_RADIUS_M + 0.01  # 0.17 m hull radius + bottom skeg margin

# Center of Gravity (CG) and Center of Buoyancy (CB) offsets along body +Z (downward)
# Z_G > Z_B creates a passive righting pendulum moment (metacentric stability).
Z_G = 0.025                # CG located 25 mm below hull centerline (m)
Z_B = -0.015               # CB located 15 mm above hull centerline (m)
R_CG_BODY = np.array([0.0, 0.0, Z_G], dtype=np.float64)

# Rigid-body moments of inertia about body origin (kg*m^2)
I_XX = 0.85
I_YY = 9.20
I_ZZ = 9.20

# Added mass coefficients in SNAME hydrodynamic notation (negative signs follow Fossen convention)
X_u_dot = -12.0            # Surge added mass (kg)
Y_v_dot = -85.0            # Sway added mass (kg)
Z_w_dot = -85.0            # Heave added mass (kg)
K_p_dot = -0.15            # Roll added inertia (kg*m^2)
M_q_dot = -6.50            # Pitch added inertia (kg*m^2)
N_r_dot = -6.50            # Yaw added inertia (kg*m^2)

# Hydrodynamic damping: linear skin-friction & quadratic pressure drag
# Axis order: [Surge u, Sway v, Heave w, Roll p, Pitch q, Yaw r]
D_LIN = np.array([12.0, 35.0, 35.0, 0.40, 4.50, 4.50], dtype=np.float64)
D_QUAD = np.array([28.0, 130.0, 130.0, 1.20, 18.0, 18.0], dtype=np.float64)

# ---------------------------------------------------------------------------
# Propulsion, X-stern fins, and Variable Buoyancy System (VBS) limits
# ---------------------------------------------------------------------------
MAX_AFT_RPM = 2500.0            # Main aft brushless DC motor (~1031 N max surge at zero slip)
MAX_LAT_THRUST = 75.0           # Flush bow/mid tunnel thruster force limit (N)
SIDE_FAN_CANT_DEG = 45.0        # 4 circumferential bays at 45/135/225/315 deg
SIDE_FAN_PER_UNIT_MAX = 52.0    # 52 N per ducted fan x 8 = symmetric 294.2 N Sway / Heave
SIDE_FAN_MAX_THRUST = 294.2
SIDE_FAN_MAX_RPM = 2100.0
VERT_FAN_PER_UNIT_MAX = SIDE_FAN_PER_UNIT_MAX

SIDE_FAN_X_FWD = 0.42           # Forward circumferential thruster ring x-offset (m)
SIDE_FAN_X_AFT = -0.42          # Aft circumferential thruster ring x-offset (m)
BAY_YZ_OFFSET = 0.215           # |y|=|z|=0.215 m -> radial distance 0.304 m at 45 deg
VERT_FAN_Y_OFFSET = BAY_YZ_OFFSET
VERT_FAN_Z_OFFSET = BAY_YZ_OFFSET

VBS_MAX_DELTA_VOL = 0.005       # Maximum VBS bladder volume shift (+/-5 L in m^3)
VBS_PUMP_RATE = 0.0005          # VBS pump volumetric rate (m^3/s)
MAX_FIN_ANGLE = float(np.radians(25.0))  # X-stern control surface deflection limit (rad)

# ---------------------------------------------------------------------------
# Sensor noise, UKF indices, and operational scene obstacle layouts
# ---------------------------------------------------------------------------
# 1-sigma measurement noise across 12-DOF state:
# [x(m), y(m), z(m), phi(rad), theta(rad), psi(rad), u(m/s), v(m/s), w(m/s), p(rad/s), q(rad/s), r(rad/s)]
SENSOR_NOISE_STD = np.array(
    [0.05, 0.05, 0.02, 0.005, 0.005, 0.005, 0.015, 0.015, 0.015, 0.004, 0.004, 0.004],
    dtype=np.float64,
)
ANGLE_INDICES = (3, 4, 5)

# Operational map XY boundary (+/-26 m) and seabed obstacle landmarks: (N_x, E_y, radius_m)
MAP_BOUND_XY = 26.0
COASTAL_ROCKS = ((5.4, -6.2, 1.45), (8.2, 7.4, 1.45), (-4.8, -10.5, 1.55), (-7.2, 5.8, 1.45), (2.8, 13.2, 1.45))
NORMAL_ROCKS = ((8.8, -5.5, 1.8), (-7.5, 7.2, 1.8), (4.2, 12.0, 1.7), (-9.5, -6.5, 1.8))
DEEP_ROCKS = ((7.5, 0.0, 2.0), (-5.2, 6.8, 2.0), (-6.8, -6.4, 2.0), (2.4, -10.2, 1.8), (10.5, 8.5, 2.0))
