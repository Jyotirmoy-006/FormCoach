"""FormCoach clip recorder.

Records your body with the webcam using MediaPipe Pose Landmarker and saves
3D joint positions (no images, no video) to a JSON clip for the Unity app.

Usage examples:
  python record_clip.py --pose squat --label good --view side
  python record_clip.py --pose warrior2 --label knee_too_straight --view front --seconds 15
  python record_clip.py --selftest            (5 s camera + model check, saves nothing)

Keys in the preview window: SPACE = start/stop recording early, Q/ESC = quit.
"""
import argparse
import json
import os
import sys
import time
from datetime import datetime

import cv2
import mediapipe as mp
from mediapipe.tasks.python import BaseOptions
from mediapipe.tasks.python import vision

HERE = os.path.dirname(os.path.abspath(__file__))
MODEL = os.path.join(HERE, "models", "pose_landmarker_full.task")
CLIPS = os.path.join(HERE, "clips")

# MediaPipe Pose 33-landmark order.
JOINTS = [
    "nose", "left_eye_inner", "left_eye", "left_eye_outer", "right_eye_inner",
    "right_eye", "right_eye_outer", "left_ear", "right_ear", "mouth_left",
    "mouth_right", "left_shoulder", "right_shoulder", "left_elbow", "right_elbow",
    "left_wrist", "right_wrist", "left_pinky", "right_pinky", "left_index",
    "right_index", "left_thumb", "right_thumb", "left_hip", "right_hip",
    "left_knee", "right_knee", "left_ankle", "right_ankle", "left_heel",
    "right_heel", "left_foot_index", "right_foot_index",
]
# Bones drawn in the preview.
BONES = [(11, 12), (11, 13), (13, 15), (12, 14), (14, 16), (11, 23), (12, 24),
         (23, 24), (23, 25), (25, 27), (24, 26), (26, 28), (27, 31), (28, 32)]

POSES = ["squat", "warrior2", "tree"]


def make_landmarker():
    if not os.path.exists(MODEL):
        sys.exit(f"Model not found: {MODEL}")
    options = vision.PoseLandmarkerOptions(
        base_options=BaseOptions(model_asset_path=MODEL),
        running_mode=vision.RunningMode.VIDEO,
        num_poses=1,
        min_pose_detection_confidence=0.5,
        min_tracking_confidence=0.5,
    )
    return vision.PoseLandmarker.create_from_options(options)


def open_camera(index):
    cap = cv2.VideoCapture(index, cv2.CAP_DSHOW)
    cap.set(cv2.CAP_PROP_FRAME_WIDTH, 1280)
    cap.set(cv2.CAP_PROP_FRAME_HEIGHT, 720)
    if not cap.isOpened():
        sys.exit(f"Could not open camera {index}. Close other apps using the webcam.")
    return cap


def draw(frame, result, status, color):
    h, w = frame.shape[:2]
    if result.pose_landmarks:
        lm = result.pose_landmarks[0]
        for a, b in BONES:
            pa = (int(lm[a].x * w), int(lm[a].y * h))
            pb = (int(lm[b].x * w), int(lm[b].y * h))
            cv2.line(frame, pa, pb, (0, 255, 0), 3)
        for i in range(11, 33):
            cv2.circle(frame, (int(lm[i].x * w), int(lm[i].y * h)), 4, (255, 255, 255), -1)
    cv2.rectangle(frame, (0, 0), (w, 44), (0, 0, 0), -1)
    cv2.putText(frame, status, (12, 31), cv2.FONT_HERSHEY_SIMPLEX, 0.9, color, 2)


def frame_record(result, t):
    if not result.pose_world_landmarks:
        return {"t": round(t, 4), "ok": False}
    world = result.pose_world_landmarks[0]
    image = result.pose_landmarks[0]
    return {
        "t": round(t, 4),
        "ok": True,
        # Metres, origin at hip centre, converted to docs/CONTRACT.md axes: +Y up, +Z toward the camera.
        # MediaPipe world axes are +y down, +z away from camera; (x, -y, -z) is a 180-degree rotation
        # about X, so left/right are preserved.
        "world": [[round(p.x, 4), round(-p.y, 4), round(-p.z, 4)] for p in world],
        "vis": [round(p.visibility, 3) for p in image],
    }


def selftest(args):
    cap = open_camera(args.camera)
    lm = make_landmarker()
    t0 = time.time()
    frames = detected = 0
    while time.time() - t0 < 5:
        ok, frame = cap.read()
        if not ok:
            continue
        frames += 1
        rgb = cv2.cvtColor(frame, cv2.COLOR_BGR2RGB)
        img = mp.Image(image_format=mp.ImageFormat.SRGB, data=rgb)
        res = lm.detect_for_video(img, int((time.time() - t0) * 1000))
        if res.pose_world_landmarks:
            detected += 1
    cap.release()
    fps = frames / 5
    print(f"SELFTEST camera_ok={frames > 0} frames={frames} fps={fps:.1f} "
          f"body_detected_frames={detected} ({(100 * detected / max(frames, 1)):.0f}%)")


def record(args):
    os.makedirs(CLIPS, exist_ok=True)
    cap = open_camera(args.camera)
    lm = make_landmarker()
    win = "FormCoach recorder"
    cv2.namedWindow(win, cv2.WINDOW_NORMAL)

    t_start = time.time()
    state = "countdown"
    rec_start = 0.0
    frames = []
    while True:
        ok, frame = cap.read()
        if not ok:
            continue
        now = time.time()
        rgb = cv2.cvtColor(frame, cv2.COLOR_BGR2RGB)
        img = mp.Image(image_format=mp.ImageFormat.SRGB, data=rgb)
        res = lm.detect_for_video(img, int((now - t_start) * 1000))

        if state == "countdown":
            left = args.countdown - (now - t_start)
            if left <= 0:
                state, rec_start = "recording", now
            status, color = f"{args.pose}/{args.label}: get in position... {max(left, 0):.0f}", (0, 255, 255)
        else:
            t = now - rec_start
            frames.append(frame_record(res, t))
            if t >= args.seconds:
                break
            status, color = f"REC {t:4.1f}/{args.seconds}s  {args.pose}/{args.label}", (0, 0, 255)
        if not res.pose_landmarks:
            status += "  (body not found - step back)"

        view = cv2.flip(frame, 1) if args.mirror else frame
        if args.mirror and res.pose_landmarks:
            # Draw on unflipped frame then flip, so the skeleton matches the mirrored image.
            draw(frame, res, "", color)
            view = cv2.flip(frame, 1)
            cv2.rectangle(view, (0, 0), (view.shape[1], 44), (0, 0, 0), -1)
            cv2.putText(view, status, (12, 31), cv2.FONT_HERSHEY_SIMPLEX, 0.9, color, 2)
        else:
            draw(view, res, status, color)
        cv2.imshow(win, view)
        key = cv2.waitKey(1) & 0xFF
        if key in (ord("q"), 27):
            frames = [] if state == "countdown" else frames
            break
        if key == ord(" "):
            if state == "countdown":
                state, rec_start = "recording", now
            else:
                break

    cap.release()
    cv2.destroyAllWindows()
    if not frames:
        print("Nothing recorded.")
        return
    good = sum(1 for f in frames if f["ok"])
    duration = frames[-1]["t"]
    clip = {
        "version": 1,
        "source": "mediapipe-pose-landmarker-full",
        "coords": "hip_centred_m_y_up_z_toward_camera",
        "pose": args.pose,
        "label": args.label,
        "side": args.side,
        "view": args.view,
        "fps": round(len(frames) / max(duration, 1e-6), 2),
        "duration": duration,
        "joints": JOINTS,
        "frames": frames,
    }
    name = f"{args.pose}_{args.label}_{args.side}_{datetime.now():%Y%m%d_%H%M%S}.json"
    path = os.path.join(CLIPS, name)
    with open(path, "w", encoding="utf-8") as f:
        json.dump(clip, f, separators=(",", ":"))
    print(f"Saved {path}")
    print(f"frames={len(frames)} body_found={good} ({100 * good / len(frames):.0f}%) fps={clip['fps']}")
    if good / len(frames) < 0.9:
        print("WARNING: body was lost often. Step back so your whole body (head to feet) is visible.")


def main():
    p = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    p.add_argument("--pose", choices=POSES)
    p.add_argument("--label", default="good", help="good, or a mistake name like too_shallow")
    p.add_argument("--side", default="left", choices=["left", "right", "none"],
                   help="front leg / standing leg side (yoga); use none for squat")
    p.add_argument("--view", default="front", choices=["front", "side"])
    p.add_argument("--seconds", type=float, default=20)
    p.add_argument("--countdown", type=float, default=5)
    p.add_argument("--camera", type=int, default=0)
    p.add_argument("--mirror", action="store_true", default=True)
    p.add_argument("--selftest", action="store_true")
    args = p.parse_args()
    if args.selftest:
        selftest(args)
        return
    if not args.pose:
        p.error("--pose is required (squat, warrior2, tree)")
    record(args)


if __name__ == "__main__":
    main()
