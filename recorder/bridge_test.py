"""FormCoach Sensor Bridge test server (TCP port 7777, NDJSON stream).

Streams 33 hip-centred MediaPipe 3D world landmarks at ~30 FPS matching docs/CONTRACT.md.
Run with: python3 recorder/bridge_test.py
Unity connects to this PC: over Wi-Fi (PC IP:7777), or in the PICO emulator run
`adb -s emulator-5554 reverse tcp:7777 tcp:7777` and connect to 127.0.0.1:7777.
"""

from __future__ import annotations

import argparse
import math
import socket
import time

from contract_schema import DEFAULT_BRIDGE_PORT, DEFAULT_FPS, encode_ndjson, make_bridge_message


def make_synthetic_frame(t: float) -> dict:
    """Produces a deterministic standing/squatting 33-landmark payload for bridge verification."""
    depth = 0.5 - 0.5 * math.cos(t * 2.0)
    hip_y = 0.90 - 0.34 * depth
    knee_z = 0.14 * depth
    world = [[0.0, 0.0, 0.0] for _ in range(33)]
    vis = [0.97] * 33

    world[0] = [0.0, hip_y + 0.68, 0.06 * depth]
    world[11] = [0.20, hip_y + 0.49, 0.10 * depth]
    world[12] = [-0.20, hip_y + 0.49, 0.10 * depth]
    world[13] = [0.24, hip_y + 0.25, 0.22 * depth]
    world[14] = [-0.24, hip_y + 0.25, 0.22 * depth]
    world[15] = [0.24, hip_y + 0.18, 0.44 * depth]
    world[16] = [-0.24, hip_y + 0.18, 0.44 * depth]
    world[23] = [0.12, hip_y, -0.10 * depth]
    world[24] = [-0.12, hip_y, -0.10 * depth]
    world[25] = [0.16, 0.47, knee_z]
    world[26] = [-0.16, 0.47, knee_z]
    world[27] = [0.17, 0.06, 0.0]
    world[28] = [-0.17, 0.06, 0.0]
    world[29] = [0.17, 0.025, -0.05]
    world[30] = [-0.17, 0.025, -0.05]
    world[31] = [0.19, 0.015, 0.13]
    world[32] = [-0.19, 0.015, 0.13]
    return make_bridge_message(t, world, vis, ok=True)


def serve(host: str, port: int, fps: int) -> None:
    interval = 1.0 / max(1, fps)
    with socket.socket(socket.AF_INET, socket.SOCK_STREAM) as srv:
        srv.setsockopt(socket.SOL_SOCKET, socket.SO_REUSEADDR, 1)
        srv.bind((host, port))
        srv.listen(1)
        print(f"[FormCoach Bridge] Listening on {host}:{port} @ {fps} FPS (NDJSON)")
        while True:
            conn, addr = srv.accept()
            print(f"[FormCoach Bridge] Client connected: {addr}")
            t0 = time.monotonic()
            with conn:
                try:
                    while True:
                        msg = make_synthetic_frame(time.monotonic() - t0)
                        conn.sendall(encode_ndjson(msg))
                        time.sleep(interval)
                except (BrokenPipeError, ConnectionResetError, OSError):
                    print("[FormCoach Bridge] Client disconnected — waiting for next connection")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description="FormCoach TCP 7777 NDJSON bridge test server")
    parser.add_argument("--host", default="0.0.0.0")
    parser.add_argument("--port", type=int, default=DEFAULT_BRIDGE_PORT)
    parser.add_argument("--fps", type=int, default=DEFAULT_FPS)
    args = parser.parse_args()
    serve(args.host, args.port, args.fps)
