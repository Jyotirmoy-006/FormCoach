"""Shared contract helpers matching docs/CONTRACT.md (version 1)."""

from __future__ import annotations

import json
import math
from typing import Any

SCHEMA_VERSION = 1
DEFAULT_SOURCE = "mediapipe-pose-landmarker-full"
DEFAULT_FPS = 30
DEFAULT_BRIDGE_PORT = 7777

MEDIAPIPE_JOINTS: list[str] = [
    "nose",
    "left_eye_inner",
    "left_eye",
    "left_eye_outer",
    "right_eye_inner",
    "right_eye",
    "right_eye_outer",
    "left_ear",
    "right_ear",
    "mouth_left",
    "mouth_right",
    "left_shoulder",
    "right_shoulder",
    "left_elbow",
    "right_elbow",
    "left_wrist",
    "right_wrist",
    "left_pinky",
    "right_pinky",
    "left_index",
    "right_index",
    "left_thumb",
    "right_thumb",
    "left_hip",
    "right_hip",
    "left_knee",
    "right_knee",
    "left_ankle",
    "right_ankle",
    "left_heel",
    "right_heel",
    "left_foot_index",
    "right_foot_index",
]


def make_bridge_message(
    t: float,
    world: list[list[float]],
    vis: list[float],
    ok: bool = True,
) -> dict[str, Any]:
    """Builds a single NDJSON Sensor Bridge frame matching docs/CONTRACT.md."""
    if len(world) != 33:
        raise ValueError(f"Expected 33 world landmarks, got {len(world)}")
    if len(vis) != 33:
        raise ValueError(f"Expected 33 visibility scores, got {len(vis)}")
    return {
        "t": round(float(t), 4),
        "ok": bool(ok),
        "world": [[round(float(c), 4) for c in pt] for pt in world],
        "vis": [round(max(0.0, min(1.0, float(v))), 3) for v in vis],
    }


def make_missing_bridge_message(t: float) -> dict[str, Any]:
    """Bridge frame with no pose (ok=False); world/vis empty per BridgeMessageDto defaults."""
    return {"t": round(float(t), 4), "ok": False, "world": [], "vis": []}


def bridge_message_from_record(rec: dict[str, Any]) -> dict[str, Any]:
    """Normalizes a record_clip frame ({t, ok, world, vis}) into a Sensor Bridge message."""
    t = rec.get("t", 0.0)
    world = rec.get("world") or []
    vis = rec.get("vis") or []
    if not rec.get("ok") or len(world) != 33 or len(vis) != 33:
        return make_missing_bridge_message(t)
    return make_bridge_message(t, world, vis, ok=True)


def make_recorded_clip(
    pose: str,
    label: str,
    side: str,
    view: str,
    frames: list[dict[str, Any]],
    fps: int = DEFAULT_FPS,
    source: str = DEFAULT_SOURCE,
) -> dict[str, Any]:
    """Builds a Recorded Clip JSON dict (no images/video stored)."""
    clip = {
        "version": SCHEMA_VERSION,
        "source": source,
        "pose": pose,
        "label": label,
        "side": side,
        "view": view,
        "fps": fps,
        "joints": list(MEDIAPIPE_JOINTS),
        "frames": frames,
    }
    validate_clip(clip)
    return clip


def validate_clip(clip: dict[str, Any]) -> None:
    """Raises ValueError if a clip violates docs/CONTRACT.md schema v1."""
    if clip.get("version") != SCHEMA_VERSION:
        raise ValueError(f"Clip version must be {SCHEMA_VERSION}")
    if clip.get("pose") not in {"squat", "warrior2", "tree"} and not clip.get("pose"):
        raise ValueError("Clip pose is required")
    if clip.get("side") not in {"none", "left", "right"}:
        raise ValueError(f"Invalid side: {clip.get('side')}")
    if clip.get("view") not in {"side", "front"}:
        raise ValueError(f"Invalid view: {clip.get('view')}")
    if len(clip.get("joints", [])) != 33:
        raise ValueError("Clip joints must list all 33 MediaPipe landmarks")
    for idx, frame in enumerate(clip.get("frames", [])):
        if "t" not in frame or "ok" not in frame or "world" not in frame or "vis" not in frame:
            raise ValueError(f"Frame {idx} missing required keys (t, ok, world, vis)")
        if len(frame["world"]) != 33 or len(frame["vis"]) != 33:
            raise ValueError(f"Frame {idx} must have 33 world points and 33 vis scores")


def encode_ndjson(msg: dict[str, Any]) -> bytes:
    return (json.dumps(msg, separators=(",", ":")) + "\n").encode("utf-8")


def joint_angle_deg(a: list[float], b: list[float], c: list[float]) -> float:
    ba = [a[i] - b[i] for i in range(3)]
    bc = [c[i] - b[i] for i in range(3)]
    la = math.sqrt(sum(v * v for v in ba))
    lc = math.sqrt(sum(v * v for v in bc))
    if la < 1e-6 or lc < 1e-6:
        return 180.0
    cos = max(-1.0, min(1.0, sum(ba[i] * bc[i] for i in range(3)) / (la * lc)))
    return math.degrees(math.acos(cos))


def synthesize_teach_mode_rule(
    base_rule: dict[str, Any],
    good_rep_frames: list[dict[str, Any]],
) -> dict[str, Any]:
    """Generates an updated rule JSON from 3 good rep peak frames (Teach Mode)."""
    if len(good_rep_frames) < 3:
        raise ValueError("Teach Mode requires at least 3 good rep frames")

    name_to_idx = {
        "LeftHip": 23,
        "RightHip": 24,
        "LeftKnee": 25,
        "RightKnee": 26,
        "LeftAnkle": 27,
        "RightAnkle": 28,
        "LeftShoulder": 11,
        "RightShoulder": 12,
        "LeftWrist": 15,
        "RightWrist": 16,
    }

    updated = json.loads(json.dumps(base_rule))
    for check in updated["checks"]:
        metric = check["metric"]
        values: list[float] = []
        for frame in good_rep_frames:
            w = frame["world"]
            if metric == "joint_angle" and len(check["joints"]) == 3:
                a, b, c = (w[name_to_idx[j]] for j in check["joints"])
                values.append(joint_angle_deg(a, b, c))
            elif metric == "axis_tilt":
                hip = [(w[23][i] + w[24][i]) * 0.5 for i in range(3)]
                sh = [(w[11][i] + w[12][i]) * 0.5 for i in range(3)]
                d = [sh[i] - hip[i] for i in range(3)]
                norm = math.sqrt(sum(v * v for v in d)) or 1.0
                values.append(math.degrees(math.acos(max(-1.0, min(1.0, abs(d[1] / norm))))))
        if values:
            lo = min(values)
            hi = max(values)
            pad = max(6.0, (hi - lo) * 0.45)
            check["targetMin"] = round(max(-25.0, lo - pad), 1)
            check["targetMax"] = round(min(180.0, hi + pad), 1)
            check["margin"] = round(max(7.0, pad * 1.4), 1)

    updated["description"] = (
        f"{updated['title']} rule generated by Teach Mode from {len(good_rep_frames)} good reps."
    )
    return updated
