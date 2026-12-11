"""ONNX Runtime inference and safety-gated residual blending for the 6-DOF PINN.

The exported ONNX model (`sota_pinn_nndo_v2.onnx`, or `v1` fallback) accepts physical
(unnormalized) tensors because feature normalization is embedded in the ONNX graph:
  - state_x:    float32[1, 12] -> [x, y, z, phi, theta, psi, u, v, w, p, q, r]
  - env_params: float32[1, 5]  -> [T(C), S(PSU), rho(kg/m^3), sound_c(m/s), vbs_vol(m^3)]
  - control_u:  float32[1, 6]  -> [aft_rpm, lat_thrust, fin1, fin2, fin3, fin4]
and returns (M_dyn[1,6,6], C_dyn[1,6,6], D_dyn[1,6,6], tau_d_hat[1,6]).
"""

from __future__ import annotations

import os
import time

import numpy as np
import onnxruntime as ort

from ..configuration.parameters import (
    DEFAULT_ONNX_PATH,
    D_LIN,
    D_QUAD,
    MAX_LAT_THRUST,
    REF_RHO,
)
from ..physics.math_utils import REF_VISCOSITY
from ..physics.propulsion import estimate_aft_rpm_from_surge


class PinnOnnxRuntime:
    """Wraps ONNX Runtime inference, SPD validation, and OOD pitch residual gating."""

    def __init__(self, onnx_path: str = DEFAULT_ONNX_PATH, enabled: bool = True) -> None:
        self.onnx_path = onnx_path
        self.session: ort.InferenceSession | None = None
        if enabled and onnx_path and os.path.exists(onnx_path):
            self.session = ort.InferenceSession(onnx_path, providers=["CPUExecutionProvider"])
        self.res_filt = np.zeros(6, dtype=np.float64)

    def reset(self) -> None:
        """Reset low-pass filtered PINN residual memory."""
        self.res_filt = np.zeros(6, dtype=np.float64)

    def query(
        self,
        x_clean: np.ndarray,
        env_data: np.ndarray,
        last_tau_cmd: np.ndarray,
        control_u: np.ndarray | None = None,
    ):
        """Run a single ONNX forward pass with unnormalized physical inputs."""
        if self.session is None:
            return None
        if control_u is None:
            aft_rpm = estimate_aft_rpm_from_surge(float(last_tau_cmd[0]), float(x_clean[6]))
            lat_cmd = float(np.clip(last_tau_cmd[1], -MAX_LAT_THRUST, MAX_LAT_THRUST))
            u_vec = np.array([[aft_rpm, lat_cmd, 0.0, 0.0, 0.0, 0.0]], dtype=np.float32)
        else:
            u_vec = control_u.reshape(1, 6).astype(np.float32)
        inputs = {
            "state_x": x_clean.reshape(1, 12).astype(np.float32),
            "env_params": env_data.reshape(1, 5).astype(np.float32),
            "control_u": u_vec,
        }
        return self.session.run(None, inputs)

    def compute_blended_wrench(
        self,
        x_clean: np.ndarray,
        current_env: np.ndarray,
        last_tau_cmd: np.ndarray,
        nu_dot_ref: np.ndarray,
        tau_fossen: np.ndarray,
        M_rho: np.ndarray,
        M_rho_inv: np.ndarray,
        c_fossen: np.ndarray,
        rho: float,
        viscosity: float,
        vertical_sonar_mode: bool,
    ) -> tuple[np.ndarray, float, float]:
        """Blend bounded PINN hydrodynamic residual onto analytical Fossen reference.

        Isolating the residual against `tau_diag_ref` preserves the analytical aft-fin
        weathervaning term omitted from the diagonal training surrogate, while the
        +/-35 deg rotational OOD gate prevents extrapolation during vertical sonar-up.
        """
        if self.session is None:
            self.res_filt *= 0.8
            return tau_fossen, 0.0, 0.0

        t0 = time.perf_counter()
        out = self.query(x_clean, current_env, last_tau_cmd)
        onnx_ms = (time.perf_counter() - t0) * 1000.0
        M_dyn, C_dyn, D_dyn, _ = out
        M_mat = M_dyn[0].astype(np.float64)
        C_mat = C_dyn[0].astype(np.float64)
        D_mat = D_dyn[0].astype(np.float64)

        if not (
            np.all(np.isfinite(M_mat))
            and np.all(np.isfinite(C_mat))
            and np.all(np.isfinite(D_mat))
            and np.all(np.linalg.eigvalsh(0.5 * (M_mat + M_mat.T)) > 0.0)
        ):
            return tau_fossen, onnx_ms, 0.0

        nu = x_clean[6:12]
        visc_sc = viscosity / REF_VISCOSITY
        rho_sc = rho / REF_RHO
        d_diag_base = (D_LIN * visc_sc + D_QUAD * rho_sc * np.abs(nu)) * nu
        tau_nn_base = M_mat @ nu_dot_ref + (C_mat @ nu) + (D_mat @ nu)
        tau_diag_ref = M_rho @ nu_dot_ref + c_fossen + d_diag_base
        raw_res = tau_nn_base - tau_diag_ref
        bounded_res = np.concatenate([
            np.clip(raw_res[0:3], -15.0, 15.0),
            np.clip(raw_res[3:6], -3.0, 3.0),
        ])

        pitch_abs = abs(float(x_clean[4]))
        ood_rot_gate = (
            0.0
            if vertical_sonar_mode
            else float(np.clip(1.0 - (pitch_abs - np.radians(35.0)) / np.radians(20.0), 0.0, 1.0))
        )
        bounded_res[3:6] *= ood_rot_gate
        self.res_filt = 0.22 * bounded_res + 0.78 * self.res_filt
        tau_mpc = tau_fossen + self.res_filt
        pinn_residual = float(np.linalg.norm(M_rho_inv @ (tau_mpc - tau_fossen)))
        return tau_mpc, onnx_ms, pinn_residual
