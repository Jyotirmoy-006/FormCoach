"""Automated contract verification tests for FormCoach recorder/ (stdlib unittest)."""

from __future__ import annotations

import json
from pathlib import Path
import sys
import unittest

sys.path.insert(0, str(Path(__file__).resolve().parent))

from bridge_test import make_probe_frame, make_synthetic_frame
from contract_schema import (
    MEDIAPIPE_JOINTS,
    encode_ndjson,
    joint_angle_deg,
    make_recorded_clip,
    synthesize_teach_mode_rule,
    validate_clip,
)


class RecorderContractTests(unittest.TestCase):
    def test_mediapipe_joint_count(self) -> None:
        self.assertEqual(len(MEDIAPIPE_JOINTS), 33)

    def test_bridge_ndjson_roundtrip(self) -> None:
        msg = make_synthetic_frame(1.57)
        raw = encode_ndjson(msg)
        self.assertTrue(raw.endswith(b"\n"))
        parsed = json.loads(raw.decode("utf-8"))
        self.assertEqual(set(parsed.keys()), {"t", "ok", "world", "vis"})
        self.assertTrue(parsed["ok"])
        self.assertEqual(len(parsed["world"]), 33)
        self.assertEqual(len(parsed["vis"]), 33)

    def test_recorded_clip_schema_v1(self) -> None:
        frames = [make_synthetic_frame(i / 30.0) for i in range(5)]
        clip = make_recorded_clip("squat", "too_shallow", "none", "side", frames, fps=30)
        validate_clip(clip)
        self.assertEqual(clip["version"], 1)
        self.assertEqual(clip["fps"], 30)
        self.assertEqual(len(clip["frames"]), 5)

    def test_validate_clip_rejects_bad_version(self) -> None:
        frames = [make_synthetic_frame(0.0)]
        clip = make_recorded_clip("squat", "ok", "none", "side", frames)
        clip["version"] = 2
        with self.assertRaises(ValueError):
            validate_clip(clip)

    def test_joint_angle_math_90_deg(self) -> None:
        deg = joint_angle_deg([0, 1, 0], [0, 0, 0], [1, 0, 0])
        self.assertAlmostEqual(deg, 90.0, places=2)

    def test_teach_mode_generates_rule_from_three_reps(self) -> None:
        rule_path = (
            Path(__file__).resolve().parent.parent
            / "unity"
            / "Assets"
            / "FormCoach"
            / "PoseEngine"
            / "Rules"
            / "squat.json"
        )
        base_rule = json.loads(rule_path.read_text(encoding="utf-8"))
        peaks = [make_synthetic_frame(1.55), make_synthetic_frame(1.57), make_synthetic_frame(1.59)]
        taught = synthesize_teach_mode_rule(base_rule, peaks)
        self.assertIn("Teach Mode", taught["description"])
        depth = next(c for c in taught["checks"] if c["id"] == "squat_knee_depth")
        self.assertLess(depth["targetMin"], depth["targetMax"])
        self.assertGreaterEqual(depth["margin"], 7.0)

    def test_bridge_probe_frame_format(self) -> None:
        raw = make_probe_frame(12.345678)
        parsed = json.loads(raw)
        self.assertEqual(set(parsed.keys()), {"ts", "ok", "world", "vis"})
        self.assertTrue(parsed["ok"])
        self.assertAlmostEqual(parsed["ts"], 12.345678, places=6)
        self.assertEqual(len(parsed["world"]), 33)
        self.assertEqual(len(parsed["vis"]), 33)


if __name__ == "__main__":
    unittest.main()
