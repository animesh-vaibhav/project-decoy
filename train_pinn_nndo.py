"""Train a physically calibrated 6-DOF PINN + NNDO surrogate on sota_auv_dataset.h5
and export sota_pinn_nndo.onnx + pinn_scalers.pt with embedded input normalization.
"""

import argparse
import os
import time

import h5py
import numpy as np
import torch
import torch.nn as nn

import sota_auv_generator as fossen

BASE_DIR = os.path.dirname(os.path.abspath(__file__))
DEFAULT_H5 = os.path.join(BASE_DIR, "sota_auv_dataset.h5")
DEFAULT_ONNX = os.path.join(BASE_DIR, "sota_pinn_nndo.onnx")
DEFAULT_SCALERS = os.path.join(BASE_DIR, "pinn_scalers.pt")


def wrap_angle_np(rad: np.ndarray) -> np.ndarray:
    """Wrap angles in radians into [-pi, pi]."""
    return (rad + np.pi) % (2.0 * np.pi) - np.pi


def skew_batch(v: np.ndarray) -> np.ndarray:
    """Build (N, 3, 3) skew-symmetric matrices S(v) such that S(v) @ b == v x b."""
    N = v.shape[0]
    S = np.zeros((N, 3, 3), dtype=np.float32)
    S[:, 0, 1] = -v[:, 2]
    S[:, 0, 2] = v[:, 1]
    S[:, 1, 0] = v[:, 2]
    S[:, 1, 2] = -v[:, 0]
    S[:, 2, 0] = -v[:, 1]
    S[:, 2, 1] = v[:, 0]
    return S


def compute_fossen_targets(x: np.ndarray, env: np.ndarray, u: np.ndarray, next_x: np.ndarray, dt: float = 0.05):
    """Compute analytical Fossen M, C(nu), D(nu), restoring forces, and actuator forces."""
    N = x.shape[0]
    nu = x[:, 6:12]
    next_nu = next_x[:, 6:12]

    M_true = np.broadcast_to(fossen.M_TOTAL.astype(np.float32), (N, 6, 6)).copy()

    # Skew-symmetric Coriolis matrix C(nu) matching fossen.compute_coriolis(nu)
    m_lin = np.array([
        fossen.MASS_DRY - fossen.X_u_dot,
        fossen.MASS_DRY - fossen.Y_v_dot,
        fossen.MASS_DRY - fossen.Z_w_dot,
    ], dtype=np.float32)
    m_ang = np.array([
        fossen.I_XX - fossen.K_p_dot,
        fossen.I_YY - fossen.M_q_dot,
        fossen.I_ZZ - fossen.N_r_dot,
    ], dtype=np.float32)
    p_lin = nu[:, 0:3] * m_lin
    pi_ang = nu[:, 3:6] * m_ang
    S_p = skew_batch(p_lin)
    S_pi = skew_batch(pi_ang)

    C_true = np.zeros((N, 6, 6), dtype=np.float32)
    C_true[:, 0:3, 3:6] = -S_p
    C_true[:, 3:6, 0:3] = -S_p
    C_true[:, 3:6, 3:6] = -S_pi

    # Diagonal hydrodynamic damping matrix D(nu) = diag(D_LIN + D_QUAD * |nu|)
    d_diag = fossen.D_LIN.astype(np.float32) + fossen.D_QUAD.astype(np.float32) * np.abs(nu)
    D_true = np.zeros((N, 6, 6), dtype=np.float32)
    idx = np.arange(6)
    D_true[:, idx, idx] = d_diag

    # Restoring vector g(eta)
    phi, theta = x[:, 3], x[:, 4]
    rho = env[:, 2]
    vbs = env[:, 4]
    W = np.float32(fossen.MASS_DRY * fossen.GRAVITY)
    B = rho * np.float32(fossen.GRAVITY) * (np.float32(fossen.VOLUME_BASE) + vbs)

    g_eta = np.zeros((N, 6), dtype=np.float32)
    g_eta[:, 0] = (W - B) * np.sin(theta)
    g_eta[:, 1] = -(W - B) * np.cos(theta) * np.sin(phi)
    g_eta[:, 2] = -(W - B) * np.cos(theta) * np.cos(phi)
    g_eta[:, 3] = (fossen.Z_G * W - fossen.Z_B * B) * np.cos(theta) * np.sin(phi)
    g_eta[:, 4] = (fossen.Z_G * W - fossen.Z_B * B) * np.sin(theta)

    # Actuator generalized forces tau_act
    u_surge = nu[:, 0]
    aft_rpm, lat_cmd = u[:, 0], u[:, 1]
    d1, d2, d3, d4 = u[:, 2], u[:, 3], u[:, 4], u[:, 5]
    surge_thrust = 1.65e-4 * aft_rpm * np.abs(aft_rpm) - 1.2 * u_surge * np.abs(u_surge)
    sway_thrust = lat_cmd * np.exp(-1.4 * np.abs(u_surge))
    speed_sq = np.maximum(np.sum(nu[:, 0:3] ** 2, axis=1), 0.05)
    fin_k = 0.5 * rho * speed_sq * 0.024 * 0.95 * 1.85
    tau_act = np.zeros((N, 6), dtype=np.float32)
    tau_act[:, 0] = surge_thrust
    tau_act[:, 1] = sway_thrust
    tau_act[:, 3] = fin_k * (d1 - d2 + d3 - d4) * 0.25
    tau_act[:, 4] = fin_k * (d1 + d2 - d3 - d4) * 0.25
    tau_act[:, 5] = fin_k * (-d1 + d2 + d3 - d4) * 0.25

    nu_dot = (next_nu - nu) / np.float32(dt)
    return M_true, C_true, D_true, g_eta, tau_act, nu_dot


class CalibratedPINN_NNDO(nn.Module):
    """ONNX-exportable PINN + NNDO model with embedded feature normalization."""

    def __init__(
        self,
        x_mean: torch.Tensor,
        x_std: torch.Tensor,
        env_mean: torch.Tensor,
        env_std: torch.Tensor,
        u_mean: torch.Tensor,
        u_std: torch.Tensor,
    ):
        super().__init__()
        self.register_buffer("x_mean", x_mean.float())
        self.register_buffer("x_std", torch.clamp(x_std.float(), min=1e-4))
        self.register_buffer("env_mean", env_mean.float())
        self.register_buffer("env_std", torch.clamp(env_std.float(), min=1e-4))
        self.register_buffer("u_mean", u_mean.float())
        self.register_buffer("u_std", torch.clamp(u_std.float(), min=1e-4))
        self.register_buffer("eye6", torch.eye(6, dtype=torch.float32).unsqueeze(0) * 1e-3)

        # Learned inertial Cholesky base + small env/velocity residual so M_dyn stays physically conditioned across operating velocities
        self.L_base = nn.Parameter(torch.eye(6, dtype=torch.float32) * 10.0)

        # Hydrodynamic M, C(nu), D(nu) are invariant to Earth-frame position/attitude:
        # feed only normalized body-frame velocities nu (6) + env_params (5) = 11 features.
        self.hydro_net = nn.Sequential(
            nn.Linear(11, 128),
            nn.GELU(),
            nn.Linear(128, 128),
            nn.GELU(),
            nn.Linear(128, 108),
        )
        self.nndo_net = nn.Sequential(
            nn.Linear(18, 64),
            nn.GELU(),
            nn.Linear(64, 6),
        )

    def forward(self, state_x: torch.Tensor, env_params: torch.Tensor, control_u: torch.Tensor):
        x_norm = (state_x - self.x_mean) / self.x_std
        env_norm = (env_params - self.env_mean) / self.env_std
        u_norm = (control_u - self.u_mean) / self.u_std

        hydro_in = torch.cat([x_norm[:, 6:12], env_norm], dim=1)
        hydro_out = self.hydro_net(hydro_in)

        L = self.L_base.unsqueeze(0) + 0.01 * hydro_out[:, 0:36].reshape(-1, 6, 6)
        M_dyn = torch.matmul(L, L.transpose(1, 2)) + self.eye6
        C_dyn = hydro_out[:, 36:72].reshape(-1, 6, 6)
        D_dyn = hydro_out[:, 72:108].reshape(-1, 6, 6)

        nndo_in = torch.cat([x_norm, u_norm], dim=1)
        tau_d_hat = self.nndo_net(nndo_in)
        return M_dyn, C_dyn, D_dyn, tau_d_hat


def train_and_export(
    h5_path: str = DEFAULT_H5,
    onnx_path: str = DEFAULT_ONNX,
    scalers_path: str = DEFAULT_SCALERS,
    epochs: int = 25,
    batch_size: int = 2048,
    lr: float = 4e-3,
    max_samples: int = 250000,
):
    """Train calibrated PINN+NNDO model and export ONNX + scaler tensors."""
    t_start = time.perf_counter()
    with h5py.File(h5_path, "r") as f:
        raw = f["dataset"][:max_samples].astype(np.float32)

    x = raw[:, 0:12].copy()
    x[:, 5] = wrap_angle_np(x[:, 5])
    env = raw[:, 12:17].copy()
    u = raw[:, 17:23].copy()
    tau_dist = raw[:, 23:29].copy()
    next_x = raw[:, 44:56].copy()
    next_x[:, 5] = wrap_angle_np(next_x[:, 5])

    # Mask out boundary-reset rows (where depth jumped outside [1, 480]m)
    valid_mask = np.abs(next_x[:, 2] - x[:, 2]) < 5.0
    x, env, u, tau_dist, next_x = (
        x[valid_mask],
        env[valid_mask],
        u[valid_mask],
        tau_dist[valid_mask],
        next_x[valid_mask],
    )

    M_true, C_true, D_true, g_eta, tau_act, nu_dot = compute_fossen_targets(x, env, u, next_x)

    # 85/15 train/val split
    rng = np.random.default_rng(42)
    perm = rng.permutation(len(x))
    n_train = int(0.85 * len(x))
    tr_idx, va_idx = perm[:n_train], perm[n_train:]

    x_mean = torch.from_numpy(x[tr_idx].mean(axis=0))
    x_std = torch.from_numpy(x[tr_idx].std(axis=0))
    env_mean = torch.from_numpy(env[tr_idx].mean(axis=0))
    env_std = torch.from_numpy(env[tr_idx].std(axis=0))
    u_mean = torch.from_numpy(u[tr_idx].mean(axis=0))
    u_std = torch.from_numpy(u[tr_idx].std(axis=0))

    model = CalibratedPINN_NNDO(x_mean, x_std, env_mean, env_std, u_mean, u_std)
    other_params = [p for n, p in model.named_parameters() if n != "L_base"]
    optimizer = torch.optim.AdamW(
        [
            {"params": [model.L_base], "lr": 0.02, "weight_decay": 0.0},
            {"params": other_params, "lr": lr, "weight_decay": 1e-5},
        ]
    )
    scheduler = torch.optim.lr_scheduler.CosineAnnealingLR(optimizer, T_max=epochs)

    # Pre-convert tensors for fast CPU mini-batching
    tx = torch.from_numpy(x)
    tenv = torch.from_numpy(env)
    tu = torch.from_numpy(u)
    ttd = torch.from_numpy(tau_dist)
    tM = torch.from_numpy(M_true)
    tC = torch.from_numpy(C_true)
    tD = torch.from_numpy(D_true)
    tg = torch.from_numpy(g_eta)
    tact = torch.from_numpy(tau_act)
    tnudot = torch.from_numpy(nu_dot)

    mse_fn = nn.MSELoss()
    l1_fn = nn.L1Loss()

    for epoch in range(1, epochs + 1):
        model.train()
        ep_perm = tr_idx[rng.permutation(n_train)]
        total_loss = 0.0
        steps = 0
        for s in range(0, n_train, batch_size):
            b = ep_perm[s : s + batch_size]
            bx, benv, bu = tx[b], tenv[b], tu[b]
            M_p, C_p, D_p, td_p = model(bx, benv, bu)

            nu = bx[:, 6:12].unsqueeze(2)
            nud = tnudot[b].unsqueeze(2)
            # Physics residual: M*nu_dot + C*nu + D*nu + g - tau_act - tau_dist
            lhs = torch.bmm(M_p, nud) + torch.bmm(C_p, nu) + torch.bmm(D_p, nu)
            rhs = tact[b] + ttd[b] - tg[b]

            # Elementwise scale-normalized MSE so small inertias (Ixx=1.0) and large masses (250) converge equally well
            m_scale = torch.abs(tM[b]) + 1.0
            loss_m = mse_fn(M_p / m_scale, tM[b] / m_scale) + 0.05 * l1_fn(M_p, tM[b])
            loss_c = mse_fn(C_p / 25.0, tC[b] / 25.0) + 0.05 * l1_fn(C_p, tC[b])
            loss_d = mse_fn(D_p / 25.0, tD[b] / 25.0) + 0.05 * l1_fn(D_p, tD[b])
            loss_phys = mse_fn(lhs.squeeze(2) / 50.0, rhs / 50.0)
            loss_nndo = mse_fn(td_p / 20.0, ttd[b] / 20.0)
            loss = loss_m + loss_c + loss_d + 0.25 * loss_phys + 0.05 * loss_nndo

            optimizer.zero_grad()
            loss.backward()
            optimizer.step()
            total_loss += float(loss.item())
            steps += 1
        scheduler.step()

    # Validation metrics
    model.eval()
    with torch.no_grad():
        M_v, C_v, D_v, td_v = model(tx[va_idx], tenv[va_idx], tu[va_idx])
        nu_v = tx[va_idx, 6:12].unsqueeze(2)
        c_force_pred = torch.bmm(C_v, nu_v).squeeze(2)
        c_force_true = torch.bmm(tC[va_idx], nu_v).squeeze(2)
        d_force_pred = torch.bmm(D_v, nu_v).squeeze(2)
        d_force_true = torch.bmm(tD[va_idx], nu_v).squeeze(2)

        m_mae = float((M_v - tM[va_idx]).abs().mean())
        c_mae = float((c_force_pred - c_force_true).abs().mean())
        d_mae = float((d_force_pred - d_force_true).abs().mean())

    # Save scalers
    torch.save(
        {
            "x_mean": x_mean,
            "x_std": x_std,
            "env_mean": env_mean,
            "env_std": env_std,
            "u_mean": u_mean,
            "u_std": u_std,
        },
        scalers_path,
    )

    # Export ONNX with static [1, *] shapes matching existing runtime contract
    dummy_x = torch.zeros(1, 12, dtype=torch.float32)
    dummy_env = torch.tensor([[15.0, 35.0, 1025.0, 1500.0, 0.0]], dtype=torch.float32)
    dummy_u = torch.zeros(1, 6, dtype=torch.float32)

    torch.onnx.export(
        model,
        (dummy_x, dummy_env, dummy_u),
        onnx_path,
        input_names=["state_x", "env_params", "control_u"],
        output_names=["M_dyn", "C_dyn", "D_dyn", "tau_d_hat"],
        opset_version=14,
        do_constant_folding=True,
    )

    elapsed = time.perf_counter() - t_start
    print(
        f"Training complete in {elapsed:.1f}s | Val MAE -> M: {m_mae:.4f}, C*nu: {c_mae:.4f}, D*nu: {d_mae:.4f}"
    )
    return {"m_mae": m_mae, "c_mae": c_mae, "d_mae": d_mae, "elapsed_s": elapsed}


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("--h5", default=DEFAULT_H5)
    parser.add_argument("--onnx", default=DEFAULT_ONNX)
    parser.add_argument("--scalers", default=DEFAULT_SCALERS)
    parser.add_argument("--epochs", type=int, default=25)
    args = parser.parse_args()
    train_and_export(args.h5, args.onnx, args.scalers, epochs=args.epochs)
