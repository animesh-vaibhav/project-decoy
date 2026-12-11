"""Synthetic 6-DOF AUV trajectory dataset generator (HDF5 + CSV, 56 columns)."""

from __future__ import annotations

import os

import h5py
import numpy as np
import pandas as pd
from tqdm import tqdm

from ..configuration.parameters import (
    DATASETS_DIR,
    MAX_AFT_RPM,
    MAX_FIN_ANGLE,
    MAX_LAT_THRUST,
    VBS_MAX_DELTA_VOL,
    VBS_PUMP_RATE,
)
from ..physics.fossen_dynamics import rk4_step
from ..physics.math_utils import sample_ocean_environment
from ..sensors.acoustic_drfm import compute_drfm_spoofing

DATASET_COLUMNS = [
    # Ground Truth State (x_k)
    "pos_x", "pos_y", "pos_z", "rot_phi", "rot_theta", "rot_psi",
    "vel_u", "vel_v", "vel_w", "rate_p", "rate_q", "rate_r",
    # Environmental Variables (CTD)
    "env_T", "env_S", "env_rho", "env_sound_c",
    # VBS State
    "vbs_bladder_vol",
    # Actuation Commands (u_k)
    "cmd_aft_rpm", "cmd_lat_thrust", "cmd_fin1", "cmd_fin2", "cmd_fin3", "cmd_fin4",
    # True Environmental Disturbances (tau_d)
    "tau_dist_X", "tau_dist_Y", "tau_dist_Z", "tau_dist_K", "tau_dist_M", "tau_dist_N",
    # Acoustic Decoy DRFM Telemetry
    "drfm_ping_f0", "drfm_false_dist", "drfm_false_speed", "drfm_delta_tau", "drfm_delta_f",
    # Corrupted Sensor Measurements (y_k)
    "sens_pos_z", "sens_phi", "sens_theta", "sens_psi",
    "sens_vel_u", "sens_vel_v", "sens_vel_w", "sens_p", "sens_q", "sens_r",
    # Next State (x_{k+1})
    "next_pos_x", "next_pos_y", "next_pos_z", "next_rot_phi", "next_rot_theta", "next_rot_psi",
    "next_vel_u", "next_vel_v", "next_vel_w", "next_rate_p", "next_rate_q", "next_rate_r",
]


def generate_sota_dataset(
    num_samples: int = 250000,
    dt: float = 0.05,
    output_format: str = "both",
    output_dir: str | None = None,
) -> None:
    """Synthesize a 56-column 6-DOF Fossen physics + CTD + DRFM dataset."""
    out_dir = output_dir or os.path.join(DATASETS_DIR, "raw")
    os.makedirs(out_dir, exist_ok=True)
    print(f"Generating {num_samples} high-fidelity SOTA AUV samples (dt={dt}s) into {out_dir}...")

    state = np.zeros(12)
    state[2] = 25.0
    vbs_volume = 0.0

    aft_rpm = 400.0
    lat_thrust = 0.0
    fins = np.zeros(4)
    vbs_target = 0.0

    tau_dist = np.zeros(6)
    dist_decay = 0.985

    chunk_size = 10000
    num_chunks = num_samples // chunk_size
    csv_file = os.path.join(out_dir, "sota_auv_dataset.csv")
    h5_file = os.path.join(out_dir, "sota_auv_dataset.h5")

    if os.path.exists(csv_file) and output_format in ("csv", "both"):
        os.remove(csv_file)
    if os.path.exists(h5_file) and output_format in ("h5", "both"):
        os.remove(h5_file)

    h5_f = None
    dset = None
    if output_format in ("h5", "both"):
        h5_f = h5py.File(h5_file, "w")
        dset = h5_f.create_dataset("dataset", shape=(num_samples, len(DATASET_COLUMNS)), dtype="float32")

    total_logged = 0
    pbar = tqdm(total=num_samples, desc="Computing Fossen Hydrodynamics")

    for chunk_idx in range(num_chunks):
        chunk_data = np.zeros((chunk_size, len(DATASET_COLUMNS)), dtype=np.float32)
        for i in range(chunk_size):
            depth = max(state[2], 0.1)
            T, S, rho, c = sample_ocean_environment(depth)

            aft_rpm = float(np.clip(aft_rpm + np.random.normal(0, 30.0), -500.0, MAX_AFT_RPM))
            lat_thrust = float(np.clip(lat_thrust + np.random.normal(0, 4.0), -MAX_LAT_THRUST, MAX_LAT_THRUST))
            fins = np.clip(fins + np.random.normal(0, np.radians(2.0), 4), -MAX_FIN_ANGLE, MAX_FIN_ANGLE)

            if i % 20 == 0:
                vbs_target = np.random.uniform(-VBS_MAX_DELTA_VOL, VBS_MAX_DELTA_VOL)
            vbs_err = vbs_target - vbs_volume
            vbs_volume += np.clip(vbs_err, -VBS_PUMP_RATE * dt, VBS_PUMP_RATE * dt)

            control_input = [aft_rpm, lat_thrust, fins[0], fins[1], fins[2], fins[3]]
            dist_noise = np.random.normal(0, [15.0, 15.0, 10.0, 1.0, 4.0, 4.0])
            tau_dist = dist_decay * tau_dist + np.sqrt(1 - dist_decay ** 2) * dist_noise

            next_state = rk4_step(state, control_input, tau_dist, vbs_volume, rho, dt)
            if next_state[2] < 1.0 or next_state[2] > 480.0:
                next_state[2] = np.random.uniform(20.0, 100.0)
                next_state[6:12] = 0.0

            f_0 = np.random.uniform(12000.0, 38000.0)
            dist_phantom = np.random.uniform(400.0, 2500.0)
            v_phantom = np.random.uniform(-10.0, 10.0)
            delta_tau, delta_f = compute_drfm_spoofing(f_0, dist_phantom, v_phantom, state[6], c)

            sens_depth = state[2] + np.random.normal(0, 0.08)
            sens_euler = state[3:6] + np.random.normal(0, np.radians(0.4), 3)
            sens_vel = state[6:9] + np.random.normal(0, 0.03, 3)
            sens_rates = state[9:12] + np.random.normal(0, np.radians(0.2), 3)

            chunk_data[i] = np.concatenate((
                state,
                [T, S, rho, c],
                [vbs_volume],
                control_input,
                tau_dist,
                [f_0, dist_phantom, v_phantom, delta_tau, delta_f],
                [sens_depth], sens_euler, sens_vel, sens_rates,
                next_state,
            ))
            state = next_state

        if output_format in ("csv", "both"):
            df_chunk = pd.DataFrame(chunk_data, columns=DATASET_COLUMNS)
            df_chunk.to_csv(csv_file, mode="a", header=(chunk_idx == 0), index=False)
        if output_format in ("h5", "both") and dset is not None:
            start_row = chunk_idx * chunk_size
            dset[start_row : start_row + chunk_size, :] = chunk_data

        total_logged += chunk_size
        pbar.update(chunk_size)

    pbar.close()
    if h5_f is not None:
        h5_f.close()

    print(f"\nDataset Generation Complete. Total Rows: {total_logged}")


if __name__ == "__main__":
    generate_sota_dataset(num_samples=250000, dt=0.05, output_format="both")
