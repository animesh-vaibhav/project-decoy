"""Real-time 20 Hz UDP entry point for Project Decoy V5.0 backend."""

from __future__ import annotations

import argparse
import os
import socket
import time

os.environ.setdefault("OPENBLAS_NUM_THREADS", "1")
os.environ.setdefault("OMP_NUM_THREADS", "1")

from .communication.udp_bridge import drain_latest_ui_packets
from .configuration.parameters import (
    DEFAULT_ONNX_PATH,
    UDP_IP,
    UDP_PORT_RECEIVE,
    UDP_PORT_SEND,
    UDP_PORT_SEND_EXT,
)
from .simulation.backend import AUVSimulationBackend


def main() -> None:
    """Start the 20 Hz Fossen / PINN ONNX simulation loop and UDP bridge."""
    parser = argparse.ArgumentParser(description="Project Decoy V5.0 AUV DO-MPC Cyber-Physical UDP Backend")
    parser.add_argument("--controller", choices=["fossen", "pinn"], default="fossen")
    parser.add_argument("--onnx-path", default=DEFAULT_ONNX_PATH)
    args = parser.parse_args()

    sock = socket.socket(socket.AF_INET, socket.SOCK_DGRAM)
    sock.bind((UDP_IP, UDP_PORT_RECEIVE))
    sock.setblocking(False)

    backend = AUVSimulationBackend(dt=0.05, onnx_path=args.onnx_path, controller_mode=args.controller)
    print(
        f"Project Decoy V5.0 Backend active (controller={args.controller}, dt={backend.dt}s, "
        f"onnx={os.path.basename(args.onnx_path) if backend.ort_session else 'disabled'}). "
        f"Listening on UDP {UDP_PORT_RECEIVE}, sending to {UDP_PORT_SEND}/{UDP_PORT_SEND_EXT}..."
    )

    next_tick = time.perf_counter()
    try:
        while True:
            drain_latest_ui_packets(sock, backend)
            packet = backend.step(add_sensor_noise=True)
            ext_packet = backend._pack_ext_telemetry()
            try:
                sock.sendto(packet, (UDP_IP, UDP_PORT_SEND))
                sock.sendto(ext_packet, (UDP_IP, UDP_PORT_SEND_EXT))
            except ConnectionResetError:
                pass

            next_tick += backend.dt
            sleep_time = next_tick - time.perf_counter()
            if sleep_time > 0:
                time.sleep(sleep_time)
            else:
                next_tick = time.perf_counter()
    except KeyboardInterrupt:
        print("\nBackend Terminated.")
    finally:
        sock.close()


if __name__ == "__main__":
    main()
