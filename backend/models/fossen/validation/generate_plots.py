"""Reproducible validation, parameter-interaction sweeps, and plots for the Fossen 6-DOF model.

Outputs into:
  - results/fossen_validation_results.json
  - tables/fossen_validation_metrics.csv
  - tables/fossen_sweep_summary.csv
  - figures/fig01..fig08_*.png
"""

from __future__ import annotations

import csv
import datetime
import json
import os
import sys
import time

import matplotlib
matplotlib.use("Agg")
import matplotlib.pyplot as plt
import numpy as np
from scipy.stats import qmc

_VAL_DIR = os.path.dirname(os.path.abspath(__file__))
_FOSSEN_DIR = os.path.dirname(_VAL_DIR)
_BACKEND_DIR = os.path.dirname(os.path.dirname(_FOSSEN_DIR))
if _BACKEND_DIR not in sys.path:
    sys.path.insert(0, _BACKEND_DIR)

from decoy_backend.physics import fossen_dynamics as fossen
from decoy_backend.physics import math_utils
from decoy_backend.simulation.backend import AUVSimulationBackend

FIG_DIR = os.path.join(_VAL_DIR, "figures")
TBL_DIR = os.path.join(_VAL_DIR, "tables")
RES_DIR = os.path.join(_VAL_DIR, "results")
for _d in (FIG_DIR, TBL_DIR, RES_DIR):
    os.makedirs(_d, exist_ok=True)


def run_fossen_validation() -> dict:
    t_start = time.perf_counter()
    np.random.seed(42)

    # 1. Closed-loop 3D waypoint transit with ocean current + waves (Fossen mode)
    be_traj = AUVSimulationBackend(dt=0.05, controller_mode="fossen", enable_onnx_diag=False)
    be_traj.apply_ui_payload({
        "seabed_depth_m": 75.0,
        "init_z": 50.0,
        "target_x": 14.0,
        "target_y": -10.0,
        "target_z": 40.0,
        "current_vx": -0.55,
        "current_vy": 0.35,
        "wave_height": 0.9,
        "wave_period": 6.5,
        "dist_force_x": 18.0,
        "dist_force_y": -12.0,
    })
    steps_traj = 420
    pos_hist = np.zeros((steps_traj, 3))
    vel_hist = np.zeros((steps_traj, 3))
    ang_hist = np.zeros((steps_traj, 3))
    rate_hist = np.zeros((steps_traj, 3))
    tau_hist = np.zeros((steps_traj, 6))
    ndo_hist = np.zeros((steps_traj, 3))
    des_hist = np.zeros((steps_traj, 3))

    for k in range(steps_traj):
        be_traj.step(add_sensor_noise=False)
        pos_hist[k] = be_traj.current_x[0:3]
        ang_hist[k] = np.rad2deg(be_traj.current_x[3:6])
        vel_hist[k] = be_traj.current_x[6:9]
        rate_hist[k] = np.rad2deg(be_traj.current_x[9:12])
        tau_hist[k] = be_traj.last_tau_cmd
        ndo_hist[k] = be_traj.tau_d_hat[0:3]
        des_hist[k] = be_traj.target_state[0:3]

    t_traj = np.arange(steps_traj) * 0.05
    traj_final_err_m = float(np.linalg.norm(pos_hist[-1] - des_hist[-1]))
    pos_err_norm = np.linalg.norm(pos_hist - des_hist, axis=1)
    # Settling time to stay within 0.75 m of target
    unsettled = np.where(pos_err_norm > 0.75)[0]
    settling_time_s = float((unsettled[-1] + 1) * 0.05) if len(unsettled) > 0 and unsettled[-1] < steps_traj - 1 else float(t_traj[-1])

    # Fig 1: 3D trajectory, position, velocity & Euler angles vs time
    fig = plt.figure(figsize=(14, 9), dpi=130)
    ax3d = fig.add_subplot(2, 2, 1, projection="3d")
    ax3d.plot(pos_hist[:, 1], pos_hist[:, 0], -pos_hist[:, 2], color="#0F4C81", lw=2.0, label="Actual Fossen Trajectory")
    ax3d.scatter([0.0], [0.0], [-50.0], color="#16A34A", s=50, label="Start (0, 0, -50 m)")
    ax3d.scatter([-10.0], [14.0], [-40.0], color="#DC2626", marker="*", s=110, label="Target (-10, 14, -40 m)")
    ax3d.set_title("3D AUV Trajectory (Fossen 6-DOF Closed-Loop)")
    ax3d.set_xlabel("East Y (m)")
    ax3d.set_ylabel("North X (m)")
    ax3d.set_zlabel("Elevation -Z (m)")
    ax3d.legend(fontsize=8)

    ax1 = fig.add_subplot(2, 2, 2)
    ax1.plot(t_traj, pos_hist[:, 0], label="North X (m)", color="#1D4ED8")
    ax1.plot(t_traj, pos_hist[:, 1], label="East Y (m)", color="#0F766E")
    ax1.plot(t_traj, pos_hist[:, 2], label="Depth Z (m)", color="#7C3AED")
    ax1.axhline(14.0, ls="--", color="#1D4ED8", alpha=0.4)
    ax1.axhline(-10.0, ls="--", color="#0F766E", alpha=0.4)
    ax1.axhline(40.0, ls="--", color="#7C3AED", alpha=0.4)
    ax1.set_title("NED Position vs Time (Current + Waves)")
    ax1.set_xlabel("Time (s)")
    ax1.set_ylabel("Position / Depth (m)")
    ax1.legend(fontsize=8)
    ax1.grid(True, alpha=0.25)

    ax2 = fig.add_subplot(2, 2, 3)
    ax2.plot(t_traj, vel_hist[:, 0], label="Surge u (m/s)", color="#0284C7")
    ax2.plot(t_traj, vel_hist[:, 1], label="Sway v (m/s)", color="#059669")
    ax2.plot(t_traj, vel_hist[:, 2], label="Heave w (m/s)", color="#D97706")
    ax2.set_title("Body Linear Velocities vs Time")
    ax2.set_xlabel("Time (s)")
    ax2.set_ylabel("Velocity (m/s)")
    ax2.legend(fontsize=8)
    ax2.grid(True, alpha=0.25)

    ax3 = fig.add_subplot(2, 2, 4)
    ax3.plot(t_traj, ang_hist[:, 0], label="Roll phi (deg)", color="#475569")
    ax3.plot(t_traj, ang_hist[:, 1], label="Pitch theta (deg)", color="#2563EB")
    ax3.plot(t_traj, ang_hist[:, 2], label="Yaw psi (deg)", color="#0F766E")
    ax3.set_title("Euler Attitude (Roll / Pitch / Yaw) vs Time")
    ax3.set_xlabel("Time (s)")
    ax3.set_ylabel("Angle (deg)")
    ax3.legend(fontsize=8)
    ax3.grid(True, alpha=0.25)

    fig.suptitle("Fossen 6-DOF Closed-Loop Trajectory & State Response (Target=[14,-10,40] m)", fontsize=13, fontweight="bold")
    fig.tight_layout()
    fig.savefig(os.path.join(FIG_DIR, "fig01_fossen_3d_trajectory_and_states.png"))
    plt.close(fig)

    # Fig 2: Forces, Moments, and NDO Disturbance Rejection
    fig, axes = plt.subplots(2, 2, figsize=(13, 8.5), dpi=130)
    axes[0, 0].plot(t_traj, tau_hist[:, 0], label="Surge tau_X (N)", color="#1D4ED8")
    axes[0, 0].plot(t_traj, tau_hist[:, 1], label="Sway tau_Y (N)", color="#0F766E")
    axes[0, 0].plot(t_traj, tau_hist[:, 2], label="Heave tau_Z (N)", color="#64748B")
    axes[0, 0].set_title("Commanded Control Forces vs Time")
    axes[0, 0].set_xlabel("Time (s)")
    axes[0, 0].set_ylabel("Force (N)")
    axes[0, 0].legend(fontsize=8)
    axes[0, 0].grid(True, alpha=0.25)

    axes[0, 1].plot(t_traj, tau_hist[:, 3], label="Roll K (N*m)", color="#475569")
    axes[0, 1].plot(t_traj, tau_hist[:, 4], label="Pitch M (N*m)", color="#2563EB")
    axes[0, 1].plot(t_traj, tau_hist[:, 5], label="Yaw N (N*m)", color="#0D9488")
    axes[0, 1].set_title("Commanded Control Moments vs Time")
    axes[0, 1].set_xlabel("Time (s)")
    axes[0, 1].set_ylabel("Moment (N*m)")
    axes[0, 1].legend(fontsize=8)
    axes[0, 1].grid(True, alpha=0.25)

    axes[1, 0].plot(t_traj, ndo_hist[:, 0], label="NDO tau_dX_hat (N)", color="#1D4ED8")
    axes[1, 0].plot(t_traj, ndo_hist[:, 1], label="NDO tau_dY_hat (N)", color="#0F766E")
    axes[1, 0].axhline(18.0, ls="--", color="#1D4ED8", alpha=0.5, label="Injected dist_X=18 N")
    axes[1, 0].axhline(-12.0, ls="--", color="#0F766E", alpha=0.5, label="Injected dist_Y=-12 N")
    axes[1, 0].set_title("NDO Disturbance Estimation Under Current + Waves")
    axes[1, 0].set_xlabel("Time (s)")
    axes[1, 0].set_ylabel("Estimated Disturbance (N)")
    axes[1, 0].legend(fontsize=8)
    axes[1, 0].grid(True, alpha=0.25)

    axes[1, 1].plot(t_traj, rate_hist[:, 0], label="p (deg/s)", color="#475569")
    axes[1, 1].plot(t_traj, rate_hist[:, 1], label="q (deg/s)", color="#2563EB")
    axes[1, 1].plot(t_traj, rate_hist[:, 2], label="r (deg/s)", color="#0D9488")
    axes[1, 1].set_title("Body Angular Rates vs Time")
    axes[1, 1].set_xlabel("Time (s)")
    axes[1, 1].set_ylabel("Angular Rate (deg/s)")
    axes[1, 1].legend(fontsize=8)
    axes[1, 1].grid(True, alpha=0.25)

    fig.suptitle("Fossen Wrench Allocation, NDO Disturbance Tracking & Angular Rates", fontsize=13, fontweight="bold")
    fig.tight_layout()
    fig.savefig(os.path.join(FIG_DIR, "fig02_fossen_forces_moments_and_disturbances.png"))
    plt.close(fig)

    # 2. Step response (50m -> 14m climb) + Vertical Sonar-Up (+90 deg) + Calm Equilibrium
    be_climb = AUVSimulationBackend(dt=0.05, controller_mode="fossen", enable_onnx_diag=False)
    be_climb.apply_ui_payload({"seabed_depth_m": 120.0, "wave_height": 0.0, "target_z": 14.0})
    z_tr, tz_tr = [], []
    for _ in range(600):
        be_climb.step(add_sensor_noise=False)
        z_tr.append(float(be_climb.current_x[2]))
        tz_tr.append(float(be_climb.last_tau_cmd[2]))
    z_arr = np.array(z_tr)
    climb_overshoot_m = float(max(0.0, 14.0 - np.min(z_arr)))
    climb_final_err_m = float(abs(z_arr[-1] - 14.0))

    be_sonar = AUVSimulationBackend(dt=0.05, controller_mode="fossen", enable_onnx_diag=False)
    be_sonar.apply_ui_payload({"init_z": 20.0, "target_z": 20.0, "vertical_sonar_mode": True, "wave_height": 0.0})
    pitch_sonar, z_sonar = [], []
    for _ in range(320):
        be_sonar.step(add_sensor_noise=False)
        R = math_utils.quat_to_rot(be_sonar.q_bn)
        pitch_sonar.append(float(np.rad2deg(np.arcsin(np.clip(-R[2, 0], -1.0, 1.0)))))
        z_sonar.append(float(be_sonar.current_x[2]))

    be_eq = AUVSimulationBackend(dt=0.05, controller_mode="fossen", enable_onnx_diag=False)
    be_eq.wave_height = 0.0
    for _ in range(200):
        be_eq.step(add_sensor_noise=False)
    calm_eq_pos_err_m = float(np.linalg.norm(be_eq.current_x[0:3] - np.array([0.0, 0.0, 50.0])))
    calm_eq_vel_norm = float(np.linalg.norm(be_eq.current_x[6:12]))

    fig, axes = plt.subplots(1, 3, figsize=(15, 4.6), dpi=130)
    tc = np.arange(len(z_arr)) * 0.05
    axes[0].plot(tc, z_arr, color="#1D4ED8", lw=1.8, label="Depth Z (m)")
    axes[0].axhline(14.0, ls="--", color="#16A34A", lw=1.1, label="Target 14 m")
    ax0r = axes[0].twinx()
    ax0r.plot(tc, tz_tr, color="#64748B", lw=1.0, alpha=0.75, label="Heave tau_Z (N)")
    axes[0].set_title(f"Vertical Climb Step (Overshoot={climb_overshoot_m:.3f} m)")
    axes[0].set_xlabel("Time (s)")
    axes[0].set_ylabel("Depth Z (m)", color="#1D4ED8")
    ax0r.set_ylabel("Heave Force (N)", color="#64748B")
    axes[0].grid(True, alpha=0.25)

    ts = np.arange(len(pitch_sonar)) * 0.05
    axes[1].plot(ts, pitch_sonar, color="#0F766E", lw=1.8, label="Zenith Pitch (deg)")
    axes[1].axhline(90.0, ls="--", color="#334155", lw=1.0, label="+90 deg Target")
    axes[1].set_title("Vertical Sonar-Up (+90 deg SO(3) Step)")
    axes[1].set_xlabel("Time (s)")
    axes[1].set_ylabel("Pitch (deg)")
    axes[1].legend(fontsize=8)
    axes[1].grid(True, alpha=0.25)

    # Coriolis energy conservation check across 200 random states
    rng = np.random.default_rng(42)
    cor_work = [abs(float(nu @ fossen.compute_coriolis(nu))) for nu in rng.normal(0.0, 1.5, size=(200, 6))]
    axes[2].hist(np.log10(np.maximum(cor_work, 1e-18)), bins=25, color="#334155", alpha=0.85)
    axes[2].set_title("Coriolis Skew Work log10(|nu^T C nu|)")
    axes[2].set_xlabel("log10(|Work|) (W)")
    axes[2].set_ylabel("Sample Count (N=200)")
    axes[2].grid(True, alpha=0.25)

    fig.suptitle("Fossen Step Response, Singularity-Free Vertical Mode & Energy Conservation", fontsize=13, fontweight="bold")
    fig.tight_layout()
    fig.savefig(os.path.join(FIG_DIR, "fig03_fossen_step_response_and_sonar_up.png"))
    plt.close(fig)

    # 3. Parameter interaction sweeps: Current x Wave (5x5), Seabed x Target (4x5), LHS (N=20), Temp damping sweep
    c_speeds = [0.0, 0.35, 0.70, 1.05, 1.35]
    w_heights = [0.0, 0.8, 1.6, 2.4, 3.2]
    err_grid = np.zeros((len(w_heights), len(c_speeds)))
    roll_grid = np.zeros((len(w_heights), len(c_speeds)))
    for r_i, wh in enumerate(w_heights):
        for c_i, cs in enumerate(c_speeds):
            be = AUVSimulationBackend(dt=0.05, controller_mode="fossen", enable_onnx_diag=False)
            be.apply_ui_payload({
                "seabed_depth_m": 11.0, "init_z": 4.5,
                "target_x": 10.0, "target_y": -6.0, "target_z": 4.5,
                "current_vx": -0.8 * cs, "current_vy": 0.6 * cs,
                "wave_height": wh, "wave_period": 5.5,
            })
            max_r = 0.0
            for _ in range(360):
                be.step(add_sensor_noise=True)
                max_r = max(max_r, abs(float(np.rad2deg(be.current_x[3]))))
            err_grid[r_i, c_i] = float(np.linalg.norm(be.current_x[0:3] - np.array([10.0, -6.0, 4.5])))
            roll_grid[r_i, c_i] = max_r

    sb_depths = [5.5, 11.0, 30.0, 75.0]
    tgt_zs = [2.0, 5.0, 15.0, 45.0, 80.0]
    clr_grid = np.zeros((len(sb_depths), len(tgt_zs)))
    for s_i, sb in enumerate(sb_depths):
        for t_i, tz in enumerate(tgt_zs):
            be = AUVSimulationBackend(dt=0.05, controller_mode="fossen", enable_onnx_diag=False)
            be.apply_ui_payload({"seabed_depth_m": sb, "init_z": min(4.0, sb - 1.5), "target_x": 8.0, "target_y": 4.0, "target_z": tz})
            min_clr = 999.0
            for _ in range(240):
                be.step(add_sensor_noise=True)
                min_clr = min(min_clr, float(be.evaluate_seabed_depth(be.current_x[0], be.current_x[1]) - be.current_x[2]))
            clr_grid[s_i, t_i] = min_clr

    sampler = qmc.LatinHypercube(d=5, seed=42)
    pts = qmc.scale(sampler.random(n=20), [2.0, 29.0, 0.0, 0.0, 12.0], [32.0, 41.0, 1.25, 2.8, 95.0])
    lhs_errs, lhs_rolls, lhs_rhos = [], [], []
    for T, S, cs, wh, sb in pts:
        be = AUVSimulationBackend(dt=0.05, controller_mode="fossen", enable_onnx_diag=False)
        tz = float(np.clip(0.5 * sb, 3.0, sb - 2.5))
        be.apply_ui_payload({
            "temperature": float(T), "salinity": float(S), "seabed_depth_m": float(sb),
            "init_z": tz, "target_x": 9.0, "target_y": -5.0, "target_z": tz,
            "current_vx": -0.75 * float(cs), "current_vy": 0.55 * float(cs), "wave_height": float(wh),
        })
        max_r_lhs = 0.0
        for _ in range(300):
            be.step(add_sensor_noise=True)
            max_r_lhs = max(max_r_lhs, abs(float(np.rad2deg(be.current_x[3]))))
        lhs_errs.append(float(np.linalg.norm(be.current_x[0:3] - be.target_state[0:3])))
        lhs_rolls.append(max_r_lhs)
        lhs_rhos.append(float(be.current_env[2]))

    temps = np.linspace(0.0, 35.0, 15)
    surge_drag = [abs(float(fossen.compute_damping(np.array([1.2, 0, 0, 0, 0, 0]), rho=math_utils.compute_seawater_density(t, 35.0, 50.0), viscosity=math_utils.compute_seawater_viscosity(t, 35.0))[0])) for t in temps]

    fig, axes = plt.subplots(2, 2, figsize=(13, 9), dpi=130)
    im1 = axes[0, 0].imshow(err_grid, origin="lower", cmap="viridis", aspect="auto")
    axes[0, 0].set_xticks(range(len(c_speeds)))
    axes[0, 0].set_xticklabels([f"{c:.2f}" for c in c_speeds])
    axes[0, 0].set_yticks(range(len(w_heights)))
    axes[0, 0].set_yticklabels([f"{w:.1f}" for w in w_heights])
    axes[0, 0].set_xlabel("Current Speed (m/s)")
    axes[0, 0].set_ylabel("Wave Height (m)")
    axes[0, 0].set_title("Shallow Storm End Pos Error (m, 11 m depth)")
    for i in range(len(w_heights)):
        for j in range(len(c_speeds)):
            axes[0, 0].text(j, i, f"{err_grid[i, j]:.2f}", ha="center", va="center", color="white", fontsize=8)
    fig.colorbar(im1, ax=axes[0, 0], fraction=0.046)

    im2 = axes[0, 1].imshow(clr_grid, origin="lower", cmap="YlGnBu", aspect="auto")
    axes[0, 1].set_xticks(range(len(tgt_zs)))
    axes[0, 1].set_xticklabels([f"{z:.0f}m" for z in tgt_zs])
    axes[0, 1].set_yticks(range(len(sb_depths)))
    axes[0, 1].set_yticklabels([f"{s:.1f}m" for s in sb_depths])
    axes[0, 1].set_xlabel("Requested Target Depth (m)")
    axes[0, 1].set_ylabel("Seabed Depth (m)")
    axes[0, 1].set_title("Min Seabed Clearance (m, > 0 Safe)")
    for i in range(len(sb_depths)):
        for j in range(len(tgt_zs)):
            axes[0, 1].text(j, i, f"{clr_grid[i, j]:.2f}", ha="center", va="center", color="black", fontsize=8)
    fig.colorbar(im2, ax=axes[0, 1], fraction=0.046)

    axes[1, 0].scatter(pts[:, 2], lhs_errs, c=pts[:, 3], cmap="plasma", s=55, edgecolors="k", lw=0.5)
    axes[1, 0].set_title(f"LHS N=20 Multi-Parameter Stress (max={max(lhs_errs):.2f} m)")
    axes[1, 0].set_xlabel("Current Speed (m/s)")
    axes[1, 0].set_ylabel("End Position Error (m)")
    axes[1, 0].grid(True, alpha=0.25)

    axes[1, 1].plot(temps, surge_drag, "o-", color="#0F4C81")
    axes[1, 1].set_title("Hydrodynamic Surge Drag Sensitivity vs Water Temp (u=1.2 m/s)")
    axes[1, 1].set_xlabel("Temperature (deg C)")
    axes[1, 1].set_ylabel("Surge Drag Magnitude |D_X| (N)")
    axes[1, 1].grid(True, alpha=0.25)

    fig.suptitle("Fossen 6-DOF Parameter Interaction Sweeps & Environmental Sensitivity", fontsize=13, fontweight="bold")
    fig.tight_layout()
    fig.savefig(os.path.join(FIG_DIR, "fig04_fossen_parameter_interactions_and_sweeps.png"))
    plt.close(fig)

    # 4. Numerical integration accuracy: dt=0.05 s & 0.025 s vs fine dt=0.005 s reference RK4
    def _integrate_open_loop(dt_step: float, horizon_s: float = 10.0) -> np.ndarray:
        n_steps = int(round(horizon_s / dt_step))
        st = np.array([0.0, 0.0, 25.0, 0.02, -0.02, 0.1, 0.5, 0.1, 0.0, 0.0, 0.0, 0.0], dtype=np.float64)
        ctrl = np.array([950.0, 12.0, 0.05, -0.03, 0.04, -0.02], dtype=np.float64)
        td = np.array([8.0, -5.0, 1.5, 0.2, -0.2, 0.4], dtype=np.float64)
        traj = [st.copy()]
        for _ in range(n_steps):
            st = fossen.rk4_step(st, ctrl, td, 0.0, 1025.0, dt_step)
            traj.append(st.copy())
        return np.array(traj)

    ref_traj = _integrate_open_loop(0.005, 10.0)
    tr_025 = _integrate_open_loop(0.025, 10.0)
    tr_050 = _integrate_open_loop(0.05, 10.0)
    err_025 = tr_025[:, 0:3] - ref_traj[::5, 0:3]
    err_050 = tr_050[:, 0:3] - ref_traj[::10, 0:3]
    vel_err_050 = tr_050[:, 6:9] - ref_traj[::10, 6:9]

    rk4_pos_mae_m = float(np.mean(np.abs(err_050)))
    rk4_pos_rmse_m = float(np.sqrt(np.mean(err_050 ** 2)))
    rk4_vel_rmse_mps = float(np.sqrt(np.mean(vel_err_050 ** 2)))

    fig, axes = plt.subplots(1, 2, figsize=(12.5, 4.6), dpi=130)
    t050 = np.arange(len(err_050)) * 0.05
    axes[0].plot(t050, np.linalg.norm(err_050, axis=1), label="dt = 0.050 s (20 Hz)", color="#1D4ED8", lw=1.8)
    axes[0].plot(np.arange(len(err_025)) * 0.025, np.linalg.norm(err_025, axis=1), label="dt = 0.025 s (40 Hz)", color="#0F766E", lw=1.5)
    axes[0].set_title("RK4 Trajectory Deviation vs dt=0.005 s Reference")
    axes[0].set_xlabel("Time (s)")
    axes[0].set_ylabel("3D Position Deviation (m)")
    axes[0].legend(fontsize=8)
    axes[0].grid(True, alpha=0.25)

    axes[1].boxplot([err_050[:, 0], err_050[:, 1], err_050[:, 2]], tick_labels=["North X (m)", "East Y (m)", "Depth Z (m)"])
    axes[1].set_title("RK4 Position Residual Distribution (dt=0.05 s vs 0.005 s)")
    axes[1].set_ylabel("Position Residual (m)")
    axes[1].grid(True, alpha=0.25)

    fig.suptitle("Fossen RK4 Numerical Integration Convergence & Error Distribution", fontsize=13, fontweight="bold")
    fig.tight_layout()
    fig.savefig(os.path.join(FIG_DIR, "fig05_fossen_integrator_and_residuals.png"))
    plt.close(fig)

    # 5. Fig 6: Desired vs Actual Patrol Trajectory, Error Distributions & Stability Phase Portrait
    be_pat = AUVSimulationBackend(dt=0.05, controller_mode="fossen", enable_onnx_diag=False)
    be_pat.apply_ui_payload({"seabed_depth_m": 75.0, "init_z": 25.0, "target_z": 25.0, "path_mode": "patrol"})
    pat_wps = np.array(be_pat.path_waypoints, dtype=np.float64)
    pat_pos = np.zeros((700, 3))
    pat_tgt = np.zeros((700, 3))
    for k in range(700):
        be_pat.step(add_sensor_noise=False)
        pat_pos[k] = be_pat.current_x[0:3]
        pat_tgt[k] = be_pat.target_state[0:3]
    pat_err = pat_pos - pat_tgt

    fig, axes = plt.subplots(2, 2, figsize=(13.5, 9), dpi=130)
    if len(pat_wps) > 0:
        axes[0, 0].plot(pat_wps[:, 1], pat_wps[:, 0], "o--", color="#16A34A", lw=1.4, label="Desired Patrol Route (NED)")
    axes[0, 0].plot(pat_pos[:, 1], pat_pos[:, 0], color="#1D4ED8", lw=1.9, label="Actual Fossen Trajectory")
    axes[0, 0].set_title("Desired vs Actual Bounded Patrol Trajectory (Fossen 6-DOF)")
    axes[0, 0].set_xlabel("East Y (m)")
    axes[0, 0].set_ylabel("North X (m)")
    axes[0, 0].legend(fontsize=8)
    axes[0, 0].grid(True, alpha=0.25)

    res_traj = pos_hist - des_hist
    axes[0, 1].plot(t_traj, res_traj[:, 0], label="Error North e_N (m)", color="#1D4ED8")
    axes[0, 1].plot(t_traj, res_traj[:, 1], label="Error East e_E (m)", color="#0F766E")
    axes[0, 1].plot(t_traj, res_traj[:, 2], label="Error Depth e_Z (m)", color="#7C3AED")
    axes[0, 1].axhline(0.0, color="#334155", ls=":", lw=1.0)
    axes[0, 1].set_title("Closed-Loop State Position Residuals vs Time")
    axes[0, 1].set_xlabel("Time (s)")
    axes[0, 1].set_ylabel("Position Residual (m)")
    axes[0, 1].legend(fontsize=8)
    axes[0, 1].grid(True, alpha=0.25)

    axes[1, 0].hist(pat_err[:, 0], bins=30, alpha=0.65, color="#1D4ED8", label="Patrol e_N (m)")
    axes[1, 0].hist(pat_err[:, 1], bins=30, alpha=0.55, color="#0F766E", label="Patrol e_E (m)")
    axes[1, 0].hist(pat_err[:, 2], bins=30, alpha=0.60, color="#7C3AED", label="Patrol e_Z (m)")
    axes[1, 0].set_title("State Tracking Error Distribution (700-Step Patrol)")
    axes[1, 0].set_xlabel("Tracking Error (m)")
    axes[1, 0].set_ylabel("Sample Count")
    axes[1, 0].legend(fontsize=8)
    axes[1, 0].grid(True, alpha=0.25)

    axes[1, 1].plot(res_traj[:, 0], vel_hist[:, 0], color="#1D4ED8", lw=1.6, label="(e_N, surge u)")
    axes[1, 1].plot(res_traj[:, 2], vel_hist[:, 2], color="#7C3AED", lw=1.6, label="(e_Z, heave w)")
    axes[1, 1].scatter([res_traj[0, 0], res_traj[0, 2]], [vel_hist[0, 0], vel_hist[0, 2]], color="#DC2626", s=45, label="Initial State")
    axes[1, 1].scatter([0.0], [0.0], color="#16A34A", marker="*", s=100, label="Origin Equilibrium")
    axes[1, 1].set_title("Phase-Plane Stability Convergence (Residual vs Velocity)")
    axes[1, 1].set_xlabel("Position Error (m)")
    axes[1, 1].set_ylabel("Body Velocity (m/s)")
    axes[1, 1].legend(fontsize=8)
    axes[1, 1].grid(True, alpha=0.25)

    fig.suptitle("Fossen 6-DOF Route Tracking, Residual Distributions & Stability", fontsize=13, fontweight="bold")
    fig.tight_layout()
    fig.savefig(os.path.join(FIG_DIR, "fig06_fossen_tracking_and_stability.png"))
    plt.close(fig)

    # 6. Fig 7: Current & Wave Response Comparisons + Linear/Quadratic Damping Decomposition
    regimes = [
        ("Calm", {"current_vx": 0.0, "current_vy": 0.0, "wave_height": 0.0}, "#475569"),
        ("Current Only", {"current_vx": -0.60, "current_vy": 0.40, "wave_height": 0.0}, "#0284C7"),
        ("Wave Only (1.8m)", {"current_vx": 0.0, "current_vy": 0.0, "wave_height": 1.8}, "#0F766E"),
        ("Shallow Storm", {"current_vx": -0.60, "current_vy": 0.40, "wave_height": 1.8}, "#DC2626"),
    ]
    n_reg = 320
    t_reg = np.arange(n_reg) * 0.05
    fig, axes = plt.subplots(2, 2, figsize=(13.5, 9), dpi=130)
    for name_r, cfg_r, col_r in regimes:
        be_r = AUVSimulationBackend(dt=0.05, controller_mode="fossen", enable_onnx_diag=False)
        be_r.apply_ui_payload({
            "seabed_depth_m": 11.0, "init_z": 4.5,
            "target_x": 6.0, "target_y": 0.0, "target_z": 4.5,
            "wave_period": 5.5, **cfg_r,
        })
        xy_r, roll_r, z_r = np.zeros((n_reg, 2)), np.zeros(n_reg), np.zeros(n_reg)
        for k in range(n_reg):
            be_r.step(add_sensor_noise=False)
            xy_r[k] = be_r.current_x[0:2]
            roll_r[k] = np.rad2deg(be_r.current_x[3])
            z_r[k] = be_r.current_x[2]
        axes[0, 0].plot(xy_r[:, 1], xy_r[:, 0], color=col_r, lw=1.6, label=name_r)
        axes[0, 1].plot(t_reg, roll_r, color=col_r, lw=1.4, label=f"{name_r} Roll (deg)")
        axes[0, 1].plot(t_reg, z_r, color=col_r, lw=1.0, ls="--", alpha=0.65)

    axes[0, 0].scatter([0.0], [6.0], color="#16A34A", marker="*", s=95, label="Target (6,0)")
    axes[0, 0].set_title("Current & Wave Trajectory Comparison (11 m Shallow)")
    axes[0, 0].set_xlabel("East Y (m)")
    axes[0, 0].set_ylabel("North X (m)")
    axes[0, 0].legend(fontsize=8)
    axes[0, 0].grid(True, alpha=0.25)

    axes[0, 1].set_title("Roll (solid) & Depth Z (dashed) Under Current & Wave Forcing")
    axes[0, 1].set_xlabel("Time (s)")
    axes[0, 1].set_ylabel("Roll (deg) / Depth (m)")
    axes[0, 1].legend(fontsize=8)
    axes[0, 1].grid(True, alpha=0.25)

    u_grid = np.linspace(0.0, 2.8, 60)
    mu_ref = math_utils.compute_seawater_viscosity(15.0, 35.0)
    lin_drag = fossen.D_LIN[0] * u_grid
    quad_drag = fossen.D_QUAD[0] * (u_grid ** 2)
    tot_drag_15 = lin_drag + quad_drag
    rho_cold = math_utils.compute_seawater_density(2.0, 38.0, 50.0)
    mu_cold = math_utils.compute_seawater_viscosity(2.0, 38.0)
    tot_drag_cold = (mu_cold / mu_ref) * lin_drag + (rho_cold / 1025.0) * quad_drag
    axes[1, 0].plot(u_grid, lin_drag, "--", color="#64748B", label="Linear Drag (X_u * u)")
    axes[1, 0].plot(u_grid, quad_drag, ":", color="#0F766E", lw=1.8, label="Quadratic Drag (X_u|u| * u^2)")
    axes[1, 0].plot(u_grid, tot_drag_15, "-", color="#1D4ED8", lw=2.0, label="Total Drag (15 C, 35 PSU)")
    axes[1, 0].plot(u_grid, tot_drag_cold, "-.", color="#7C3AED", lw=1.6, label="Total Drag (2 C, 38 PSU)")
    axes[1, 0].set_title("Surge Linear vs Quadratic Damping Decomposition")
    axes[1, 0].set_xlabel("Surge Velocity u (m/s)")
    axes[1, 0].set_ylabel("Resistive Force |D_X| (N)")
    axes[1, 0].legend(fontsize=8)
    axes[1, 0].grid(True, alpha=0.25)

    w_grid = np.linspace(0.0, 1.5, 50)
    axes[1, 1].plot(w_grid, fossen.D_LIN[2] * w_grid + fossen.D_QUAD[2] * (w_grid ** 2), color="#0284C7", lw=1.8, label="Heave Z Drag (N)")
    axes[1, 1].plot(w_grid, fossen.D_LIN[1] * w_grid + fossen.D_QUAD[1] * (w_grid ** 2), color="#0F766E", lw=1.8, label="Sway Y Drag (N)")
    axes[1, 1].plot(w_grid, fossen.D_LIN[5] * w_grid + fossen.D_QUAD[5] * (w_grid ** 2), color="#D97706", lw=1.8, label="Yaw N Moment (N*m)")
    axes[1, 1].set_title("Cross-Body Sway, Heave & Yaw Damping Curves")
    axes[1, 1].set_xlabel("Body Speed |v|, |w| (m/s) or |r| (rad/s)")
    axes[1, 1].set_ylabel("Damping Magnitude (N or N*m)")
    axes[1, 1].legend(fontsize=8)
    axes[1, 1].grid(True, alpha=0.25)

    fig.suptitle("Fossen Current/Wave Disturbance Response & Hydrodynamic Damping Comparisons", fontsize=13, fontweight="bold")
    fig.tight_layout()
    fig.savefig(os.path.join(FIG_DIR, "fig07_fossen_current_wave_and_damping.png"))
    plt.close(fig)

    # 7. Fig 8: LHS Correlation Matrix, Salinity x Temp Buoyancy Interaction & Scenario Boxplots
    lhs_mat = np.column_stack([pts[:, 0], pts[:, 1], np.array(lhs_rhos), pts[:, 2], pts[:, 3], pts[:, 4], np.array(lhs_errs), np.array(lhs_rolls)])
    lhs_names = ["Temp T", "Sal S", "Rho", "Curr", "Wave H", "Seabed", "Pos Err", "Max Roll"]
    lhs_corr = np.corrcoef(lhs_mat, rowvar=False)

    t_span = np.linspace(0.0, 35.0, 25)
    s_span = np.linspace(28.0, 42.0, 25)
    buoy_grid = np.zeros((len(s_span), len(t_span)))
    for si, sv in enumerate(s_span):
        for ti, tv in enumerate(t_span):
            rho_ts = math_utils.compute_seawater_density(float(tv), float(sv), 50.0)
            buoy_grid[si, ti] = (rho_ts * fossen.VOLUME_BASE - fossen.MASS_DRY) * fossen.GRAVITY

    fig, axes = plt.subplots(2, 2, figsize=(13.5, 9), dpi=130)
    im_c = axes[0, 0].imshow(lhs_corr, cmap="RdBu_r", vmin=-1.0, vmax=1.0)
    axes[0, 0].set_xticks(range(len(lhs_names)))
    axes[0, 0].set_yticks(range(len(lhs_names)))
    axes[0, 0].set_xticklabels(lhs_names, rotation=35, ha="right", fontsize=8)
    axes[0, 0].set_yticklabels(lhs_names, fontsize=8)
    axes[0, 0].set_title(f"LHS N={len(pts)} Parameter-to-Response Correlation Matrix")
    fig.colorbar(im_c, ax=axes[0, 0], fraction=0.046)

    im_b = axes[0, 1].imshow(buoy_grid, origin="lower", cmap="coolwarm", aspect="auto", extent=[0.0, 35.0, 28.0, 42.0])
    axes[0, 1].set_title("Salinity x Temperature -> Net Buoyancy Force (B - W)")
    axes[0, 1].set_xlabel("Temperature T (deg C)")
    axes[0, 1].set_ylabel("Salinity S (PSU)")
    fig.colorbar(im_b, ax=axes[0, 1], fraction=0.046, label="Net Buoyancy (N)")

    axes[1, 0].boxplot([err_grid.ravel(), np.array(lhs_errs), np.abs(err_050.ravel())], tick_labels=["Shallow 5x5 (m)", "LHS N=20 (m)", "RK4 0.05s (m)"])
    axes[1, 0].set_title("Error Box Plots Across Fossen Validation Regimes")
    axes[1, 0].set_ylabel("Position Error (m)")
    axes[1, 0].grid(True, alpha=0.25)

    axes[1, 1].scatter(pts[:, 3], lhs_rolls, c=lhs_errs, cmap="viridis", s=60, edgecolors="k", lw=0.5)
    axes[1, 1].set_title("Wave Height x Roll Interaction (Color = Pos Error m)")
    axes[1, 1].set_xlabel("Wave Height (m)")
    axes[1, 1].set_ylabel("Peak Roll Magnitude (deg)")
    axes[1, 1].grid(True, alpha=0.25)

    fig.suptitle("Fossen Parameter Correlation Matrix & Environmental Interaction Analysis", fontsize=13, fontweight="bold")
    fig.tight_layout()
    fig.savefig(os.path.join(FIG_DIR, "fig08_fossen_correlation_and_interactions.png"))
    plt.close(fig)

    metrics = {
        "evaluation_date": datetime.date.today().isoformat(),
        "model": "Fossen 6-DOF Analytical Dynamics",
        "classification_metrics": {
            "accuracy": "N/A (continuous physics model)",
            "precision": "N/A (continuous physics model)",
            "recall": "N/A (continuous physics model)",
            "f1_score": "N/A (continuous physics model)",
        },
        "closed_loop_trajectory": {
            "terminal_position_error_m": round(traj_final_err_m, 4),
            "settling_time_0p75m_s": round(settling_time_s, 2),
            "climb_step_overshoot_m": round(climb_overshoot_m, 4),
            "climb_step_terminal_err_m": round(climb_final_err_m, 4),
            "calm_equilibrium_pos_err_m": round(calm_eq_pos_err_m, 6),
            "calm_equilibrium_vel_norm": round(calm_eq_vel_norm, 6),
        },
        "physical_consistency": {
            "coriolis_work_max_W": float(np.max(cor_work)),
            "rk4_0p05s_vs_0p005s_pos_mae_m": float(f"{rk4_pos_mae_m:.4e}"),
            "rk4_0p05s_vs_0p005s_pos_rmse_m": float(f"{rk4_pos_rmse_m:.4e}"),
            "rk4_0p05s_vs_0p005s_vel_rmse_mps": float(f"{rk4_vel_rmse_mps:.4e}"),
        },
        "sweeps": {
            "shallow_storm_5x5_err_mean_m": round(float(np.mean(err_grid)), 4),
            "shallow_storm_5x5_err_max_m": round(float(np.max(err_grid)), 4),
            "shallow_storm_5x5_roll_max_deg": round(float(np.max(roll_grid)), 2),
            "seabed_4x5_min_clearance_m": round(float(np.min(clr_grid)), 4),
            "lhs_n20_err_mean_m": round(float(np.mean(lhs_errs)), 4),
            "lhs_n20_err_max_m": round(float(np.max(lhs_errs)), 4),
        },
        "runtime_sec": round(time.perf_counter() - t_start, 2),
    }

    with open(os.path.join(RES_DIR, "fossen_validation_results.json"), "w", encoding="utf-8") as fp:
        json.dump(metrics, fp, indent=2)

    with open(os.path.join(TBL_DIR, "fossen_validation_metrics.csv"), "w", newline="", encoding="utf-8") as fp:
        w = csv.writer(fp)
        w.writerow(["category", "metric", "value", "units"])
        for cat in ("closed_loop_trajectory", "physical_consistency", "sweeps"):
            for k, v in metrics[cat].items():
                w.writerow([cat, k, v, "see_about_md"])

    with open(os.path.join(TBL_DIR, "fossen_sweep_summary.csv"), "w", newline="", encoding="utf-8") as fp:
        w = csv.writer(fp)
        w.writerow(["wave_height_m", "current_speed_mps", "terminal_error_m", "max_roll_deg"])
        for i, wh in enumerate(w_heights):
            for j, cs in enumerate(c_speeds):
                w.writerow([wh, cs, round(float(err_grid[i, j]), 4), round(float(roll_grid[i, j]), 2)])

    print(json.dumps(metrics, indent=2))
    return metrics


if __name__ == "__main__":
    run_fossen_validation()
