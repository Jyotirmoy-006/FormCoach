"""FormCoach Recorded Clip exporter + Teach Mode stub (no video/images stored).

Usage:
  python3 recorder/clip_recorder.py --pose squat --label too_shallow --view side --out recorder/clips/squat_sample.json
  python3 recorder/clip_recorder.py --pose squat --teach --base-rule unity/Assets/FormCoach/PoseEngine/Rules/squat.json --out squat_taught.json
"""

from __future__ import annotations

import argparse
import json
from pathlib import Path

from bridge_test import make_synthetic_frame
from contract_schema import DEFAULT_FPS, make_recorded_clip, synthesize_teach_mode_rule


def record_sample_clip(pose: str, label: str, side: str, view: str, duration_sec: float, fps: int) -> dict:
    total = max(1, int(round(duration_sec * fps)))
    frames = [make_synthetic_frame(i / fps) for i in range(total)]
    return make_recorded_clip(pose=pose, label=label, side=side, view=view, frames=frames, fps=fps)


def main() -> None:
    parser = argparse.ArgumentParser(description="Export FormCoach Recorded Clip JSON v1 or run Teach Mode")
    parser.add_argument("--pose", choices=["squat", "warrior2", "tree"], default="squat")
    parser.add_argument("--label", default="sample")
    parser.add_argument("--side", choices=["none", "left", "right"], default="none")
    parser.add_argument("--view", choices=["side", "front"], default="side")
    parser.add_argument("--fps", type=int, default=DEFAULT_FPS)
    parser.add_argument("--duration", type=float, default=3.0)
    parser.add_argument("--teach", action="store_true", help="Synthesize JSON rule from 3 good rep frames")
    parser.add_argument("--base-rule", default="unity/Assets/FormCoach/PoseEngine/Rules/squat.json")
    parser.add_argument("--out", default="recorder/clips/sample_clip.json")
    args = parser.parse_args()

    out_path = Path(args.out)
    out_path.parent.mkdir(parents=True, exist_ok=True)

    if args.teach:
        base_rule = json.loads(Path(args.base_rule).read_text(encoding="utf-8"))
        # Peak bottom frames of 3 simulated good reps (replace with live MediaPipe peaks in webcam mode)
        good_peaks = [make_synthetic_frame(1.57), make_synthetic_frame(4.71), make_synthetic_frame(7.85)]
        rule = synthesize_teach_mode_rule(base_rule, good_peaks)
        out_path.write_text(json.dumps(rule, indent=2), encoding="utf-8")
        print(f"[Teach Mode] Wrote {out_path} from 3 good rep frames.")
    else:
        clip = record_sample_clip(args.pose, args.label, args.side, args.view, args.duration, args.fps)
        out_path.write_text(json.dumps(clip, indent=2), encoding="utf-8")
        print(f"[Recorder] Wrote {len(clip['frames'])} landmark-only frames to {out_path}.")


if __name__ == "__main__":
    main()
