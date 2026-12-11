"""Performance tests for 20 Hz real-time CPU step budget and ONNX inference latency."""

from __future__ import annotations

import time
import tracemalloc

import numpy as np
import pytest

from decoy_backend.simulation.backend import AUVSimulationBackend


@pytest.mark.parametrize("mode", ["fossen", "pinn"])
def test_20hz_step_budget_and_memory_stability(mode):
    """Mean step latency must stay well below 50 ms (20 Hz) with negligible memory growth."""
    be = AUVSimulationBackend(dt=0.05, controller_mode=mode, enable_onnx_diag=(mode == "pinn"))
    be.apply_ui_payload({"target_x": 8.0, "target_y": -4.0, "target_z": 45.0, "wave_height": 1.2})

    # Warm-up
    for _ in range(20):
        be.step(add_sensor_noise=True)

    # 1. Measure pure step latency without tracemalloc overhead
    latencies_ms = []
    onnx_ms = []
    for _ in range(300):
        t0 = time.perf_counter()
        be.step(add_sensor_noise=True)
        latencies_ms.append((time.perf_counter() - t0) * 1000.0)
        if mode == "pinn":
            onnx_ms.append(be.last_onnx_ms)

    mean_ms = float(np.mean(latencies_ms))
    p95_ms = float(np.percentile(latencies_ms, 95))
    assert mean_ms < 25.0, f"{mode} mean step {mean_ms:.2f} ms too high"
    assert p95_ms < 45.0, f"{mode} p95 step {p95_ms:.2f} ms approaching 50 ms budget"
    if mode == "pinn":
        assert float(np.mean(onnx_ms)) < 5.0

    # 2. Measure net memory growth separately
    tracemalloc.start()
    snap_start = tracemalloc.take_snapshot()
    for _ in range(200):
        be.step(add_sensor_noise=True)
    snap_end = tracemalloc.take_snapshot()
    tracemalloc.stop()

    growth_bytes = sum(stat.size_diff for stat in snap_end.compare_to(snap_start, "lineno"))
    assert growth_bytes < 2 * 1024 * 1024
