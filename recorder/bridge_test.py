<<<<<<< HEAD
"""FormCoach Sensor Bridge test server (TCP port 7777, NDJSON stream).

Streams 33 hip-centred MediaPipe 3D world landmarks at ~30 FPS matching docs/CONTRACT.md.
Run with: python3 recorder/bridge_test.py
Unity connects via Wi-Fi or: adb forward tcp:7777 tcp:7777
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
=======
"""Sensor Bridge feasibility test.

Sends realistic joint frames (33 joints x 3D + visibility) at 30 Hz to the FormCoach
app over TCP and measures round-trip time from the app's acks.

Emulator setup (once per boot):  adb -s emulator-5554 forward tcp:7777 tcp:7777
Run:  python bridge_test.py --seconds 10
"""
import argparse
import json
import random
import socket
import statistics
import threading
import time


def frame(t):
    world = [[round(random.uniform(-0.5, 0.5), 4), round(random.uniform(-1, 1), 4),
              round(random.uniform(-0.3, 0.3), 4)] for _ in range(33)]
    vis = [round(random.uniform(0.8, 1.0), 3) for _ in range(33)]
    return json.dumps({"ts": round(t, 6), "ok": True, "world": world, "vis": vis},
                      separators=(",", ":"))


def main():
    p = argparse.ArgumentParser()
    p.add_argument("--host", default="127.0.0.1")
    p.add_argument("--port", type=int, default=7777)
    p.add_argument("--seconds", type=float, default=10)
    p.add_argument("--hz", type=float, default=30)
    a = p.parse_args()

    s = socket.create_connection((a.host, a.port), timeout=5)
    s.setsockopt(socket.IPPROTO_TCP, socket.TCP_NODELAY, 1)
    rtts, sent = [], 0
    done = threading.Event()

    def reader():
        buf = b""
        while not done.is_set():
            try:
                chunk = s.recv(4096)
            except socket.timeout:
                continue
            except OSError:
                break
            if not chunk:
                break
            buf += chunk
            while b"\n" in buf:
                line, buf = buf.split(b"\n", 1)
                if line.startswith(b"ack "):
                    rtts.append((time.perf_counter() - float(line[4:])) * 1000)

    threading.Thread(target=reader, daemon=True).start()
    size = 0
    t0 = time.perf_counter()
    period = 1 / a.hz
    while time.perf_counter() - t0 < a.seconds:
        msg = frame(time.perf_counter()) + "\n"
        size = len(msg)
        s.sendall(msg.encode())
        sent += 1
        time.sleep(max(0, period - ((time.perf_counter() - t0) % period)))
    time.sleep(1)
    done.set()
    s.close()

    acked = len(rtts)
    print(f"BRIDGE sent={sent} acked={acked} ({100 * acked / max(sent, 1):.0f}%) "
          f"frame_bytes={size} rate={sent / a.seconds:.1f}Hz")
    if rtts:
        rtts.sort()
        print(f"BRIDGE rtt_ms median={statistics.median(rtts):.1f} "
              f"p95={rtts[int(len(rtts) * 0.95) - 1]:.1f} max={rtts[-1]:.1f}")


if __name__ == "__main__":
    main()
>>>>>>> eeb9d12e6ee24615de50a83b8881a8c27147fcfa
