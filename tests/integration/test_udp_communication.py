"""Integration tests for bidirectional UDP communication and packet serialization."""

from __future__ import annotations

import json
import socket
import struct
import time

import pytest

from decoy_backend.communication.udp_bridge import drain_latest_ui_packets
from decoy_backend.simulation.backend import AUVSimulationBackend


def test_udp_drain_preserves_reset_event():
    """Discrete reset_sim=True must survive packet coalescing when a later packet sets reset_sim=False."""
    backend = AUVSimulationBackend(dt=0.05)
    backend.current_x[0] = 12.0
    rx = socket.socket(socket.AF_INET, socket.SOCK_DGRAM)
    rx.bind(("127.0.0.1", 0))
    rx.setblocking(False)
    tx = socket.socket(socket.AF_INET, socket.SOCK_DGRAM)
    addr = rx.getsockname()
    try:
        tx.sendto(json.dumps({"reset_sim": True, "target_x": 1.0}).encode("utf-8"), addr)
        tx.sendto(json.dumps({"reset_sim": False, "target_x": 4.0}).encode("utf-8"), addr)
        time.sleep(0.02)
        assert drain_latest_ui_packets(rx, backend) == 2
        assert backend.current_x[0] == pytest.approx(0.0)
        assert backend.target_state[0] == pytest.approx(4.0)
    finally:
        rx.close()
        tx.close()


def test_udp_drain_and_latch_init_z():
    """drain_latest_ui_packets consumes queued packets and latches init_z across coalescing."""
    backend = AUVSimulationBackend(dt=0.05)
    rx = socket.socket(socket.AF_INET, socket.SOCK_DGRAM)
    rx.bind(("127.0.0.1", 0))
    rx.setblocking(False)
    tx = socket.socket(socket.AF_INET, socket.SOCK_DGRAM)
    addr = rx.getsockname()

    try:
        tx.sendto(json.dumps({"target_x": 1.0, "ocean_current_x": 5.0}).encode("utf-8"), addr)
        tx.sendto(json.dumps({"target_x": 6.5, "ocean_current_x": -15.0}).encode("utf-8"), addr)
        time.sleep(0.02)
        assert drain_latest_ui_packets(rx, backend) == 2
        assert backend.target_state[0] == pytest.approx(6.5)
        assert backend.injected_cx == pytest.approx(-15.0)

        tx.sendto(json.dumps({"reset_sim": True, "init_z": 68.0, "target_x": 0.0, "target_z": 68.0}).encode("utf-8"), addr)
        tx.sendto(json.dumps({"target_x": 6.0, "target_z": 65.0, "reset_sim": False}).encode("utf-8"), addr)
        time.sleep(0.02)
        assert drain_latest_ui_packets(rx, backend) == 2
        assert backend.current_x[2] == pytest.approx(68.0)
        assert backend.target_state[0] == pytest.approx(6.0)
        assert backend.target_state[2] == pytest.approx(65.0)
    finally:
        rx.close()
        tx.close()


def test_telemetry_packet_schemas_42f_and_14f():
    """Primary (168-byte) and extended (56-byte) UDP packets unpack cleanly with valid flag bits."""
    backend = AUVSimulationBackend(dt=0.05, controller_mode="pinn")
    backend.apply_ui_payload({"path_mode": "patrol", "seabed_depth_m": 11.0, "init_z": 4.5})
    pkt = backend.step(add_sensor_noise=False)
    ext = backend._pack_ext_telemetry()

    assert len(pkt) == 168
    assert len(ext) == 56
    vals = struct.unpack("42f", pkt)
    ext_vals = struct.unpack("14f", ext)
    flags = int(round(vals[31]))
    assert (flags & 1) == 1      # side fans enabled
    assert (flags & 128) == 128  # 8fan configuration
    assert ext_vals[7] == pytest.approx(11.0)
    assert ext_vals[8] == pytest.approx(1.0)  # patrol path_id
