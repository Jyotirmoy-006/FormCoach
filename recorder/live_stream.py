"""FormCoach live Sensor Bridge (TCP 7777) from the webcam.

Streams real webcam movement as NDJSON ({t, ok, world, vis}) to Unity/Track B over
TCP :7777, reusing record_clip.py's MediaPipe Pose Landmarker tracker and the same
hip-centred frame transform used for Recorded Clips.

  python recorder/live_stream.py                       # webcam -> NDJSON on 0.0.0.0:7777
  python recorder/live_stream.py --port 7777 --fps 30 --camera 0
  python recorder/live_stream.py --source synthetic    # no camera (contract-shaped demo)
  python recorder/live_stream.py --no-preview          # headless (no cv2 window)

Unity / emulator:
  adb reverse tcp:7777 tcp:7777
  then point the Track B bridge client at 127.0.0.1:7777
"""

from __future__ import annotations

import argparse
import socket
import time
from typing import Callable

from bridge_test import make_synthetic_frame
from contract_schema import (
    DEFAULT_BRIDGE_PORT,
    DEFAULT_FPS,
    bridge_message_from_record,
    encode_ndjson,
)


class BridgeServer:
    """Single-client NDJSON TCP server (non-blocking accept, drops client on error)."""

    def __init__(self, host: str, port: int) -> None:
        self.srv = socket.socket(socket.AF_INET, socket.SOCK_STREAM)
        self.srv.setsockopt(socket.SOL_SOCKET, socket.SO_REUSEADDR, 1)
        self.srv.bind((host, port))
        self.srv.listen(1)
        self.srv.setblocking(False)
        self.conn: socket.socket | None = None
        self.addr = None

    @property
    def client_connected(self) -> bool:
        return self.conn is not None

    def poll(self) -> None:
        if self.conn is not None:
            return
        try:
            self.conn, self.addr = self.srv.accept()
            self.conn.setsockopt(socket.IPPROTO_TCP, socket.TCP_NODELAY, 1)
            print(f"[live] client connected: {self.addr}")
        except BlockingIOError:
            pass

    def send(self, msg: dict) -> None:
        if self.conn is None:
            return
        try:
            self.conn.sendall(encode_ndjson(msg))
        except (BrokenPipeError, ConnectionResetError, OSError):
            self._drop()

    def _drop(self) -> None:
        if self.conn is not None:
            try:
                self.conn.close()
            finally:
                self.conn = None
                self.addr = None
                print("[live] client disconnected — waiting for next")

    def close(self) -> None:
        self._drop()
        self.srv.close()


def _paced_loop(server: BridgeServer, fps: float, seconds: float, step: Callable[[float], dict]) -> None:
    interval = 1.0 / max(1.0, fps)
    t0 = time.monotonic()
    while True:
        frame_start = time.monotonic()
        t = frame_start - t0
        if seconds and t >= seconds:
            break
        server.poll()
        server.send(step(t))
        time.sleep(max(0.0, interval - (time.monotonic() - frame_start)))


def run_synthetic(server: BridgeServer, fps: float, seconds: float) -> None:
    _paced_loop(server, fps, seconds, make_synthetic_frame)


def run_webcam(
    server: BridgeServer,
    fps: float,
    seconds: float,
    camera: int,
    preview: bool,
    mirror: bool,
) -> None:
    import cv2
    import mediapipe as mp
    from record_clip import draw, frame_record, make_landmarker, open_camera

    cap = open_camera(camera)
    lm = make_landmarker()
    win = "FormCoach live bridge"
    if preview:
        cv2.namedWindow(win, cv2.WINDOW_NORMAL)
    interval = 1.0 / max(1.0, fps)
    t0 = time.monotonic()
    try:
        while True:
            frame_start = time.monotonic()
            if seconds and frame_start - t0 >= seconds:
                break
            ok, frame = cap.read()
            if not ok:
                time.sleep(0.01)
                continue
            now = time.monotonic()
            rgb = cv2.cvtColor(frame, cv2.COLOR_BGR2RGB)
            img = mp.Image(image_format=mp.ImageFormat.SRGB, data=rgb)
            res = lm.detect_for_video(img, int((now - t0) * 1000))
            msg = bridge_message_from_record(frame_record(res, now - t0))
            server.poll()
            server.send(msg)

            if preview:
                found = "body" if msg["ok"] else "no body - step back"
                status = (
                    f"LIVE {msg['t']:4.1f}s | {found} | "
                    f"client={'yes' if server.client_connected else 'waiting'}"
                )
                color = (0, 255, 0) if msg["ok"] else (0, 0, 255)
                if mirror:
                    draw(frame, res, "", color)
                    view = cv2.flip(frame, 1)
                    cv2.rectangle(view, (0, 0), (view.shape[1], 44), (0, 0, 0), -1)
                    cv2.putText(view, status, (12, 31), cv2.FONT_HERSHEY_SIMPLEX, 0.9, color, 2)
                else:
                    draw(frame, res, status, color)
                    view = frame
                cv2.imshow(win, view)
                if (cv2.waitKey(1) & 0xFF) in (ord("q"), 27):
                    break
            time.sleep(max(0.0, interval - (time.monotonic() - frame_start)))
    finally:
        cap.release()
        if preview:
            cv2.destroyAllWindows()


def main() -> None:
    p = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    p.add_argument("--source", choices=["webcam", "synthetic"], default="webcam")
    p.add_argument("--host", default="0.0.0.0")
    p.add_argument("--port", type=int, default=DEFAULT_BRIDGE_PORT)
    p.add_argument("--fps", type=float, default=float(DEFAULT_FPS))
    p.add_argument("--camera", type=int, default=0)
    p.add_argument("--seconds", type=float, default=0.0, help="Stop after N seconds (0 = run until quit)")
    p.add_argument("--no-preview", action="store_true", help="Headless: do not open the cv2 preview window")
    p.add_argument("--no-mirror", action="store_true", help="Do not mirror the preview image")
    args = p.parse_args()

    server = BridgeServer(args.host, args.port)
    print(f"[live] serving {args.source} NDJSON on {args.host}:{args.port} @ {args.fps:.0f} FPS")
    try:
        if args.source == "synthetic":
            run_synthetic(server, args.fps, args.seconds)
        else:
            run_webcam(server, args.fps, args.seconds, args.camera, not args.no_preview, not args.no_mirror)
    except KeyboardInterrupt:
        pass
    finally:
        server.close()
        print("[live] stopped")


if __name__ == "__main__":
    main()
