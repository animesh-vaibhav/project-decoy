"""Integrity tests for dataset manifests, raw HDF5/CSV datasets, and ONNX model manifest."""

from __future__ import annotations

import hashlib
import json
import os

import h5py
import numpy as np
import onnx

from conftest import DATASETS_DIR, MODELS_DIR


def _sha256(path: str) -> str:
    h = hashlib.sha256()
    with open(path, "rb") as fp:
        for chunk in iter(lambda: fp.read(1024 * 1024), b""):
            h.update(chunk)
    return h.hexdigest().upper()


def test_onnx_manifest_and_checksums():
    """Active v2 and baseline v1 ONNX files must match manifest SHA-256 and tensor contracts."""
    pinn_dir = os.path.join(MODELS_DIR, "pinn_onnx")
    with open(os.path.join(pinn_dir, "manifest.json"), encoding="utf-8") as fp:
        manifest = json.load(fp)

    v2 = manifest["active_model"]
    v2_onnx = os.path.join(pinn_dir, v2["onnx_file"])
    v2_data = os.path.join(pinn_dir, v2["external_data_file"])
    assert _sha256(v2_onnx) == v2["sha256_onnx"]
    assert _sha256(v2_data) == v2["sha256_external_data"]

    v1 = manifest["baseline_model"]
    v1_onnx = os.path.join(pinn_dir, v1["onnx_file"])
    v1_data = os.path.join(pinn_dir, v1["external_data_file"])
    assert _sha256(v1_onnx) == v1["sha256_onnx"]
    assert _sha256(v1_data) == v1["sha256_external_data"]

    model = onnx.load(v2_onnx, load_external_data=False)
    in_names = [i.name for i in model.graph.input]
    out_names = [o.name for o in model.graph.output]
    assert in_names == ["state_x", "env_params", "control_u"]
    assert out_names == ["M_dyn", "C_dyn", "D_dyn", "tau_d_hat"]


def test_dataset_manifest_and_h5_integrity():
    """Raw 250k HDF5 dataset must match manifest checksum, shape, and finite value checks."""
    manifest_path = os.path.join(DATASETS_DIR, "manifests", "sota_auv_dataset_manifest.json")
    with open(manifest_path, encoding="utf-8") as fp:
        manifest = json.load(fp)

    entry = manifest["datasets"][0]
    h5_path = os.path.join(os.path.dirname(DATASETS_DIR), entry["path"])
    assert os.path.exists(h5_path)
    assert _sha256(h5_path) == entry["sha256_h5"]

    with h5py.File(h5_path, "r") as hf:
        ds = hf["dataset"]
        assert ds.shape == (250000, 56)
        sample = ds[::1000]
        assert np.all(np.isfinite(sample))
