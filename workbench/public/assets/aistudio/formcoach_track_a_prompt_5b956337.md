# FormCoach — Track A AI Agent Prompt (Python Recorder, Sensor Bridge & Pure C# Pose Engine)

**Project:** FormCoach (`Jyotirmoy-006/FormCoach`)  
**Track:** Track A (`pose-engine` branch) — Python Recorder, Sensor Bridge & Pure C# Pose Engine  
**Competition:** Build with AI – PICO Space Program (Unity Track + Best Use of Agentic Workflow)  
**Current Status:** Phase 0 (Setup) & Phase 1 (Feasibility) complete → Starting **Phase 2 (Pose Engine)**  
**Key Dates:** `20 Jan` Should-tier cut-off · `25 Jan` Feature freeze · `31 Jan` Target submission (Deadline: `1 Feb 2027, 12:00 PT`)

> **Note:** Keep your AI coding agent chat logs saved in a shared folder for the **Best Use of Agentic Workflow** category.

---

## Copy-Paste Prompt for Your AI Coding Agent

```text
You are working on Track A (Python Recorder + Pure C# Pose Engine) in the `Jyotirmoy-006/FormCoach` monorepo (`unity/`, `recorder/`, `tools/`, `docs/`).

First, read `README.md`, `docs/FormCoach_Plan.pdf`, `docs/FormCoach_Market_Research.pdf`, `docs/FormCoach_Innovation_Analysis.pdf`, and inspect `recorder/`, `tools/`, and `unity/` so you have the exact existing structure. Do NOT modify Unity 3D scenes, prefabs, or UI layouts—my teammate owns Track B (`unity-app`).

=== FULL PROBLEM & PRODUCT CONTEXT ===
- Problem: Home exercisers lack a clear, spatial way to compare their body to correct form, joint by joint. Phone apps are 2D; VR cardio apps only track head/hands; Quest apps like Alo Moves XR / Holo-Body show fixed instructors without measuring the user's body; and in a headset you cannot see your own knees while squatting.
- Solution: FormCoach tracks the user's body (via Recorded Clip, Simulator, or Live Sensor Bridge over TCP port 7777), evaluates joint angles against explainable JSON rules, and renders a Spatial Mirror + Personal Ghost + colored joints (Green/Yellow/Red) + angle arcs + one tip at a time + worst-moment 3D replay.
- Research Backing:
  - YouMove (UIST 2013): Overlaying correct movement on the user's body doubled learning vs. video.
  - Physio@Home (CHI 2015): Target-range angle "wedges" at the joint + multiple camera views.
  - AR Motion Guidance (arXiv:2510.00407, Oct 2025): Best viewpoint depends on the exercise; showing more info doesn't always help -> supports "one tip at a time" and per-exercise camera views.
  - FenceXR (arXiv:2609.19505, Sep 2026): Monocular 3D replay + Deviation Overlay + joint-anchored feedback lifted novice error-detection accuracy from 37.5% to 64.1%.
- MVP Poses (standing only — avoid floor yoga in headset):
  1. `squat` (dynamic reps: standing -> going_down -> bottom -> coming_up; cameraView: side) — detects not deep enough, chest falling forward, knees caving in.
  2. `warrior2` (static hold; cameraView: front; auto-detects front leg) — detects front knee not bent enough, arms not level, torso leaning.
  3. `tree` (static balance; cameraView: front; auto-detects raised leg) — detects hips tilted, raised knee not turned out, torso leaning.
- Recorded Clip & Sensor Bridge Schema (`recorder/`):
  `{ "version": 1, "source": "mediapipe-pose-landmarker-full", "pose": "squat", "label": "too_shallow", "side": "none", "view": "side", "fps": 30, "joints": [...33], "frames": [{ "t": 0.033, "ok": true, "world": [[x,y,z]...33], "vis": [0.98...33] }] }`
  Only joint positions are processed/stored—never images or video.

=== YOUR TASKS (PHASE 2 — DAY 1 ONWARD) ===
1. Create/update `AGENT_CONTEXT.md` and `docs/CONTRACT.md` locking:
   - The Recorded Clip JSON schema (`version: 1`, `fps: 30`, 33 hip-centred `world` coordinates in metres, 33 `vis` scores).
   - The Sensor Bridge NDJSON stream over TCP port `7777` (`t`, `ok`, `world`, `vis`) with automatic fallback to Recorded Clip if the stream drops.
   - The pure C# `PoseFrame` contract (~17 core joints, `Vector3 Position`, `float Confidence`, `float TimestampSeconds`, `bool IsValid`) so Track B (Unity Spatial App) can build against it immediately.
2. Build a pure C# `PoseEngine` assembly inside `unity/` with ZERO `UnityEngine` graphics dependencies (use `System.Numerics.Vector3` so tests run outside Unity graphics):
   - Map MediaPipe's 33 landmarks to the ~17 core joints (`Nose`, `Left/RightShoulder`, `Left/RightElbow`, `Left/RightWrist`, `Left/RightHip`, `Left/RightKnee`, `Left/RightAnkle`, `Left/RightHeel`, `Left/RightFootIndex`).
   - Implement temporal smoothing and low-confidence filtering (grey out / ignore joints below threshold instead of judging them).
   - Implement 5-second standing bone-length calibration (average bone lengths over the window, lock them, clamp to human proportions) so the Personal Ghost can rebuild the reference pose on the user's own skeleton.
   - Implement joint-angle math (e.g., hip-knee-ankle) and axis-direction checks (vs vertical, horizontal, forward).
   - Implement JSON rule loader + starter rules for `squat.json`, `warrior2.json`, and `tree.json`.
   - Implement `Green` (in target range), `Yellow` (within margin), `Red` (beyond margin) with hold-time debounce to stop flicker, joint-importance ranking ("one tip at a time"), Squat rep state machine (`standing -> going_down -> bottom -> coming_up`, judged at `bottom`), and left/right auto-detection for Yoga poses.
   - Capture the worst-moment frame per set for 3D replay.
   - Implement `IPoseInputSource` adapters for Recorded Clip JSON files and Simulator input (presets + joint sliders).
3. Write automated unit tests covering: angle/direction math, color thresholds + hold-time debounce, low-confidence filtering, bone-length calibration, Squat rep counting, and left/right auto-detection. Run all tests and confirm 100% pass.
4. Check `recorder/` (`bridge_test.py` and clip recorder) to verify it matches `docs/CONTRACT.md` 1:1 and prepare to extend it with Teach Mode (3 good reps -> auto-generated rule JSON + reference clip).

Important: Keep your coding concise, well-tested, and strictly aligned with `docs/CONTRACT.md`. Summarize what you built and paste exact test results at the end.
```
