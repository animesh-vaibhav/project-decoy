# Fossen 6-DOF Model Parameters (`backend/models/fossen/PARAMETERS.md`)

All parameters below are defined in [parameters.py](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/backend/decoy_backend/configuration/parameters.py) and [propulsion.py](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/backend/decoy_backend/physics/propulsion.py).

## 1. Rigid-Body & Hydrostatic Parameters
| Name | Meaning | Units | Default Value | Validated Range | Source | Used In | Mutability |
| :--- | :--- | :--- | :--- | :--- | :--- | :--- | :--- |
| `GRAVITY` | Gravitational acceleration | m/s² | `9.80665` | Fixed | CODATA standard | `fossen_dynamics.py`, `do_mpc_controller.py` | Fixed |
| `MASS_DRY` | Vehicle dry mass | kg | `165.0` | `165.0` (preserved) | Vehicle CAD/mass spec | `fossen_dynamics.py`, `ukf_observer.py` | Fixed |
| `VOLUME_BASE` | Nominal displaced volume | m³ | `0.161` | `0.161` | Hull displacement spec | `fossen_dynamics.py`, `do_mpc_controller.py` | Fixed |
| `LENGTH` | Overall hull length | m | `2.5` | `2.5` | Hull geometry | `compute_wave_velocity_and_forces` | Fixed |
| `DIAMETER` | Cylindrical hull diameter | m | `0.32` | `0.32` | Hull geometry | `parameters.py`, `fossen_dynamics.py` | Fixed |
| `Z_G` | CG vertical offset (+down) | m | `0.025` | `0.025` | Mass distribution | `get_mass_matrix`, `compute_coriolis`, `compute_restoring_forces` | Fixed |
| `Z_B` | CB vertical offset (+down) | m | `-0.015` | `-0.015` | Buoyancy geometry | `compute_restoring_forces` | Fixed |
| `I_XX`, `I_YY`, `I_ZZ` | Rigid-body principal inertias | kg·m² | `0.85`, `9.20`, `9.20` | Fixed | CAD inertia tensor | `get_mass_matrix`, `compute_coriolis` | Fixed |

## 2. Hydrodynamic Added Mass & Damping Parameters
| Name | Meaning | Units | Default Value | Validated Range | Source | Used In | Mutability |
| :--- | :--- | :--- | :--- | :--- | :--- | :--- | :--- |
| `X_u_dot` | Surge added mass | kg | `-12.0` | Fixed | SNAME slender-body | `get_mass_matrix`, `compute_coriolis` | Fixed |
| `Y_v_dot`, `Z_w_dot` | Sway & heave added mass | kg | `-85.0`, `-85.0` | Fixed | SNAME cylinder added mass | `get_mass_matrix`, `compute_coriolis` | Fixed |
| `K_p_dot`, `M_q_dot`, `N_r_dot` | Roll, pitch, yaw added inertia | kg·m² | `-0.15`, `-6.50`, `-6.50` | Fixed | SNAME hydrodynamic | `get_mass_matrix`, `compute_coriolis` | Fixed |
| `D_LIN` | Linear skin-friction damping | [N/(m/s), N·m/(rad/s)] | `[12, 35, 35, 0.4, 4.5, 4.5]` | Scaled by $\mu/\mu_0$ | Empirical calibration | `compute_damping` | Fixed (env-scaled) |
| `D_QUAD` | Quadratic pressure drag | [N/(m/s)², N·m/(rad/s)²] | `[28, 130, 130, 1.2, 18, 18]` | Scaled by $\rho/\rho_0$ | Empirical calibration | `compute_damping` | Fixed (env-scaled) |

## 3. Propulsion, Fins & VBS Parameters
| Name | Meaning | Units | Default Value | Validated Range | Source | Used In | Mutability |
| :--- | :--- | :--- | :--- | :--- | :--- | :--- | :--- |
| `MAX_AFT_RPM` | Max aft axial motor speed | RPM | `2500.0` | `[-2500, 2500]` | Propulsion spec | `estimate_aft_rpm_from_surge`, `allocate_actuators` | Fixed limit |
| `MAX_LAT_THRUST` | Max tunnel thruster force | N | `75.0` | `[-75, 75]` | Tunnel thruster spec | `allocate_actuators`, `pinn_onnx_runtime.py` | Fixed limit |
| `SIDE_FAN_PER_UNIT_MAX` | Max thrust per ducted bay (×8) | N | `52.0` | `[-52, 52]` | 8-fan ducted array | `allocate_actuators` | Fixed limit |
| `SIDE_FAN_MAX_RPM` | Max RPM per side ducted fan | RPM | `2100.0` | `[-2100, 2100]` | Fan motor curve | `allocate_actuators` | Fixed limit |
| `SIDE_FAN_X_FWD` / `AFT` | Axial ring x-offsets | m | `+0.42` / `-0.42` | Fixed geometry | Hull CAD layout | `propulsion.py` | Fixed |
| `BAY_YZ_OFFSET` | Circumferential y/z offset ($45^\circ$) | m | `0.215` | Fixed geometry | Hull CAD layout | `propulsion.py` | Fixed |
| `VBS_MAX_DELTA_VOL` | Max VBS bladder displacement | m³ | `0.005` | `[-0.005, 0.005]` | VBS tank spec | `do_mpc_controller.py` | Fixed limit |
| `VBS_PUMP_RATE` | VBS fill/drain rate | m³/s | `0.0005` | `[0, 0.0005]` | Pump flow spec | `do_mpc_controller.py` | Fixed limit |
| `MAX_FIN_ANGLE` | X-stern fin deflection limit | rad | `radians(25.0)` | `[-25°, +25°]` | Fin actuator stops | `allocate_actuators` | Fixed limit |

## 4. Environment, Simulation & Observer Parameters
| Name | Meaning | Units | Default Value | Validated Range | Source | Used In | Mutability |
| :--- | :--- | :--- | :--- | :--- | :--- | :--- | :--- |
| `dt` | Fixed simulation & RK4 step | s | `0.05` | `0.05` (20 Hz) | Real-time architecture | `AUVSimulationBackend` | Configurable |
| `REF_TEMP_C` / `temperature` | Water temperature | °C | `15.0` | `[0.0, 35.0]` | CTD / UI slider | `math_utils.py`, `backend.py` | Configurable |
| `REF_SALINITY_PSU` / `salinity` | Practical salinity | PSU | `35.0` | `[28.0, 42.0]` | CTD / UI slider | `math_utils.py`, `backend.py` | Configurable |
| `REF_RHO` | Reference seawater density | kg/m³ | `1025.0` | Derived `[1015..1035]` | Ocean EOS | `get_mass_matrix`, `compute_damping` | Estimated/Derived |
| `wave_height`, `wave_period`, `wave_dir_deg` | Airy sea-state parameters | m, s, deg | `0.6`, `6.5`, `45.0` | `H in [0, 5]`, `T in [1.5, 20]` | Airy linear wave theory | `compute_wave_velocity_and_forces` | Configurable |
| `current_vel_ned` | Ocean current velocity (NED) | m/s | `[0, 0, 0]` | `0..2.5` m/s | UI current controls | `backend.py` | Configurable |
| `ndo_gain` | NDO observer diagonal gain | 1/s | `diag([1.35, 1.35, 1.40, 1.25, 1.25, 1.25])` | Tuned against 10 Hz wave aliasing | V4.4 storm idle calibration | `disturbance_observer.py` | Fixed (calibrated) |
| `SEABED_CLEARANCE_M` | Hull + bottom skeg ground contact offset | m | `0.17` | `0.17` | `0.5*DIAMETER + 0.01` | `backend.py` | Fixed |
