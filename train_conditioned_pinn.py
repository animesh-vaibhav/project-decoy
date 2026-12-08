"""Train and evaluate a physically conditioned 6-DOF Fossen PINN + NNDO candidate.

Design goals vs. baseline train_pinn_nndo.py:
1. Never overwrites baseline sota_pinn_nndo.onnx; exports to sota_pinn_nndo_v2.onnx.
2. Uses dimensionless environmental conditioning (rho / REF_RHO and mu / REF_VISCOSITY)
   instead of raw narrow-variance salinity/sound-speed z-scores, preventing OOD spikes.
3. Enforces exact Fossen physical structures by construction:
   - M_dyn: Symmetric Positive Definite via Cholesky L @ L^T + eps * I
   - C_dyn: Exact skew-symmetric generalized momentum form -> nu^T C(nu) nu == 0
   - D_dyn: Strictly dissipative SPD/positive-diagonal damping -> nu^T D(nu) nu >= 0
4. Supports both local execution and Kaggle GPU multi-epoch training, plus rich
   synthetic dataset augmentation spanning T in [0, 35] C and S in [28, 42] PSU.
"""

import argparse
import os
import time

import h5py
import numpy as np
import onnxruntime as ort
import torch
import torch.nn as nn

import sota_auv_generator as fossen

BASE_DIR = os.path.dirname(os.path.abspath(__file__))
DEFAULT_H5 = os.path.join(BASE_DIR, "sota_auv_dataset.h5")
DEFAULT_BASELINE_ONNX = os.path.join(BASE_DIR, "sota_pinn_nndo.onnx")
DEFAULT_CANDIDATE_ONNX = os.path.join(BASE_DIR, "sota_pinn_nndo_v2.onnx")


def _torch_seawater_viscosity_ratio(temp_c: torch.Tensor, salinity_psu: torch.Tensor) -> torch.Tensor:
    """Compute dimensionless seawater dynamic viscosity mu(T, S) / REF_VISCOSITY in PyTorch."""
    t = torch.clamp(temp_c, min=-2.0, max=40.0)
    s = torch.clamp(salinity_psu, min=0.0, max=45.0)
    mu_fresh = 1.791e-3 / (1.0 + 0.03368 * t + 0.000221 * (t * t))
    mu = mu_fresh * (1.0 + 0.0014 * s)
    return mu / float(fossen.REF_VISCOSITY)


def _torch_skew_batch(v: torch.Tensor) -> torch.Tensor:
    """Build (B, 3, 3) skew-symmetric matrix S(v) such that S(v) @ b == v x b."""
    zero = torch.zeros_like(v[:, 0])
    vx, vy, vz = v[:, 0], v[:, 1], v[:, 2]
    row0 = torch.stack([zero, -vz, vy], dim=1)
    row1 = torch.stack([vz, zero, -vx], dim=1)
    row2 = torch.stack([-vy, vx, zero], dim=1)
    return torch.stack([row0, row1, row2], dim=1)


def compute_conditioned_targets(
    x: np.ndarray,
    env: np.ndarray,
    u: np.ndarray,
    next_x: np.ndarray,
    dt: float = 0.05,
):
    """Compute analytical Fossen M(rho), C(nu, rho), D(nu, rho, mu), g(eta), tau_act, nu_dot."""
    N = x.shape[0]
    nu = x[:, 6:12]
    next_nu = next_x[:, 6:12]
    rho = env[:, 2]
    temp_c = env[:, 0]
    sal_psu = env[:, 1]
    vbs = env[:, 4]

    M_true = np.zeros((N, 6, 6), dtype=np.float32)
    C_true = np.zeros((N, 6, 6), dtype=np.float32)
    D_true = np.zeros((N, 6, 6), dtype=np.float32)

    rho_scale = (rho / float(fossen.REF_RHO)).astype(np.float32)
    visc_arr = np.array(
        [fossen.compute_seawater_viscosity(float(t), float(s)) for t, s in zip(temp_c, sal_psu)],
        dtype=np.float32,
    )
    visc_scale = visc_arr / float(fossen.REF_VISCOSITY)

    # M(rho) = M_rb + (rho / REF_RHO) * M_a
    M_rb = np.diag([fossen.MASS_DRY, fossen.MASS_DRY, fossen.MASS_DRY, fossen.I_XX, fossen.I_YY, fossen.I_ZZ]).astype(np.float32)
    M_rb[0, 4] = fossen.MASS_DRY * fossen.Z_G
    M_rb[1, 3] = -fossen.MASS_DRY * fossen.Z_G
    M_rb[3, 1] = -fossen.MASS_DRY * fossen.Z_G
    M_rb[4, 0] = fossen.MASS_DRY * fossen.Z_G
    M_a_ref = -np.diag([fossen.X_u_dot, fossen.Y_v_dot, fossen.Z_w_dot, fossen.K_p_dot, fossen.M_q_dot, fossen.N_r_dot]).astype(np.float32)
    M_true[:] = M_rb[None, :, :] + rho_scale[:, None, None] * M_a_ref[None, :, :]

    # Generalized momentum p_lin, pi_ang matching fossen.compute_coriolis (including Z_G)
    m_dry = np.float32(fossen.MASS_DRY)
    zg = np.float32(fossen.Z_G)
    u_v, v_v, w_v, p_v, q_v, r_v = [nu[:, i] for i in range(6)]
    p_rb = np.stack([m_dry * (u_v + q_v * zg), m_dry * (v_v - p_v * zg), m_dry * w_v], axis=1)
    pi_rb = np.stack(
        [np.float32(fossen.I_XX) * p_v - m_dry * zg * v_v, np.float32(fossen.I_YY) * q_v + m_dry * zg * u_v, np.float32(fossen.I_ZZ) * r_v],
        axis=1,
    )
    p_a = rho_scale[:, None] * (nu[:, 0:3] * np.array([-fossen.X_u_dot, -fossen.Y_v_dot, -fossen.Z_w_dot], dtype=np.float32))
    pi_a = rho_scale[:, None] * (nu[:, 3:6] * np.array([-fossen.K_p_dot, -fossen.M_q_dot, -fossen.N_r_dot], dtype=np.float32))
    p_tot = p_rb + p_a
    pi_tot = pi_rb + pi_a

    # Skew-symmetric block form: C(nu) = [[0, -S(p_tot)], [-S(p_tot), -S(pi_tot)]]
    from train_pinn_nndo import skew_batch

    S_p = skew_batch(p_tot)
    S_pi = skew_batch(pi_tot)
    C_true[:, 0:3, 3:6] = -S_p
    C_true[:, 3:6, 0:3] = -S_p
    C_true[:, 3:6, 3:6] = -S_pi

    # D(nu, rho, mu)
    d_diag = (
        visc_scale[:, None] * fossen.D_LIN.astype(np.float32)[None, :]
        + rho_scale[:, None] * fossen.D_QUAD.astype(np.float32)[None, :] * np.abs(nu)
    )
    idx = np.arange(6)
    D_true[:, idx, idx] = d_diag

    # Restoring vector g(eta)
    phi, theta = x[:, 3], x[:, 4]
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


class ConditionedFossenPINN(nn.Module):
    """Physics-structured, OOD-conditioned 6-DOF PINN + NNDO (same ONNX I/O contract)."""

    def __init__(self, nu_scale: torch.Tensor, u_mean: torch.Tensor, u_std: torch.Tensor):
        super().__init__()
        self.register_buffer("nu_scale", torch.clamp(nu_scale.float(), min=0.25))
        self.register_buffer("u_mean", u_mean.float())
        self.register_buffer("u_std", torch.clamp(u_std.float(), min=1e-4))
        self.register_buffer("eye6", torch.eye(6, dtype=torch.float32).unsqueeze(0) * 1e-3)
        self.register_buffer("zeros33", torch.zeros((1, 3, 3), dtype=torch.float32))
        self.register_buffer("diag_eye6", torch.eye(6, dtype=torch.float32).unsqueeze(0))

        # Cholesky inertia base
        self.L_base = nn.Parameter(torch.eye(6, dtype=torch.float32) * 10.0)

        # Inputs to hydro_net: nu_norm (6) + |nu_norm| (6) + (rho_ratio - 1)*10 (1) + (visc_ratio - 1) (1) = 14
        # Outputs: L_res (36) + generalized momentum [p_lin(3), pi_ang(3)] (6) + diag_damping (6) = 48
        self.hydro_net = nn.Sequential(
            nn.Linear(14, 128),
            nn.SiLU(),
            nn.Linear(128, 128),
            nn.SiLU(),
            nn.Linear(128, 48),
        )
        self.softplus = nn.Softplus()

        # Disturbance head using body velocity, normalized control, and dimensionless env
        self.nndo_net = nn.Sequential(
            nn.Linear(14, 64),
            nn.SiLU(),
            nn.Linear(64, 64),
            nn.SiLU(),
            nn.Linear(64, 6),
        )

    def forward(self, state_x: torch.Tensor, env_params: torch.Tensor, control_u: torch.Tensor):
        nu = state_x[:, 6:12]
        nu_norm = torch.clamp(nu / self.nu_scale, -5.0, 5.0)
        nu_abs = torch.abs(nu_norm)

        rho_ratio = torch.clamp(env_params[:, 2:3] / float(fossen.REF_RHO), 0.9, 1.1)
        visc_ratio = _torch_seawater_viscosity_ratio(env_params[:, 0:1], env_params[:, 1:2])

        rho_feat = (rho_ratio - 1.0) * 10.0
        visc_feat = visc_ratio - 1.0

        hydro_in = torch.cat([nu_norm, nu_abs, rho_feat, visc_feat], dim=1)
        hydro_out = self.hydro_net(hydro_in)

        # 1. SPD Mass matrix M_dyn = L L^T + eps I
        L = self.L_base.unsqueeze(0) + 0.02 * hydro_out[:, 0:36].reshape(-1, 6, 6)
        M_dyn = torch.matmul(L, L.transpose(1, 2)) + self.eye6

        # 2. Exact skew-symmetric Coriolis C_dyn -> nu^T C_dyn nu == 0
        p_lin = hydro_out[:, 36:39] * 100.0
        pi_ang = hydro_out[:, 39:42] * 10.0
        S_p = _torch_skew_batch(p_lin)
        S_pi = _torch_skew_batch(pi_ang)
        top = torch.cat([self.zeros33.expand(state_x.shape[0], -1, -1), -S_p], dim=2)
        bot = torch.cat([-S_p, -S_pi], dim=2)
        C_dyn = torch.cat([top, bot], dim=1)

        # 3. Strictly dissipative diagonal D_dyn >= 0
        d_diag = self.softplus(hydro_out[:, 42:48]) * 25.0 + 0.05
        D_dyn = self.diag_eye6 * d_diag.unsqueeze(2)

        # 4. NNDO head
        u_norm = torch.clamp((control_u - self.u_mean) / self.u_std, -5.0, 5.0)
        nndo_in = torch.cat([nu_norm, u_norm, rho_feat, visc_feat], dim=1)
        tau_d_hat = self.nndo_net(nndo_in)
        return M_dyn, C_dyn, D_dyn, tau_d_hat


def augment_environmental_samples(x: np.ndarray, env: np.ndarray, u: np.ndarray, tau_dist: np.ndarray, next_x: np.ndarray, rng):
    """Synthetically broaden T [0..35 C] and S [28..42 PSU] while preserving consistent next_x via RK4."""
    n_aug = min(40000, len(x) // 5)
    idx = rng.choice(len(x), size=n_aug, replace=False)
    xa = x[idx].copy()
    ua = u[idx].copy()
    tda = tau_dist[idx].copy()
    enva = env[idx].copy()

    T_new = rng.uniform(0.0, 35.0, size=n_aug).astype(np.float32)
    S_new = rng.uniform(28.0, 42.0, size=n_aug).astype(np.float32)
    depth = np.maximum(xa[:, 2], 0.1)
    rho_new = np.array([fossen.compute_seawater_density(float(t), float(s), float(z)) for t, s, z in zip(T_new, S_new, depth)], dtype=np.float32)
    c_new = np.array([fossen.compute_medwin_sound_speed(float(t), float(s), float(z)) for t, s, z in zip(T_new, S_new, depth)], dtype=np.float32)
    enva[:, 0] = T_new
    enva[:, 1] = S_new
    enva[:, 2] = rho_new
    enva[:, 3] = c_new

    nxa = np.zeros_like(xa)
    for i in range(n_aug):
        visc = fossen.compute_seawater_viscosity(float(T_new[i]), float(S_new[i]))
        nxa[i] = fossen.rk4_step(xa[i].astype(np.float64), ua[i], tda[i], float(enva[i, 4]), float(rho_new[i]), 0.05, viscosity=visc).astype(np.float32)

    return (
        np.concatenate([x, xa], axis=0),
        np.concatenate([env, enva], axis=0),
        np.concatenate([u, ua], axis=0),
        np.concatenate([tau_dist, tda], axis=0),
        np.concatenate([next_x, nxa], axis=0),
    )


def evaluate_onnx(onnx_path: str, x: np.ndarray, env: np.ndarray, u: np.ndarray, M_t: np.ndarray, C_t: np.ndarray, D_t: np.ndarray):
    """Evaluate ONNX model accuracy, Coriolis skew-symmetry, and OOD env stability."""
    sess = ort.InferenceSession(onnx_path, providers=["CPUExecutionProvider"])
    Ms, Cs, Ds = [], [], []
    for i in range(len(x)):
        m, c, d, _ = sess.run(None, {"state_x": x[i : i + 1], "env_params": env[i : i + 1], "control_u": u[i : i + 1]})
        Ms.append(m[0])
        Cs.append(c[0])
        Ds.append(d[0])
    Ms, Cs, Ds = np.array(Ms), np.array(Cs), np.array(Ds)
    nu = x[:, 6:12]
    c_pred = np.einsum("nij,nj->ni", Cs, nu)
    c_true = np.einsum("nij,nj->ni", C_t, nu)
    d_pred = np.einsum("nij,nj->ni", Ds, nu)
    d_true = np.einsum("nij,nj->ni", D_t, nu)
    skew_err = float(np.abs(np.einsum("ni,ni->n", nu, c_pred)).max())

    # OOD sensitivity check across wide salinity/temperature jump
    bx = np.array([[0, 0, 50, 0, 0, 0, 1.0, 0.2, -0.1, 0, 0, 0.1]], dtype=np.float32)
    bu = np.array([[800, 0, 0, 0, 0, 0]], dtype=np.float32)
    e1 = np.array([[4.0, 30.0, fossen.compute_seawater_density(4.0, 30.0, 50.0), 1465.0, 0.0]], dtype=np.float32)
    e2 = np.array([[30.0, 40.0, fossen.compute_seawater_density(30.0, 40.0, 50.0), 1550.0, 0.0]], dtype=np.float32)
    o1 = sess.run(None, {"state_x": bx, "env_params": e1, "control_u": bu})
    o2 = sess.run(None, {"state_x": bx, "env_params": e2, "control_u": bu})

    return {
        "mae_M": float(np.abs(Ms - M_t).mean()),
        "mae_C_nu": float(np.abs(c_pred - c_true).mean()),
        "mae_D_nu": float(np.abs(d_pred - d_true).mean()),
        "max_coriolis_work": skew_err,
        "ood_delta_M": float(np.abs(o2[0] - o1[0]).max()),
        "ood_delta_D": float(np.abs(o2[2] - o1[2]).max()),
    }


def train_and_benchmark(
    h5_path: str = DEFAULT_H5,
    candidate_onnx: str = DEFAULT_CANDIDATE_ONNX,
    baseline_onnx: str = DEFAULT_BASELINE_ONNX,
    epochs: int = 30,
    batch_size: int = 2048,
    lr: float = 4e-3,
    max_samples: int = 120000,
    augment: bool = True,
):
    device = torch.device("cuda" if torch.cuda.is_available() else "cpu")
    print(f"Training ConditionedFossenPINN on {device} (epochs={epochs}, max_samples={max_samples}, augment={augment})")
    t0 = time.perf_counter()

    with h5py.File(h5_path, "r") as f:
        raw = f["dataset"][:max_samples].astype(np.float32)

    x = raw[:, 0:12].copy()
    x[:, 5] = (x[:, 5] + np.pi) % (2.0 * np.pi) - np.pi
    env = raw[:, 12:17].copy()
    u = raw[:, 17:23].copy()
    tau_dist = raw[:, 23:29].copy()
    next_x = raw[:, 44:56].copy()
    next_x[:, 5] = (next_x[:, 5] + np.pi) % (2.0 * np.pi) - np.pi

    valid = np.abs(next_x[:, 2] - x[:, 2]) < 5.0
    x, env, u, tau_dist, next_x = x[valid], env[valid], u[valid], tau_dist[valid], next_x[valid]

    rng = np.random.default_rng(42)
    if augment:
        x, env, u, tau_dist, next_x = augment_environmental_samples(x, env, u, tau_dist, next_x, rng)

    M_true, C_true, D_true, g_eta, tau_act, nu_dot = compute_conditioned_targets(x, env, u, next_x)

    perm = rng.permutation(len(x))
    n_train = int(0.85 * len(x))
    tr_idx, va_idx = perm[:n_train], perm[n_train:]

    nu_scale = torch.from_numpy(x[tr_idx, 6:12].std(axis=0))
    u_mean = torch.from_numpy(u[tr_idx].mean(axis=0))
    u_std = torch.from_numpy(u[tr_idx].std(axis=0))

    model = ConditionedFossenPINN(nu_scale, u_mean, u_std).to(device)
    other_params = [p for n, p in model.named_parameters() if n != "L_base"]
    optimizer = torch.optim.AdamW(
        [
            {"params": [model.L_base], "lr": 0.02, "weight_decay": 0.0},
            {"params": other_params, "lr": lr, "weight_decay": 1e-5},
        ]
    )
    scheduler = torch.optim.lr_scheduler.CosineAnnealingLR(optimizer, T_max=epochs)

    tx = torch.from_numpy(x).to(device)
    tenv = torch.from_numpy(env).to(device)
    tu = torch.from_numpy(u).to(device)
    ttd = torch.from_numpy(tau_dist).to(device)
    tM = torch.from_numpy(M_true).to(device)
    tC = torch.from_numpy(C_true).to(device)
    tD = torch.from_numpy(D_true).to(device)
    tg = torch.from_numpy(g_eta).to(device)
    tact = torch.from_numpy(tau_act).to(device)
    tnudot = torch.from_numpy(nu_dot).to(device)

    mse_fn = nn.MSELoss()
    l1_fn = nn.L1Loss()

    for epoch in range(1, epochs + 1):
        model.train()
        ep_perm = tr_idx[rng.permutation(n_train)]
        for s in range(0, n_train, batch_size):
            b = torch.from_numpy(ep_perm[s : s + batch_size]).to(device)
            bx, benv, bu = tx[b], tenv[b], tu[b]
            M_p, C_p, D_p, td_p = model(bx, benv, bu)

            nu = bx[:, 6:12].unsqueeze(2)
            nud = tnudot[b].unsqueeze(2)
            lhs = torch.bmm(M_p, nud) + torch.bmm(C_p, nu) + torch.bmm(D_p, nu)
            rhs = tact[b] + ttd[b] - tg[b]

            m_scale = torch.abs(tM[b]) + 1.0
            loss_m = mse_fn(M_p / m_scale, tM[b] / m_scale) + 0.05 * l1_fn(M_p, tM[b])
            loss_c = mse_fn(C_p / 25.0, tC[b] / 25.0) + 0.05 * l1_fn(C_p, tC[b])
            loss_d = mse_fn(D_p / 25.0, tD[b] / 25.0) + 0.05 * l1_fn(D_p, tD[b])
            loss_phys = mse_fn(lhs.squeeze(2) / 50.0, rhs / 50.0)
            loss_nndo = mse_fn(td_p / 20.0, ttd[b] / 20.0)
            loss = loss_m + loss_c + loss_d + 0.35 * loss_phys + 0.05 * loss_nndo

            optimizer.zero_grad()
            loss.backward()
            optimizer.step()
        scheduler.step()

    model_cpu = model.cpu().eval()
    dummy_x = torch.zeros(1, 12, dtype=torch.float32)
    dummy_env = torch.tensor([[15.0, 35.0, 1025.0, 1500.0, 0.0]], dtype=torch.float32)
    dummy_u = torch.zeros(1, 6, dtype=torch.float32)
    torch.onnx.export(
        model_cpu,
        (dummy_x, dummy_env, dummy_u),
        candidate_onnx,
        input_names=["state_x", "env_params", "control_u"],
        output_names=["M_dyn", "C_dyn", "D_dyn", "tau_d_hat"],
        opset_version=18,
        do_constant_folding=True,
    )

    eval_idx = va_idx[:2000]
    cand_metrics = evaluate_onnx(candidate_onnx, x[eval_idx], env[eval_idx], u[eval_idx], M_true[eval_idx], C_true[eval_idx], D_true[eval_idx])
    print(f"Candidate ({candidate_onnx}) trained in {time.perf_counter() - t0:.1f}s -> {cand_metrics}")
    if os.path.exists(baseline_onnx):
        base_metrics = evaluate_onnx(baseline_onnx, x[eval_idx], env[eval_idx], u[eval_idx], M_true[eval_idx], C_true[eval_idx], D_true[eval_idx])
        print(f"Baseline  ({baseline_onnx}) -> {base_metrics}")
    return cand_metrics


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("--h5", default=DEFAULT_H5)
    parser.add_argument("--out", default=DEFAULT_CANDIDATE_ONNX)
    parser.add_argument("--epochs", type=int, default=30)
    parser.add_argument("--max-samples", type=int, default=120000)
    parser.add_argument("--no-augment", action="store_true")
    args = parser.parse_args()
    train_and_benchmark(
        h5_path=args.h5,
        candidate_onnx=args.out,
        epochs=args.epochs,
        max_samples=args.max_samples,
        augment=not args.no_augment,
    )
