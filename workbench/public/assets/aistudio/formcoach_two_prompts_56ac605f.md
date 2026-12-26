# FormCoach — Two Complete AI Agent Prompts (Full Context + Day 1 Split)

**Project:** FormCoach (`Jyotirmoy-006/FormCoach`)  
**Competition:** Build with AI – PICO Space Program (Unity Track + Best Use of Agentic Workflow)  
**Source Context:** `FormCoach_Plan.pdf`, `FormCoach_Market_Research.pdf`, `FormCoach_Innovation_Analysis.pdf`, and `README.md`  
**Current Status:** Phase 0 (Setup) & Phase 1 (Feasibility) complete → Starting **Phase 2 (Pose Engine & Spatial App Foundations)**  
**Key Dates:** `20 Jan` Should-tier cut-off · `25 Jan` Feature freeze · `31 Jan` Target submission (Deadline: `1 Feb 2027, 12:00 PT`)

> **How to use this file:** Share it with your teammate. Both prompts include the **complete problem statement, research backing, innovation upgrades, tech stack, and shared data contract** so neither of you has to re-explain the PDFs to your AI coding agent. Work on separate Git branches (`pose-engine` and `unity-app`) and keep your AI agent chat logs saved for the **Best Use of Agentic Workflow** category.

---

## Shared Problem, Research & Architecture Context (Included in Both Prompts)

- **The Problem:** Home exercisers lack a clear, spatial way to compare their own body to correct form, joint by joint, and understand *what* to change. Phone apps show a small 2D skeleton across the room; existing VR fitness apps (*Supernatural*, *FitXR*) track only head and hands; *Alo Moves XR* and *Holo-Body* show fixed life-size instructors on Quest without measuring/correcting the user's own body; and in a headset you cannot see your own knees while squatting.
- **Our Differentiation (Evidence-Backed):** FormCoach is pitched as **a new combination on a new platform (PICO), backed by research evidence**—the first PICO app combining **measured full-body tracking (including legs)** + **joint-by-joint 3D comparison** + **joint-anchored feedback** + **worst-moment 3D replay** + **explainable JSON rules**.
  - *YouMove (UIST 2013):* Overlaying correct movement on the user's body doubled learning vs. video.
  - *Physio@Home (CHI 2015):* Target-range angle "wedges" at the joint + multiple camera views.
  - *AR Motion Guidance (arXiv:2510.00407, Oct 2025):* Best viewpoint depends on the exercise; showing more info doesn't always help → supports **"one tip at a time"** and per-exercise camera views.
  - *FenceXR (arXiv:2609.19505, Sep 2026):* Monocular 3D replay + Deviation Overlay + joint-anchored feedback lifted novice error-detection accuracy from 37.5% to 64.1%.
- **3 Standing MVP Movements (Avoid floor yoga in headset):**
  1. **Squat** (`dynamic` reps: `standing → going_down → bottom → coming_up`, `side` view) — detects *not deep enough, chest falling forward, knees caving in*.
  2. **Warrior II** (`static` hold, `front` view, auto-detects front leg) — detects *front knee not bent enough, arms not level, torso leaning*.
  3. **Tree Pose** (`static` balance, `front` view, auto-detects raised leg) — detects *hips tilted, raised knee not turned out, torso leaning*.
- **Must-Have Upgrades (`FormCoach_Innovation_Analysis.pdf`):**
  1. **Spatial Mirror Layout:** Your figure faces you ~2 m ahead like a mirror with the ghost overlaid, plus a small **side-view panel** beside it so squat depth and back angle stay visible while facing forward.
  2. **Personal Ghost ("You, Done Right"):** 5-second standing calibration measures your bone lengths and rebuilds the reference pose on *your* skeleton via forward kinematics—where you and the ghost separate, the gap *is* the correction.
  3. **Angle Arcs + One Tip at a Time:** Show target angle ranges as arcs/wedges at the joint; rank wrong joints by importance and show only one tip at a time + spoken voice tips.
  4. **Calibration + Visibility Handling:** Grey out / ignore low-confidence joints instead of judging them.
  5. **Teach Mode (PC Python Tool):** Record 3 good reps → auto-generate the JSON rule file + reference clip (**Exercise Pack**) in ~60 seconds.
  6. **Sensor Bridge (PC → PICO over TCP Port `7777`):** Streams 33 MediaPipe 3D joints at ~30 FPS over local Wi-Fi (or `adb forward tcp:7777 tcp:7777`), replacing the risky in-APK pose model. **Recorded Clip** remains the deterministic default for judges; **Simulator** provides interactive sliders labelled *"Simulated input"*.
- **Tech Stack:** Unity `6000.6.12f1` (URP, IL2CPP, Android ARM64, `HandsOnly`), PICO Unity SDK `6.3.2` (`ByteDance.PICO.XR`), XR Interaction Toolkit `3.7.0`, PICO CLI `1.0.1`, PICO Emulator `6.3.1`, Python `3.11` + MediaPipe Pose Landmarker (full model, 33 landmarks in hip-centred 3D metres) + OpenCV.

---

## Prompt 1 — Track A: Python Recorder, Sensor Bridge & Pure C# Pose Engine

> **Who runs this:** The teammate owning the **Pose Engine, JSON Rules, Recorder/Teach Mode, and Unit Tests** (on branch `pose-engine`).

```text
You are working on Track A (Python Recorder + Pure C# Pose Engine) in the `Jyotirmoy-006/FormCoach` monorepo (`unity/`, `recorder/`, `tools/`, `docs/`).

First, read `README.md`, `docs/FormCoach_Plan.pdf`, `docs/FormCoach_Market_Research.pdf`, `docs/FormCoach_Innovation_Analysis.pdf`, and inspect `recorder/`, `tools/`, and `unity/` so you have the exact existing structure. Do NOT modify Unity 3D scenes, prefabs, or UI layouts—my teammate owns Track B (`unity-app`).

=== FULL PROBLEM & PRODUCT CONTEXT ===
- Problem: Home exercisers lack a clear, spatial way to compare their body to correct form, joint by joint. Phone apps are 2D; VR cardio apps only track head/hands; Quest apps like Alo Moves XR / Holo-Body show fixed instructors without measuring the user's body; and in a headset you cannot see your own knees while squatting.
- Solution: FormCoach tracks the user's body (via Recorded Clip, Simulator, or Live Sensor Bridge over TCP port 7777), evaluates joint angles against explainable JSON rules, and renders a Spatial Mirror + Personal Ghost + colored joints (Green/Yellow/Red) + angle arcs + one tip at a time + worst-moment 3D replay.
- MVP Poses (standing only):
  1. `squat` (dynamic reps: standing -> going_down -> bottom -> coming_up; cameraView: side)
  2. `warrior2` (static hold; cameraView: front; auto-detects front leg)
  3. `tree` (static balance; cameraView: front; auto-detects raised leg)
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

---

## Prompt 2 — Track B: Unity Spatial App, PICO Integration & Spatial Mirror

> **Who runs this:** The teammate owning the **Unity 3D Room, Spatial Mirror, Personal Ghost, Hand-Pointer UI, and PICO Emulator/APK Builds** (on branch `unity-app`).

```text
You are working on Track B (Unity Spatial App & PICO Integration) in the `Jyotirmoy-006/FormCoach` monorepo (`unity/`, `recorder/`, `tools/`, `docs/`).

First, read `README.md`, `docs/FormCoach_Plan.pdf`, `docs/FormCoach_Market_Research.pdf`, `docs/FormCoach_Innovation_Analysis.pdf`, and `docs/CONTRACT.md` (if present), and inspect `unity/` and `tools/`. Do NOT rewrite the pure C# Pose Engine math or Python recorder—my teammate owns Track A (`pose-engine`).

=== FULL PROBLEM & PRODUCT CONTEXT ===
- Problem: Home exercisers lack a clear, spatial way to compare their body to correct form, joint by joint. Phone apps are 2D; VR cardio apps only track head/hands; Quest apps like Alo Moves XR / Holo-Body show fixed instructors without measuring the user's body; and in a headset you cannot see your own knees while squatting.
- Solution & Research-Backed UX:
  1. Spatial Mirror Layout (Must): Place the user's live 3D figure facing them ~2 m ahead like a mirror with the translucent Personal Ghost overlaid, plus a small side-view panel beside it so squat depth and back angle are visible while facing forward (left/right mirrored consistently).
  2. Personal Ghost (Must): Rebuild the reference pose on the user's calibrated bone lengths (from the 5-second standing calibration) and align its hips to the user's hips so any gap between the two bodies is the exact correction.
  3. Joint-Anchored Feedback (Must): Color joints Green / Yellow / Red (grey for low-confidence), render target angle-range arcs/wedges at the active joint (Physio@Home style), show floating 3D arrows + only ONE tip at a time (AR Motion Guidance 2025), and play spoken voice tips (TTS) so users don't have to read while moving.
  4. Worst-Moment 3D Replay (Must): Freeze the user's worst frame next to the ideal Personal Ghost after a set so they can walk around and inspect the mistake from any 3D angle (FenceXR style).
- Tech Stack & Constraints:
  - Unity `6000.6.12f1` (URP, IL2CPP, Android ARM64, `HandsOnly` hand tracking), PICO Unity SDK `6.3.2` (`ByteDance.PICO.XR`), XR Interaction Toolkit `3.7.0`, XR Hands, PICO CLI `1.0.1`, PICO Emulator `6.3.1`.
  - Use `Pico-Developer/PICO-Unity-SDK-Skills` patterns for SDK `6.3.x` / `HandsOnly` / passthrough / emulator compatibility.
  - Keep `Recorded Clip` as the default mode for judges (offline & deterministic), `Simulator` as an interactive sandbox (sliders labelled "Simulated input"), and `Sensor Bridge` (TCP port `7777` via `adb forward tcp:7777 tcp:7777`) as the live input stream with clean fallback to Recorded Clip if disconnected.
  - Maintain 60 FPS in the PICO Emulator and never embed API keys in the APK.

=== YOUR TASKS (PHASE 2 — DAY 1 ONWARD) ===
1. Verify/complete the remaining Phase 1 hand-menu pinch test in the PICO Emulator (`HandsOnly` mode) using `tools/build.ps1` and `tools/deploy.ps1`.
2. Set up the Unity Spatial View scaffolding against the `PoseFrame` / `PoseEvaluation` contract in `docs/CONTRACT.md` (use mock/dummy `PoseFrame` data until Track A merges):
   - Build the **Spatial Mirror** rig (~2 m ahead, facing user, consistent left/right mirroring) + small **side-view panel** for Squat depth and torso lean.
   - Build the **Live 3D Figure** (joint spheres + limb bones) supporting `Green / Yellow / Red / Grey (low confidence)` materials and the **Personal Ghost** translucent rig.
   - Build the **Target Angle-Range Arc** indicator at a joint, **3D floating arrow + single-tip callout**, and **TTS voice tip** hook.
   - Build the **Hand-Pointer Menu** (select pose: Squat / Warrior II / Tree; switch mode: Recorded Clip / Simulator / Live Sensor Bridge; start 5-second calibration) and **Score / Rep Counter** panel.
   - Build the **TCP Port `7777` Sensor Bridge client** in Unity (non-blocking background reader parsing NDJSON `t`, `ok`, `world`, `vis` into `PoseFrame`, with clean fallback if disconnected).
3. Build and deploy to the PICO Emulator via `tools/build.ps1` and `tools/deploy.ps1` to confirm `HandsOnly` launch, pinch interaction, and 60 FPS stability.

Important: Keep Unity scene/prefab changes cleanly scoped to `unity/` so there are no merge conflicts with Track A's `PoseEngine` and `recorder/` work. Summarize what you built and any emulator test results at the end.
```
