"""FormCoach Sensor Bridge test utility (TCP port 7777).

Supports both merged modes cleanly:
- serve (default): TCP NDJSON contract server streaming 33 hip-centred MediaPipe
  world landmarks matching docs/CONTRACT.md (keys: t, ok, world, vis).
    python3 recorder/bridge_test.py --mode serve --host 0.0.0.0 --port 7777 --fps 30
- probe: Phase 1 RTT client compatible with Unity's BridgeProbe.cs diagnostic
  (sends frames with "ts", reads "ack <ts>" replies, prints RTT median/p95/max).
    adb -s emulator-5554 forward tcp:7777 tcp:7777
    python3 recorder/bridge_test.py --mode probe --host 127.0.0.1 --seconds 10
"""

from __future__ import annotations

import argparse
import json
import math
import random
import socket
import statistics
import threading
import time

from contract_schema import DEFAULT_BRIDGE_PORT, DEFAULT_FPS, encode_ndjson, make_bridge_message


def make_synthetic_frame(t: float) -> dict:
    """Produces a deterministic standing/squatting 33-landmark payload matching docs/CONTRACT.md."""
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


def make_probe_frame(ts: float) -> str:
    """Produces a compact BridgeProbe.cs-compatible NDJSON line using the 'ts' key."""
    world = [
        [
            round(random.uniform(-0.5, 0.5), 4),
            round(random.uniform(-1.0, 1.0), 4),
            round(random.uniform(-0.3, 0.3), 4),
        ]
        for _ in range(33)
    ]
    vis = [round(random.uniform(0.8, 1.0), 3) for _ in range(33)]
    return json.dumps(
        {"ts": round(ts, 6), "ok": True, "world": world, "vis": vis},
        separators=(",", ":"),
    )


def serve(host: str, port: int, fps: float) -> None:
    interval = 1.0 / max(1.0, fps)
    with socket.socket(socket.AF_INET, socket.SOCK_STREAM) as srv:
        srv.setsockopt(socket.SOL_SOCKET, socket.SO_REUSEADDR, 1)
        srv.bind((host, port))
        srv.listen(1)
        print(f"[FormCoach Bridge] Listening on {host}:{port} @ {fps:.0f} FPS (NDJSON)")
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


def probe(host: str, port: int, seconds: float, hz: float) -> None:
    """Connects to Unity's BridgeProbe.cs TCP server and measures ack round-trip latency."""
    s = socket.create_connection((host, port), timeout=5)
    s.setsockopt(socket.IPPROTO_TCP, socket.TCP_NODELAY, 1)
    rtts: list[float] = []
    sent = 0
    done = threading.Event()

    def reader() -> None:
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
                    rtts.append((time.perf_counter() - float(line[4:])) * 1000.0)

    threading.Thread(target=reader, daemon=True).start()
    size = 0
    t0 = time.perf_counter()
    period = 1.0 / max(1.0, hz)
    while time.perf_counter() - t0 < seconds:
        msg = make_probe_frame(time.perf_counter()) + "\n"
        size = len(msg)
        s.sendall(msg.encode("utf-8"))
        sent += 1
        time.sleep(max(0.0, period - ((time.perf_counter() - t0) % period)))
    time.sleep(1.0)
    done.set()
    s.close()

    acked = len(rtts)
    print(
        f"BRIDGE sent={sent} acked={acked} ({100 * acked / max(sent, 1):.0f}%) "
        f"frame_bytes={size} rate={sent / max(seconds, 1e-6):.1f}Hz"
    )
    if rtts:
        rtts.sort()
        p95_idx = max(0, int(len(rtts) * 0.95) - 1)
        print(
            f"BRIDGE rtt_ms median={statistics.median(rtts):.1f} "
            f"p95={rtts[p95_idx]:.1f} max={rtts[-1]:.1f}"
        )


def main() -> None:
    parser = argparse.ArgumentParser(
        description="FormCoach TCP 7777 bridge utility (contract NDJSON server & BridgeProbe RTT client)"
    )
    parser.add_argument(
        "--mode",
        choices=["serve", "probe"],
        default="serve",
        help="serve: stream NDJSON frames matching docs/CONTRACT.md; probe: measure BridgeProbe.cs ack RTT",
    )
    parser.add_argument(
        "--host",
        default=None,
        help="Bind/target host (defaults: 0.0.0.0 for serve, 127.0.0.1 for probe)",
    )
    parser.add_argument("--port", type=int, default=DEFAULT_BRIDGE_PORT)
    parser.add_argument("--fps", "--hz", dest="fps", type=float, default=float(DEFAULT_FPS))
    parser.add_argument("--seconds", type=float, default=10.0, help="Duration for --mode probe")
    args = parser.parse_args()

    if args.mode == "probe":
        probe(args.host or "127.0.0.1", args.port, args.seconds, args.fps)
    else:
        serve(args.host or "0.0.0.0", args.port, args.fps)


if __name__ == "__main__":
    main()
