"""Reproducible evaluation, regression metrics, OOD checks, and plots for PINN ONNX (v1 & v2).

Evaluates on the exact 15% held-out validation split (rng=default_rng(42)) of
`datasets/raw/sota_auv_dataset.h5` (250,000 rows -> 249,999 valid -> 37,500 held-out).
Uses 5,000 uniformly strided held-out validation samples.

Outputs into:
  - results/pinn_validation_results.json
  - tables/pinn_per_axis_metrics.csv
  - tables/pinn_tolerance_accuracy.csv
  - figures/fig01..fig05_*.png
"""

from __future__ import annotations

import csv
import datetime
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

_VAL_DIR = os.path.dirname(os.path.abspath(__file__))
_PINN_DIR = os.path.dirname(_VAL_DIR)
_BACKEND_DIR = os.path.dirname(os.path.dirname(_PINN_DIR))
_PROJECT_ROOT = os.path.dirname(_BACKEND_DIR)
if _BACKEND_DIR not in sys.path:
    sys.path.insert(0, _BACKEND_DIR)

from decoy_backend.configuration.parameters import DEFAULT_BASELINE_ONNX, DEFAULT_CANDIDATE_ONNX
from decoy_backend.physics import fossen_dynamics as fossen
from decoy_backend.physics import math_utils
from decoy_backend.simulation.backend import AUVSimulationBackend

FIG_DIR = os.path.join(_VAL_DIR, "figures")
TBL_DIR = os.path.join(_VAL_DIR, "tables")
RES_DIR = os.path.join(_VAL_DIR, "results")
for _d in (FIG_DIR, TBL_DIR, RES_DIR):
    os.makedirs(_d, exist_ok=True)

AXES_NAMES = ["Surge X", "Sway Y", "Heave Z", "Roll K", "Pitch M", "Yaw N"]
AXES_UNITS = ["N", "N", "N", "N*m", "N*m", "N*m"]
TOL_THRESHOLDS = [10.0, 10.0, 10.0, 10.0, 10.0, 10.0]


def run_pinn_validation() -> dict:
    t_start = time.perf_counter()
    h5_path = os.path.join(_PROJECT_ROOT, "datasets", "raw", "sota_auv_dataset.h5")
    with h5py.File(h5_path, "r") as hf:
        raw = hf["dataset"][:].astype(np.float32)

    x_all = raw[:, 0:12].copy()
    x_all[:, 5] = (x_all[:, 5] + np.pi) % (2.0 * np.pi) - np.pi
    env_all = raw[:, 12:17].copy()
    u_all = raw[:, 17:23].copy()
    tau_dist_all = raw[:, 23:29].copy()
    next_x_all = raw[:, 44:56].copy()
    valid = np.abs(next_x_all[:, 2] - x_all[:, 2]) < 5.0
    x_all, env_all, u_all, tau_dist_all = x_all[valid], env_all[valid], u_all[valid], tau_dist_all[valid]

    # Exact same 85/15 split as training scripts
    rng = np.random.default_rng(42)
    perm = rng.permutation(len(x_all))
    n_train = int(0.85 * len(x_all))
    val_idx = perm[n_train:]

    stride = max(1, len(val_idx) // 5000)
    eval_idx = val_idx[0::stride][:5000]
    x_ev = x_all[eval_idx]
    env_ev = env_all[eval_idx]
    u_ev = u_all[eval_idx]
    td_ev = tau_dist_all[eval_idx]

    s_v1 = ort.InferenceSession(DEFAULT_BASELINE_ONNX, providers=["CPUExecutionProvider"])
    s_v2 = ort.InferenceSession(DEFAULT_CANDIDATE_ONNX, providers=["CPUExecutionProvider"])

    n_ev = len(eval_idx)
    true_inert = np.zeros((n_ev, 6), dtype=np.float64)
    v1_inert = np.zeros((n_ev, 6), dtype=np.float64)
    v2_inert = np.zeros((n_ev, 6), dtype=np.float64)
    v1_td = np.zeros((n_ev, 6), dtype=np.float64)
    v2_td = np.zeros((n_ev, 6), dtype=np.float64)
    skew_v1, skew_v2 = np.zeros(n_ev), np.zeros(n_ev)
    lat_v1, lat_v2 = np.zeros(n_ev), np.zeros(n_ev)
    diss_v1, diss_v2 = 0, 0

    for i in range(n_ev):
        nu = x_ev[i, 6:12].astype(np.float64)
        rho = float(env_ev[i, 2])
        visc = math_utils.compute_seawater_viscosity(float(env_ev[i, 0]), float(env_ev[i, 1]))
        c_t = fossen.compute_coriolis(nu, rho=rho)
        d_t = -fossen.compute_damping(nu, rho=rho, viscosity=visc)
        true_inert[i] = c_t + d_t

        inp = {"state_x": x_ev[i : i + 1], "env_params": env_ev[i : i + 1], "control_u": u_ev[i : i + 1]}
        t0 = time.perf_counter()
        _, C1, D1, td1 = s_v1.run(None, inp)
        lat_v1[i] = (time.perf_counter() - t0) * 1000.0

        t0 = time.perf_counter()
        _, C2, D2, td2 = s_v2.run(None, inp)
        lat_v2[i] = (time.perf_counter() - t0) * 1000.0

        v1_inert[i] = C1[0] @ nu + D1[0] @ nu
        v2_inert[i] = C2[0] @ nu + D2[0] @ nu
        v1_td[i] = td1[0]
        v2_td[i] = td2[0]
        skew_v1[i] = abs(float(nu @ (C1[0] @ nu)))
        skew_v2[i] = abs(float(nu @ (C2[0] @ nu)))
        if float(nu @ (D1[0] @ nu)) < -1e-5:
            diss_v1 += 1
        if float(nu @ (D2[0] @ nu)) < -1e-5:
            diss_v2 += 1

    def _axis_metrics(y_true: np.ndarray, y_pred: np.ndarray) -> dict:
        res = y_pred - y_true
        mae = np.mean(np.abs(res), axis=0)
        rmse = np.sqrt(np.mean(res ** 2, axis=0))
        ss_res = np.sum(res ** 2, axis=0)
        ss_tot = np.sum((y_true - np.mean(y_true, axis=0)) ** 2, axis=0) + 1e-9
        r2 = 1.0 - ss_res / ss_tot
        tol_acc = [float(np.mean(np.abs(res[:, k]) <= TOL_THRESHOLDS[k])) for k in range(6)]
        return {"mae": mae, "rmse": rmse, "r2": r2, "tol_acc": tol_acc, "res": res}

    m1 = _axis_metrics(true_inert, v1_inert)
    m2 = _axis_metrics(true_inert, v2_inert)

    # Event-detection threshold check on NNDO surge disturbance |tau_dX| > 15 N
    y_evt_true = np.abs(td_ev[:, 0]) > 15.0
    y_evt_pred = np.abs(v2_td[:, 0]) > 15.0
    tp = int(np.sum(y_evt_true & y_evt_pred))
    fp = int(np.sum((~y_evt_true) & y_evt_pred))
    fn = int(np.sum(y_evt_true & (~y_evt_pred)))
    tn = int(np.sum((~y_evt_true) & (~y_evt_pred)))
    evt_acc = (tp + tn) / max(n_ev, 1)
    evt_prec = tp / max(tp + fp, 1)
    evt_rec = tp / max(tp + fn, 1)
    evt_f1 = 2.0 * evt_prec * evt_rec / max(evt_prec + evt_rec, 1e-9)

    # Fig 1: Dataset & Feature Correlation Matrix
    feat_names = ["u", "v", "w", "p", "q", "r", "T (C)", "S (PSU)", "rho", "Aft RPM", "tau_dX", "tau_dY"]
    feat_mat = np.column_stack([x_ev[:, 6:12], env_ev[:, 0:3], u_ev[:, 0:1], td_ev[:, 0:2]])
    corr = np.corrcoef(feat_mat, rowvar=False)

    fig, axes = plt.subplots(2, 2, figsize=(13, 10), dpi=130)
    axes[0, 0].hist(x_ev[:, 6], bins=45, color="#1D4ED8", alpha=0.80, label="Surge u (m/s)")
    axes[0, 0].hist(x_ev[:, 7], bins=45, color="#0F766E", alpha=0.70, label="Sway v (m/s)")
    axes[0, 0].set_title(f"Held-Out Body Velocity Distributions (N={n_ev})")
    axes[0, 0].set_xlabel("Velocity (m/s)")
    axes[0, 0].set_ylabel("Count")
    axes[0, 0].legend(fontsize=8)

    axes[0, 1].hist(env_ev[:, 2], bins=40, color="#334155", alpha=0.85)
    axes[0, 1].set_title("Held-Out Seawater Density Distribution")
    axes[0, 1].set_xlabel("Density rho (kg/m^3)")
    axes[0, 1].set_ylabel("Count")

    axes[1, 0].hist(true_inert[:, 0], bins=45, color="#0284C7", alpha=0.75, label="Fossen Surge Force (N)")
    axes[1, 0].hist(v2_inert[:, 0], bins=45, color="#0F766E", alpha=0.55, label="PINN v2 Surge Pred (N)")
    axes[1, 0].set_title("Surge Force Ground-Truth vs PINN v2 Output Distribution")
    axes[1, 0].set_xlabel("Generalized Force X (N)")
    axes[1, 0].set_ylabel("Count")
    axes[1, 0].legend(fontsize=8)

    im = axes[1, 1].imshow(corr, cmap="RdBu_r", vmin=-1.0, vmax=1.0)
    axes[1, 1].set_xticks(range(len(feat_names)))
    axes[1, 1].set_yticks(range(len(feat_names)))
    axes[1, 1].set_xticklabels(feat_names, rotation=45, ha="right", fontsize=8)
    axes[1, 1].set_yticklabels(feat_names, fontsize=8)
    axes[1, 1].set_title("Input Feature Correlation Matrix (Held-Out Slice)")
    fig.colorbar(im, ax=axes[1, 1], fraction=0.046)
    fig.suptitle("PINN Validation Dataset Distributions & Feature Correlations", fontsize=13, fontweight="bold")
    fig.tight_layout()
    fig.savefig(os.path.join(FIG_DIR, "fig01_pinn_dataset_and_correlations.png"))
    plt.close(fig)

    # Fig 2: 6-DOF Prediction vs Ground Truth Scatter Parity Plots (all 6 outputs)
    fig, axes = plt.subplots(2, 3, figsize=(15, 9), dpi=130)
    for k in range(6):
        ax = axes[k // 3, k % 3]
        lo, hi = np.percentile(true_inert[:, k], [1, 99])
        ax.scatter(true_inert[:, k], v1_inert[:, k], s=6, alpha=0.35, color="#94A3B8", label=f"v1 R2={m1['r2'][k]:.3f}")
        ax.scatter(true_inert[:, k], v2_inert[:, k], s=6, alpha=0.45, color="#1D4ED8", label=f"v2 R2={m2['r2'][k]:.3f}")
        ax.plot([lo, hi], [lo, hi], "k--", lw=1.0)
        ax.set_title(f"{AXES_NAMES[k]} ({AXES_UNITS[k]})")
        ax.set_xlabel(f"Fossen True ({AXES_UNITS[k]})")
        ax.set_ylabel(f"PINN Pred ({AXES_UNITS[k]})")
        ax.legend(fontsize=8)
        ax.grid(True, alpha=0.2)
    fig.suptitle(f"6-DOF PINN v1 vs v2 Parity Against Analytical Fossen (Held-Out N={n_ev})", fontsize=13, fontweight="bold")
    fig.tight_layout()
    fig.savefig(os.path.join(FIG_DIR, "fig02_pinn_v1_v2_parity_6dof.png"))
    plt.close(fig)

    # Fig 3: Residuals (Histograms, Boxplots, Speed Sensitivity, Skew Work)
    fig, axes = plt.subplots(2, 2, figsize=(13, 9), dpi=130)
    axes[0, 0].hist(m1["res"][:, 0], bins=50, alpha=0.5, color="#94A3B8", label=f"v1 RMSE={m1['rmse'][0]:.2f} N")
    axes[0, 0].hist(m2["res"][:, 0], bins=50, alpha=0.65, color="#1D4ED8", label=f"v2 RMSE={m2['rmse'][0]:.2f} N")
    axes[0, 0].set_title("Surge Residual Histogram (Pred - True)")
    axes[0, 0].set_xlabel("Residual Force (N)")
    axes[0, 0].set_ylabel("Count")
    axes[0, 0].legend(fontsize=8)

    axes[0, 1].boxplot([m2["res"][:, 0], m2["res"][:, 1], m2["res"][:, 2], m2["res"][:, 3]], tick_labels=["Surge X", "Sway Y", "Heave Z", "Roll K"])
    axes[0, 1].set_title("PINN v2 Residual Box Plots (Surge/Sway/Heave/Roll)")
    axes[0, 1].set_ylabel("Residual (N or N*m)")
    axes[0, 1].grid(True, alpha=0.25)

    axes[1, 0].scatter(np.abs(x_ev[:, 6]), np.abs(m2["res"][:, 0]), s=6, alpha=0.35, color="#0F766E")
    axes[1, 0].set_title("PINN v2 Surge Absolute Error vs Speed |u|")
    axes[1, 0].set_xlabel("|u| (m/s)")
    axes[1, 0].set_ylabel("|Pred - True| (N)")
    axes[1, 0].grid(True, alpha=0.25)

    axes[1, 1].boxplot([np.log10(np.maximum(skew_v1, 1e-16)), np.log10(np.maximum(skew_v2, 1e-16))], tick_labels=["PINN v1", "PINN v2 (Skew)"])
    axes[1, 1].set_title("Coriolis Skew-Symmetry Work log10(|nu^T C nu|)")
    axes[1, 1].set_ylabel("log10(|Work|) (W)")
    axes[1, 1].grid(True, alpha=0.25)

    fig.suptitle("PINN Residual Distributions, Speed Error & Skew-Symmetry Verification", fontsize=13, fontweight="bold")
    fig.tight_layout()
    fig.savefig(os.path.join(FIG_DIR, "fig03_pinn_residuals_and_distributions.png"))
    plt.close(fig)

    # Fig 4: OOD Temperature/Salinity & Pitch Sweep + v1 vs v2 Ablation Bar Chart
    pitches = np.linspace(0.0, 90.0, 19)
    raw_ood, gated_ood = [], []
    b_ood = AUVSimulationBackend(dt=0.05, controller_mode="pinn", enable_onnx_diag=True)
    for pd_deg in pitches:
        xt = np.zeros(12)
        xt[2] = 20.0
        xt[4] = np.radians(pd_deg)
        xt[6] = 0.5
        out = b_ood.query_onnx_diagnostics(xt, b_ood.current_env, np.zeros(6))
        raw_norm = float(np.linalg.norm(out[0][0] @ np.ones(6) - (fossen.M_TOTAL @ np.ones(6))))
        gate = float(np.clip(1.0 - (pd_deg - 35.0) / 20.0, 0.0, 1.0))
        raw_ood.append(raw_norm)
        gated_ood.append(raw_norm * gate)

    # Temperature/Salinity OOD vs In-Dist check
    temps_ood = np.linspace(0.0, 35.0, 15)
    ts_errs_v1, ts_errs_v2 = [], []
    bx = np.array([[0, 0, 50, 0, 0, 0, 1.0, 0.2, -0.1, 0, 0, 0.1]], dtype=np.float32)
    bu = np.array([[800, 0, 0, 0, 0, 0]], dtype=np.float32)
    nu_bx = bx[0, 6:12].astype(np.float64)
    for t_c in temps_ood:
        sal = 28.0 + (t_c / 35.0) * 14.0
        rho = math_utils.compute_seawater_density(float(t_c), float(sal), 50.0)
        visc = math_utils.compute_seawater_viscosity(float(t_c), float(sal))
        c_s = math_utils.compute_medwin_sound_speed(float(t_c), float(sal), 50.0)
        env_t = np.array([[t_c, sal, rho, c_s, 0.0]], dtype=np.float32)
        true_b = fossen.compute_coriolis(nu_bx, rho=rho) - fossen.compute_damping(nu_bx, rho=rho, viscosity=visc)
        _, C1, D1, _ = s_v1.run(None, {"state_x": bx, "env_params": env_t, "control_u": bu})
        _, C2, D2, _ = s_v2.run(None, {"state_x": bx, "env_params": env_t, "control_u": bu})
        ts_errs_v1.append(float(np.linalg.norm((C1[0] @ nu_bx + D1[0] @ nu_bx) - true_b)))
        ts_errs_v2.append(float(np.linalg.norm((C2[0] @ nu_bx + D2[0] @ nu_bx) - true_b)))

    fig, axes = plt.subplots(1, 3, figsize=(15, 4.6), dpi=130)
    idx_4 = np.arange(4)
    axes[0].bar(idx_4 - 0.18, m1["rmse"][:4], width=0.35, color="#94A3B8", label="v1 Baseline")
    axes[0].bar(idx_4 + 0.18, m2["rmse"][:4], width=0.35, color="#1D4ED8", label="v2 Conditioned")
    axes[0].set_xticks(idx_4)
    axes[0].set_xticklabels(["Surge", "Sway", "Heave", "Roll"])
    axes[0].set_title("Ablation: v1 vs v2 RMSE (Primary 4 DOFs)")
    axes[0].set_ylabel("RMSE (N or N*m)")
    axes[0].legend(fontsize=8)
    axes[0].grid(True, alpha=0.25)

    axes[1].plot(temps_ood, ts_errs_v1, "o--", color="#94A3B8", label="v1 Raw Z-Score")
    axes[1].plot(temps_ood, ts_errs_v2, "s-", color="#0F766E", label="v2 Dimless Cond.")
    axes[1].axvspan(10.0, 26.0, color="#E2E8F0", alpha=0.5, label="In-Dist T Core")
    axes[1].set_title("OOD Generalization Across Temp/Salinity")
    axes[1].set_xlabel("Temperature (deg C, S=28..42 PSU)")
    axes[1].set_ylabel("6-DOF Force Error Norm")
    axes[1].legend(fontsize=8)
    axes[1].grid(True, alpha=0.25)

    axes[2].plot(pitches, raw_ood, "o-", color="#94A3B8", label="Raw OOD Inertia Drift")
    axes[2].plot(pitches, gated_ood, "s-", color="#0F766E", label="Pitch-Gated Authority")
    axes[2].axvline(35.0, color="#DC2626", ls=":", label="Gate Start (35 deg)")
    axes[2].set_title("High-Pitch OOD Sensitivity & Smooth Gate")
    axes[2].set_xlabel("Pitch Angle (deg)")
    axes[2].set_ylabel("Attenuated Drift Norm")
    axes[2].legend(fontsize=8)
    axes[2].grid(True, alpha=0.25)

    fig.suptitle("PINN v1 vs v2 Ablation & Out-of-Distribution Generalization", fontsize=13, fontweight="bold")
    fig.tight_layout()
    fig.savefig(os.path.join(FIG_DIR, "fig04_pinn_ood_and_generalization.png"))
    plt.close(fig)

    # Fig 5: Latency & NNDO Event Confusion Matrix
    cm = np.array([[tn, fp], [fn, tp]])
    fig, axes = plt.subplots(1, 2, figsize=(12, 4.6), dpi=130)
    axes[0].boxplot([lat_v1, lat_v2], tick_labels=["PINN v1 ONNX", "PINN v2 ONNX"])
    axes[0].set_title(f"Single-Step CPU Inference Latency (N={n_ev})")
    axes[0].set_ylabel("Inference Time (ms)")
    axes[0].grid(True, alpha=0.25)

    im = axes[1].imshow(cm, cmap="Blues")
    axes[1].set_xticks([0, 1])
    axes[1].set_yticks([0, 1])
    axes[1].set_xticklabels(["Pred Normal", "Pred |tau_dX|>15N"])
    axes[1].set_yticklabels(["True Normal", "True |tau_dX|>15N"])
    axes[1].set_title(f"NNDO High-Disturbance Detection (F1={evt_f1:.3f})")
    for r in range(2):
        for c in range(2):
            axes[1].text(c, r, str(cm[r, c]), ha="center", va="center", color="black", fontsize=11, fontweight="bold")
    fig.colorbar(im, ax=axes[1], fraction=0.046)

    fig.suptitle("PINN Runtime Latency & NNDO Disturbance Event Diagnostics", fontsize=13, fontweight="bold")
    fig.tight_layout()
    fig.savefig(os.path.join(FIG_DIR, "fig05_pinn_latency_and_nndo_diagnostics.png"))
    plt.close(fig)

    results = {
        "evaluation_date": datetime.date.today().isoformat(),
        "dataset": "datasets/raw/sota_auv_dataset.h5",
        "dataset_total_rows": int(raw.shape[0]),
        "held_out_val_pool": int(len(val_idx)),
        "eval_sample_size": int(n_ev),
        "split_type": "Held-out 15% validation split (rng=default_rng(42), uniformly strided N=5000)",
        "v1_metrics": {
            "mae_6dof": [round(float(x), 4) for x in m1["mae"]],
            "rmse_6dof": [round(float(x), 4) for x in m1["rmse"]],
            "r2_6dof": [round(float(x), 5) for x in m1["r2"]],
            "within_10_unit_tolerance_acc": [round(float(x), 4) for x in m1["tol_acc"]],
            "coriolis_skew_err_mean_W": round(float(np.mean(skew_v1)), 6),
            "dissipation_violations": int(diss_v1),
            "latency_mean_ms": round(float(np.mean(lat_v1)), 4),
            "latency_p95_ms": round(float(np.percentile(lat_v1, 95)), 4),
        },
        "v2_metrics": {
            "mae_6dof": [round(float(x), 4) for x in m2["mae"]],
            "rmse_6dof": [round(float(x), 4) for x in m2["rmse"]],
            "r2_6dof": [round(float(x), 5) for x in m2["r2"]],
            "within_10_unit_tolerance_acc": [round(float(x), 4) for x in m2["tol_acc"]],
            "coriolis_skew_err_mean_W": float(f"{np.mean(skew_v2):.3e}"),
            "dissipation_violations": int(diss_v2),
            "latency_mean_ms": round(float(np.mean(lat_v2)), 4),
            "latency_p95_ms": round(float(np.percentile(lat_v2, 95)), 4),
            "ood_ts_error_norm_mean": round(float(np.mean(ts_errs_v2)), 4),
        },
        "regression_classification_note": "Precision, Recall, and F1 are N/A for continuous hydrodynamic matrix regression; computed separately below only for the binary |tau_dX|>15 N threshold event.",
        "nndo_high_disturbance_event_detection": {
            "threshold_N": 15.0,
            "accuracy": round(float(evt_acc), 4),
            "precision": round(float(evt_prec), 4),
            "recall": round(float(evt_rec), 4),
            "f1_score": round(float(evt_f1), 4),
            "confusion_matrix": {"tn": tn, "fp": fp, "fn": fn, "tp": tp},
        },
        "runtime_sec": round(time.perf_counter() - t_start, 2),
    }

    with open(os.path.join(RES_DIR, "pinn_validation_results.json"), "w", encoding="utf-8") as fp:
        json.dump(results, fp, indent=2)

    with open(os.path.join(TBL_DIR, "pinn_per_axis_metrics.csv"), "w", newline="", encoding="utf-8") as fp:
        w = csv.writer(fp)
        w.writerow(["axis", "units", "v1_mae", "v1_rmse", "v1_r2", "v2_mae", "v2_rmse", "v2_r2"])
        for k in range(6):
            w.writerow([
                AXES_NAMES[k], AXES_UNITS[k],
                round(float(m1["mae"][k]), 4), round(float(m1["rmse"][k]), 4), round(float(m1["r2"][k]), 5),
                round(float(m2["mae"][k]), 4), round(float(m2["rmse"][k]), 4), round(float(m2["r2"][k]), 5),
            ])

    with open(os.path.join(TBL_DIR, "pinn_tolerance_accuracy.csv"), "w", newline="", encoding="utf-8") as fp:
        w = csv.writer(fp)
        w.writerow(["axis", "tolerance", "units", "v1_acc_within_tol", "v2_acc_within_tol"])
        for k in range(6):
            w.writerow([AXES_NAMES[k], TOL_THRESHOLDS[k], AXES_UNITS[k], round(float(m1["tol_acc"][k]), 4), round(float(m2["tol_acc"][k]), 4)])

    print(json.dumps(results, indent=2))
    return results


if __name__ == "__main__":
    run_pinn_validation()
