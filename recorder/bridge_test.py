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
