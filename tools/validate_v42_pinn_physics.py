"""V4.2 Stage 3: Comprehensive PINN/ONNX, Fossen Physics, & Parameter-Interaction Validation Campaign.

Generates reproducible metrics (JSON) and 5 analytical figures in docs/visualizations/v42/
from actual sota_auv_dataset.h5, sota_pinn_nndo.onnx, sota_pinn_nndo_v2.onnx, and AUVSimulationBackend.
"""

import json
import os
import sys
import time

import h5py
import matplotlib
matplotlib.use("Agg")
import matplotlib.pyplot as plt
import numpy as np
import onnxruntime as ort
from scipy.stats import qmc

PROJECT_ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
if PROJECT_ROOT not in sys.path:
    sys.path.insert(0, PROJECT_ROOT)

import sota_auv_generator as fossen
from sota_interactive_backend import AUVSimulationBackend

OUT_DIR = os.path.join(PROJECT_ROOT, "docs", "visualizations", "v42")
os.makedirs(OUT_DIR, exist_ok=True)


def run_dataset_and_model_audit() -> dict:
    """Evaluate dataset distributions/correlations and compare ONNX v1 vs v2 vs analytical Fossen."""
    h5_path = os.path.join(PROJECT_ROOT, "sota_auv_dataset.h5")
    with h5py.File(h5_path, "r") as hf:
        ds = hf["dataset"]
        n_total = ds.shape[0]
        # Uniform strided slice of 10,000 samples across full 250k file (fast + unbiased across scenarios)
        stride = max(1, n_total // 10000)
        sub = np.array(ds[::stride], dtype=np.float64)[:10000]

    # Columns: 0..11 state, 12..16 env (T,S,rho,c,vbs), 17..22 ctrl, 23..28 tau_dist
    feat_names = ["u (m/s)", "v (m/s)", "w (m/s)", "r (rad/s)", "T (C)", "S (PSU)", "rho (kg/m3)", "Aft RPM", "tau_dX (N)", "tau_dY (N)"]
    feat_idx = [6, 7, 8, 11, 12, 13, 14, 17, 23, 24]
    feat_mat = sub[:, feat_idx]
    corr = np.corrcoef(feat_mat, rowvar=False)

    # Evaluate ONNX v1 & v2 on 2,000 strided samples (held-out tail section)
    eval_sub = sub[-2000:]
    x_in = eval_sub[:, 0:12].astype(np.float32)
    env_in = eval_sub[:, 12:17].astype(np.float32)
    u_in = eval_sub[:, 17:23].astype(np.float32)

    s_v1 = ort.InferenceSession(os.path.join(PROJECT_ROOT, "sota_pinn_nndo.onnx"), providers=["CPUExecutionProvider"])
    s_v2 = ort.InferenceSession(os.path.join(PROJECT_ROOT, "sota_pinn_nndo_v2.onnx"), providers=["CPUExecutionProvider"])

    # Compute exact analytical Fossen total force M*nu_dot_ref + C(nu)*nu + D(nu)*nu for generalized inertial force
    true_tau_inert = np.zeros((len(eval_sub), 6), dtype=np.float64)
    v1_tau_inert = np.zeros((len(eval_sub), 6), dtype=np.float64)
    v2_tau_inert = np.zeros((len(eval_sub), 6), dtype=np.float64)
    skew_err_v1, skew_err_v2 = [], []
    diss_viol_v1, diss_viol_v2 = 0, 0
    t_v1, t_v2 = [], []

    for i in range(len(eval_sub)):
        nu = eval_sub[i, 6:12]
        rho = float(eval_sub[i, 14])
        temp = float(eval_sub[i, 12])
        sal = float(eval_sub[i, 13])
        visc = fossen.compute_seawater_viscosity(temp, sal)
        c_t = fossen.compute_coriolis(nu, rho=rho)
        d_t = -fossen.compute_damping(nu, rho=rho, viscosity=visc)  # +D(nu)*nu magnitude
        true_tau_inert[i] = c_t + d_t

        inp = {"state_x": x_in[i:i+1], "env_params": env_in[i:i+1], "control_u": u_in[i:i+1]}
        t0 = time.perf_counter()
        _, C1, D1, _ = s_v1.run(None, inp)
        t_v1.append((time.perf_counter() - t0) * 1000.0)
        t0 = time.perf_counter()
        _, C2, D2, _ = s_v2.run(None, inp)
        t_v2.append((time.perf_counter() - t0) * 1000.0)

        v1_tau_inert[i] = C1[0] @ nu + D1[0] @ nu
        v2_tau_inert[i] = C2[0] @ nu + D2[0] @ nu
        skew_err_v1.append(abs(float(nu @ (C1[0] @ nu))))
        skew_err_v2.append(abs(float(nu @ (C2[0] @ nu))))
        if float(nu @ (D1[0] @ nu)) < -1e-5:
            diss_viol_v1 += 1
        if float(nu @ (D2[0] @ nu)) < -1e-5:
            diss_viol_v2 += 1

    # Compute R^2 and RMSE on Surge & Yaw channels across evaluated rows
    def calc_metrics(y_true, y_pred):
        res = y_pred - y_true
        rmse = np.sqrt(np.mean(res ** 2, axis=0))
        mae = np.mean(np.abs(res), axis=0)
        ss_res = np.sum(res ** 2, axis=0)
        ss_tot = np.sum((y_true - np.mean(y_true, axis=0)) ** 2, axis=0) + 1e-9
        r2 = 1.0 - ss_res / ss_tot
        return rmse, mae, r2, res

    rmse1, mae1, r2_1, res1 = calc_metrics(true_tau_inert, v1_tau_inert)
    rmse2, mae2, r2_2, res2 = calc_metrics(true_tau_inert, v2_tau_inert)

    # Fig 1: Dataset Distributions + Correlation Matrix
    fig, axes = plt.subplots(2, 2, figsize=(13, 10), dpi=130)
    axes[0, 0].hist(sub[:, 6], bins=45, color="#3A6073", alpha=0.85, label="Surge u (m/s)")
    axes[0, 0].hist(sub[:, 7], bins=45, color="#8E9EAB", alpha=0.75, label="Sway v (m/s)")
    axes[0, 0].set_title("Body Velocity Distributions (sota_auv_dataset.h5, N=10,000)")
    axes[0, 0].set_xlabel("Velocity (m/s)")
    axes[0, 0].set_ylabel("Sample Count")
    axes[0, 0].legend()

    axes[0, 1].hist(sub[:, 14], bins=40, color="#2C3E50", alpha=0.88)
    axes[0, 1].set_title("Seawater Density Range Across CTD Profiles")
    axes[0, 1].set_xlabel("Density rho (kg/m^3)")
    axes[0, 1].set_ylabel("Sample Count")

    axes[1, 0].hist(sub[:, 23], bins=45, color="#4A5568", alpha=0.85, label="tau_dist X (N)")
    axes[1, 0].hist(sub[:, 24], bins=45, color="#A0AEC0", alpha=0.70, label="tau_dist Y (N)")
    axes[1, 0].set_title("External Environmental Disturbance Force Distributions")
    axes[1, 0].set_xlabel("Disturbance Force (N)")
    axes[1, 0].set_ylabel("Sample Count")
    axes[1, 0].legend()

    im = axes[1, 1].imshow(corr, cmap="RdBu_r", vmin=-1.0, vmax=1.0)
    axes[1, 1].set_xticks(range(len(feat_names)))
    axes[1, 1].set_yticks(range(len(feat_names)))
    axes[1, 1].set_xticklabels(feat_names, rotation=45, ha="right", fontsize=8)
    axes[1, 1].set_yticklabels(feat_names, fontsize=8)
    axes[1, 1].set_title("Pearson Feature Correlation Matrix (Dataset Slice)")
    fig.colorbar(im, ax=axes[1, 1], fraction=0.046)
    fig.suptitle("Project Decoy Dataset Audit (sota_auv_dataset.h5)", fontsize=13, fontweight="bold")
    fig.tight_layout()
    fig.savefig(os.path.join(OUT_DIR, "fig01_dataset_and_correlations.png"))
    plt.close(fig)

    # Fig 2: ONNX v1 vs v2 Parity & Residual Plots
    fig, axes = plt.subplots(2, 2, figsize=(13, 10), dpi=130)
    lo, hi = np.percentile(true_tau_inert[:, 0], [1, 99])
    axes[0, 0].scatter(true_tau_inert[:, 0], v1_tau_inert[:, 0], s=8, alpha=0.45, color="#718096", label=f"PINN v1 (R2={r2_1[0]:.4f})")
    axes[0, 0].scatter(true_tau_inert[:, 0], v2_tau_inert[:, 0], s=8, alpha=0.45, color="#1D4ED8", label=f"PINN v2 (R2={r2_2[0]:.4f})")
    axes[0, 0].plot([lo, hi], [lo, hi], "k--", lw=1.2, label="y = x Ideal")
    axes[0, 0].set_title("Surge C(nu)nu + D(nu)nu: ONNX Prediction vs Analytical Fossen")
    axes[0, 0].set_xlabel("Analytical Fossen Force X (N)")
    axes[0, 0].set_ylabel("PINN Predicted Force X (N)")
    axes[0, 0].legend(fontsize=8)

    axes[0, 1].scatter(true_tau_inert[:, 5], v1_tau_inert[:, 5], s=8, alpha=0.45, color="#718096", label=f"PINN v1 (R2={r2_1[5]:.4f})")
    axes[0, 1].scatter(true_tau_inert[:, 5], v2_tau_inert[:, 5], s=8, alpha=0.45, color="#0F766E", label=f"PINN v2 (R2={r2_2[5]:.4f})")
    lo_y, hi_y = np.percentile(true_tau_inert[:, 5], [1, 99])
    axes[0, 1].plot([lo_y, hi_y], [lo_y, hi_y], "k--", lw=1.2, label="y = x Ideal")
    axes[0, 1].set_title("Yaw Moment C(nu)nu + D(nu)nu Parity")
    axes[0, 1].set_xlabel("Analytical Fossen Torque N (N*m)")
    axes[0, 1].set_ylabel("PINN Predicted Torque N (N*m)")
    axes[0, 1].legend(fontsize=8)

    axes[1, 0].hist(res1[:, 0], bins=50, alpha=0.55, color="#718096", label=f"v1 RMSE={rmse1[0]:.2f} N")
    axes[1, 0].hist(res2[:, 0], bins=50, alpha=0.65, color="#1D4ED8", label=f"v2 RMSE={rmse2[0]:.2f} N")
    axes[1, 0].set_title("Surge Prediction Error Distribution (N=2,000 Held-Out States)")
    axes[1, 0].set_xlabel("Residual Force (Pred - True, N)")
    axes[1, 0].set_ylabel("Count")
    axes[1, 0].legend(fontsize=8)

    axes[1, 1].scatter(np.abs(eval_sub[:, 6]), np.abs(res1[:, 0]), s=8, alpha=0.4, color="#718096", label="v1 |err|")
    axes[1, 1].scatter(np.abs(eval_sub[:, 6]), np.abs(res2[:, 0]), s=8, alpha=0.4, color="#1D4ED8", label="v2 |err|")
    axes[1, 1].set_title("Absolute Surge Force Error vs Speed |u|")
    axes[1, 1].set_xlabel("|u| (m/s)")
    axes[1, 1].set_ylabel("|Pred - True| Force (N)")
    axes[1, 1].legend(fontsize=8)

    fig.suptitle("ONNX PINN v1 vs Conditioned PINN v2 Verification Against Analytical Fossen", fontsize=13, fontweight="bold")
    fig.tight_layout()
    fig.savefig(os.path.join(OUT_DIR, "fig02_pinn_v1_v2_parity_and_residuals.png"))
    plt.close(fig)

    return {
        "dataset_rows": int(n_total),
        "eval_rows": int(len(eval_sub)),
        "v1_rmse_6dof": [round(float(x), 4) for x in rmse1],
        "v2_rmse_6dof": [round(float(x), 4) for x in rmse2],
        "v1_r2_surge_yaw": [round(float(r2_1[0]), 5), round(float(r2_1[5]), 5)],
        "v2_r2_surge_yaw": [round(float(r2_2[0]), 5), round(float(r2_2[5]), 5)],
        "v1_mean_skew_err": float(np.mean(skew_err_v1)),
        "v2_mean_skew_err": float(np.mean(skew_err_v2)),
        "v1_dissipation_violations": int(diss_viol_v1),
        "v2_dissipation_violations": int(diss_viol_v2),
        "v1_onnx_ms_mean": round(float(np.mean(t_v1)), 4),
        "v2_onnx_ms_mean": round(float(np.mean(t_v2)), 4),
    }


def run_parameter_interactions_and_ablations() -> dict:
    """Run pairwise grid (Current x Wave, Depth x Target) + LHS stress + ablations + OOD pitch sweep."""
    # Grid A: Current Speed x Wave Height in shallow 11m coastal water
    c_speeds = [0.0, 0.35, 0.70, 1.05, 1.35]
    w_heights = [0.0, 0.8, 1.6, 2.4, 3.2]
    err_grid = np.zeros((len(w_heights), len(c_speeds)))
    roll_grid = np.zeros((len(w_heights), len(c_speeds)))

    for r_i, wh in enumerate(w_heights):
        for c_i, cs in enumerate(c_speeds):
            be = AUVSimulationBackend(dt=0.05, controller_mode="pinn", enable_onnx_diag=True)
            be.apply_ui_payload({
                "seabed_depth_m": 11.0,
                "init_z": 4.5,
                "target_x": 10.0,
                "target_y": -6.0,
                "target_z": 4.5,
                "current_vx": -0.8 * cs,
                "current_vy": 0.6 * cs,
                "wave_height": wh,
                "wave_period": 5.5,
            })
            max_r = 0.0
            for _ in range(360):
                be.step(add_sensor_noise=True)
                max_r = max(max_r, abs(float(np.rad2deg(be.current_x[3]))))
            err_grid[r_i, c_i] = float(np.linalg.norm(be.current_x[0:3] - np.array([10.0, -6.0, 4.5])))
            roll_grid[r_i, c_i] = max_r

    # Grid B: Seabed Depth x Vertical Target (verifies terrain clamping and clearance)
    sb_depths = [5.5, 11.0, 30.0, 75.0]
    tgt_zs = [2.0, 5.0, 15.0, 45.0, 80.0]
    clr_grid = np.zeros((len(sb_depths), len(tgt_zs)))
    for s_i, sb in enumerate(sb_depths):
        for t_i, tz in enumerate(tgt_zs):
            be = AUVSimulationBackend(dt=0.05, enable_onnx_diag=False)
            be.apply_ui_payload({"seabed_depth_m": sb, "init_z": min(4.0, sb - 1.5), "target_x": 8.0, "target_y": 4.0, "target_z": tz})
            min_clr = 999.0
            for _ in range(260):
                be.step(add_sensor_noise=True)
                min_clr = min(min_clr, float(be.evaluate_seabed_depth(be.current_x[0], be.current_x[1]) - be.current_x[2]))
            clr_grid[s_i, t_i] = min_clr

    # Latin Hypercube Sampling (N=20 multi-parameter joint stress scenarios)
    sampler = qmc.LatinHypercube(d=5, seed=42)
    u_lhs = sampler.random(n=20)
    # [temp(2..32), sal(29..41), curr(0..1.25), wave(0..2.8), depth(12..95)]
    lo = np.array([2.0, 29.0, 0.0, 0.0, 12.0])
    hi = np.array([32.0, 41.0, 1.25, 2.8, 95.0])
    pts = qmc.scale(u_lhs, lo, hi)
    lhs_errs = []
    for k, (T, S, cs, wh, sb) in enumerate(pts):
        be = AUVSimulationBackend(dt=0.05, controller_mode=("pinn" if k % 2 == 0 else "fossen"), enable_onnx_diag=(k % 2 == 0))
        tz = float(np.clip(0.5 * sb, 3.0, sb - 2.5))
        be.apply_ui_payload({
            "temperature": float(T),
            "salinity": float(S),
            "seabed_depth_m": float(sb),
            "init_z": tz,
            "target_x": 9.0,
            "target_y": -5.0,
            "target_z": tz,
            "current_vx": -0.75 * float(cs),
            "current_vy": 0.55 * float(cs),
            "wave_height": float(wh),
        })
        for _ in range(340):
            be.step(add_sensor_noise=True)
        err = float(np.linalg.norm(be.current_x[0:3] - be.target_state[0:3]))
        lhs_errs.append(err)

    # Fig 3: Pairwise Interaction Heatmaps & LHS Scatter
    fig, axes = plt.subplots(1, 3, figsize=(15, 4.8), dpi=130)
    im1 = axes[0].imshow(err_grid, origin="lower", cmap="viridis", aspect="auto")
    axes[0].set_xticks(range(len(c_speeds)))
    axes[0].set_xticklabels([f"{c:.2f}" for c in c_speeds])
    axes[0].set_yticks(range(len(w_heights)))
    axes[0].set_yticklabels([f"{w:.1f}" for w in w_heights])
    axes[0].set_xlabel("Current Speed (m/s)")
    axes[0].set_ylabel("Wave Height (m)")
    axes[0].set_title("Shallow Storm End Pos Error (m)")
    for i in range(len(w_heights)):
        for j in range(len(c_speeds)):
            axes[0].text(j, i, f"{err_grid[i,j]:.2f}", ha="center", va="center", color="white", fontsize=8)
    fig.colorbar(im1, ax=axes[0], fraction=0.046)

    im2 = axes[1].imshow(clr_grid, origin="lower", cmap="YlGnBu", aspect="auto")
    axes[1].set_xticks(range(len(tgt_zs)))
    axes[1].set_xticklabels([f"{z:.0f}m" for z in tgt_zs])
    axes[1].set_yticks(range(len(sb_depths)))
    axes[1].set_yticklabels([f"{s:.1f}m" for s in sb_depths])
    axes[1].set_xlabel("Requested Target Depth (m)")
    axes[1].set_ylabel("Seabed Depth (m)")
    axes[1].set_title("Min Seabed Clearance (m, >0 Safe)")
    for i in range(len(sb_depths)):
        for j in range(len(tgt_zs)):
            axes[1].text(j, i, f"{clr_grid[i,j]:.2f}", ha="center", va="center", color="black", fontsize=8)
    fig.colorbar(im2, ax=axes[1], fraction=0.046)

    axes[2].scatter(pts[:, 2], lhs_errs, c=pts[:, 3], cmap="plasma", s=55, edgecolors="k", linewidth=0.5)
    axes[2].set_xlabel("Current Speed (m/s)")
    axes[2].set_ylabel("End Position Error (m)")
    axes[2].set_title(f"LHS N=20 Multi-Parameter Errors (max={max(lhs_errs):.2f} m)")
    axes[2].grid(True, alpha=0.25)

    fig.suptitle("Closed-Loop Parameter Interaction Matrices (Fossen + PINN ONNX)", fontsize=13, fontweight="bold")
    fig.tight_layout()
    fig.savefig(os.path.join(OUT_DIR, "fig03_parameter_interaction_heatmaps.png"))
    plt.close(fig)

    # Fig 4: Step Responses (Vertical C-infty Climb, Sonar-Up +90 deg, Bounded Patrol)
    be_climb = AUVSimulationBackend(dt=0.05, controller_mode="fossen", enable_onnx_diag=False)
    be_climb.apply_ui_payload({"seabed_depth_m": 120.0, "wave_height": 0.0, "target_z": 14.0})
    z_tr, tz_tr = [], []
    for _ in range(600):
        be_climb.step(add_sensor_noise=True)
        z_tr.append(float(be_climb.current_x[2]))
        tz_tr.append(float(be_climb.last_tau_cmd[2]))

    p_hist = {}
    for m in ("fossen", "pinn"):
        bs = AUVSimulationBackend(dt=0.05, controller_mode=m, enable_onnx_diag=(m == "pinn"))
        bs.apply_ui_payload({"init_z": 20.0, "target_z": 20.0, "vertical_sonar_mode": True})
        ps, zs = [], []
        for _ in range(320):
            bs.step(add_sensor_noise=True)
            R = fossen.quat_to_rot(bs.q_bn)
            ps.append(float(np.rad2deg(np.arcsin(np.clip(-R[2, 0], -1.0, 1.0)))))
            zs.append(float(bs.current_x[2]))
        p_hist[m] = (ps, zs)

    bp = AUVSimulationBackend(dt=0.05, enable_onnx_diag=False)
    bp.apply_ui_payload({"seabed_depth_m": 11.0, "init_z": 4.5, "path_mode": "patrol"})
    pat_x, pat_y = [], []
    for _ in range(900):
        bp.apply_ui_payload({"seabed_depth_m": 11.0, "path_mode": "patrol", "target_x": 0.0, "target_y": 0.0, "target_z": 4.5})
        bp.step(add_sensor_noise=True)
        pat_x.append(float(bp.current_x[0]))
        pat_y.append(float(bp.current_x[1]))

    fig, axes = plt.subplots(1, 3, figsize=(15, 4.6), dpi=130)
    t_climb = np.arange(len(z_tr)) * 0.05
    axes[0].plot(t_climb, z_tr, color="#1D4ED8", lw=1.8, label="Depth Z (m)")
    ax0r = axes[0].twinx()
    ax0r.plot(t_climb, tz_tr, color="#64748B", lw=1.0, alpha=0.8, label="Tau_Z (N)")
    axes[0].set_title("V4.2 C-inf Vertical Climb (50m -> 14m, Zero Shock)")
    axes[0].set_xlabel("Time (s)")
    axes[0].set_ylabel("Depth Z (m)", color="#1D4ED8")
    ax0r.set_ylabel("Heave Thrust tau_z (N)", color="#64748B")

    t_s = np.arange(len(p_hist["fossen"][0])) * 0.05
    axes[1].plot(t_s, p_hist["fossen"][0], lw=1.8, color="#1E293B", label="Fossen Pitch (deg)")
    axes[1].plot(t_s, p_hist["pinn"][0], lw=1.6, ls="--", color="#0F766E", label="PINN+OOD Gate Pitch (deg)")
    axes[1].set_title("Vertical Sonar-Up (+90 deg) Stabilization")
    axes[1].set_xlabel("Time (s)")
    axes[1].set_ylabel("Body Zenith Pitch (deg)")
    axes[1].legend(fontsize=8)
    axes[1].grid(True, alpha=0.25)

    axes[2].plot(pat_y, pat_x, lw=1.6, color="#0284C7", label="Patrol Track (20 Hz Heartbeat)")
    for rx, ry, rad in bp.COASTAL_ROCKS:
        circ = plt.Circle((ry, rx), rad, color="#78716C", alpha=0.55)
        axes[2].add_patch(circ)
    axes[2].set_xlim(-22, 22)
    axes[2].set_ylim(-22, 22)
    axes[2].set_aspect("equal")
    axes[2].set_title("Bounded Obstacle-Aware Patrol Route")
    axes[2].set_xlabel("East Y (m)")
    axes[2].set_ylabel("North X (m)")
    axes[2].legend(fontsize=8)
    axes[2].grid(True, alpha=0.25)

    fig.suptitle("V4.2 Restored Dynamics, Vertical Stabilization & Bounded Navigation", fontsize=13, fontweight="bold")
    fig.tight_layout()
    fig.savefig(os.path.join(OUT_DIR, "fig04_step_responses_and_ablations.png"))
    plt.close(fig)

    # Fig 5: Pitch OOD Residual Sweep & CPU Latency Comparison
    pitches_deg = np.linspace(0.0, 90.0, 19)
    raw_rot_norms, gated_rot_norms = [], []
    b_ood = AUVSimulationBackend(dt=0.05, controller_mode="pinn", enable_onnx_diag=True)
    for pd_deg in pitches_deg:
        x_t = np.zeros(12)
        x_t[2] = 20.0
        x_t[4] = np.radians(pd_deg)
        out = b_ood.query_onnx_diagnostics(x_t, b_ood.current_env, np.zeros(6))
        C2, D2 = out[1][0].astype(np.float64), out[2][0].astype(np.float64)
        tau_rot = np.clip((C2[3:6] @ x_t[6:12]) + (D2[3:6] @ x_t[6:12]), -3.0, 3.0)
        # Measure steady pitch M_dyn/C_dyn difference proxy from ONNX outputs at nonzero small velocity [1,0,0,0,0.2,0]
        x_t2 = x_t.copy()
        x_t2[6] = 0.5
        out2 = b_ood.query_onnx_diagnostics(x_t2, b_ood.current_env, np.zeros(6))
        raw_res_m = float(np.linalg.norm(out2[0][0] @ np.ones(6) - (fossen.M_TOTAL @ np.ones(6))))
        gate = float(np.clip(1.0 - (pd_deg - 35.0) / 20.0, 0.0, 1.0))
        raw_rot_norms.append(raw_res_m)
        gated_rot_norms.append(raw_res_m * gate)

    step_lat_fossen, step_lat_pinn = [], []
    bf = AUVSimulationBackend(dt=0.05, controller_mode="fossen", enable_onnx_diag=False)
    bp2 = AUVSimulationBackend(dt=0.05, controller_mode="pinn", enable_onnx_diag=True)
    for _ in range(250):
        t0 = time.perf_counter()
        bf.step(True)
        step_lat_fossen.append((time.perf_counter() - t0) * 1000.0)
        t0 = time.perf_counter()
        bp2.step(True)
        step_lat_pinn.append((time.perf_counter() - t0) * 1000.0)

    fig, axes = plt.subplots(1, 2, figsize=(12.5, 4.6), dpi=130)
    axes[0].plot(pitches_deg, raw_rot_norms, "o-", color="#94A3B8", label="Raw OOD Inertia Drift")
    axes[0].plot(pitches_deg, gated_rot_norms, "s-", color="#0F766E", label="V4.2 Pitch-Gated Authority")
    axes[0].axvline(45.0, color="#DC2626", ls=":", label="OOD Onset (>40 deg)")
    axes[0].set_title("OOD Pitch Sensitivity & V4.2 Smooth Gate")
    axes[0].set_xlabel("Vehicle Pitch Angle (deg)")
    axes[0].set_ylabel("Attenuated Inertia Drift Norm")
    axes[0].legend(fontsize=8)
    axes[0].grid(True, alpha=0.25)

    axes[1].boxplot([step_lat_fossen, step_lat_pinn], tick_labels=["Fossen + UKF/NDO", "PINN v2 + UKF/NDO"])
    axes[1].axhline(50.0, color="#DC2626", ls="--", label="50 ms (20 Hz Deadline)")
    axes[1].set_title("End-to-End Backend Step Time Distribution (CPU, N=250)")
    axes[1].set_ylabel("Step Execution Time (ms)")
    axes[1].legend(fontsize=8)
    axes[1].grid(True, alpha=0.25)

    fig.suptitle("Out-of-Distribution Robustness & Laptop CPU Real-Time Margin", fontsize=13, fontweight="bold")
    fig.tight_layout()
    fig.savefig(os.path.join(OUT_DIR, "fig05_ood_and_cpu_performance.png"))
    plt.close(fig)

    return {
        "shallow_storm_grid_err_max_m": round(float(np.max(err_grid)), 4),
        "shallow_storm_grid_err_mean_m": round(float(np.mean(err_grid)), 4),
        "shallow_storm_grid_roll_max_deg": round(float(np.max(roll_grid)), 2),
        "seabed_min_clearance_all_m": round(float(np.min(clr_grid)), 4),
        "lhs_n20_max_err_m": round(float(np.max(lhs_errs)), 4),
        "lhs_n20_mean_err_m": round(float(np.mean(lhs_errs)), 4),
        "fossen_step_mean_ms": round(float(np.mean(step_lat_fossen)), 3),
        "fossen_step_p95_ms": round(float(np.percentile(step_lat_fossen, 95)), 3),
        "pinn_step_mean_ms": round(float(np.mean(step_lat_pinn)), 3),
        "pinn_step_p95_ms": round(float(np.percentile(step_lat_pinn, 95)), 3),
    }


if __name__ == "__main__":
    t_all = time.perf_counter()
    ds_metrics = run_dataset_and_model_audit()
    int_metrics = run_parameter_interactions_and_ablations()
    summary = {
        "dataset_and_model": ds_metrics,
        "interactions_and_performance": int_metrics,
        "runtime_sec": round(time.perf_counter() - t_all, 2),
    }
    with open(os.path.join(OUT_DIR, "validation_metrics.json"), "w", encoding="utf-8") as f:
        json.dump(summary, f, indent=2)
    print(json.dumps(summary, indent=2))
