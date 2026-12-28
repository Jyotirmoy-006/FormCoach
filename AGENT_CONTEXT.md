# FormCoach — Agent Context (Track A: `pose-engine`)

## Scope & Ownership
- **Repository:** `Jyotirmoy-006/FormCoach`
- **Track A (this branch: `pose-engine`):** Python Recorder (`recorder/`), Sensor Bridge TCP `:7777` schema, Pure C# `PoseEngine` (`unity/Assets/FormCoach/PoseEngine/`), JSON rule files, and automated unit tests (`unity/PoseEngine.Tests/`).
- **Track B (do NOT modify):** Unity 3D scenes, prefabs, Spatial Mirror rig, Personal Ghost rendering, hand-pointer UI, and PICO Emulator/APK builds (`unity-app`).

## Product & Research Context
- **Problem:** Home exercisers lack a clear, spatial way to compare their body to correct form, joint by joint. VR fitness apps (*Supernatural*, *FitXR*) track only head and hands; *Alo Moves XR* and *Holo-Body* show fixed instructors without measuring the user's own body.
- **Evidence Backing:**
  - *YouMove (UIST 2013):* Overlaying correct movement on the user's body doubled learning vs. video.
  - *Physio@Home (CHI 2015):* Target-range angle wedges at the joint + multiple camera views.
  - *AR Motion Guidance (arXiv:2510.00407, Oct 2025):* Per-exercise camera view + one tip at a time.
  - *FenceXR (arXiv:2609.19505, Sep 2026):* 3D replay + deviation overlay + joint-anchored feedback lifted novice error-detection accuracy from 37.5% to 64.1%.

## MVP Standing Movements (No Floor Yoga)
1. `squat` (`dynamic` reps: `standing -> going_down -> bottom -> coming_up`, `cameraView: side`) — depth, chest lean, knee valgus.
2. `warrior2` (`static` hold, `cameraView: front`, auto-detects front bent leg) — front knee bend, arms level, torso vertical.
3. `tree` (`static` balance, `cameraView: front`, auto-detects raised leg) — hips level, raised knee turnout, torso lean.

## Architecture Invariants
- Shared contract lives in `docs/CONTRACT.md`. Never break field names without coordinating Track A + Track B via PRs into `main`.
- Pure C# `PoseEngine` lives under `unity/Assets/FormCoach/PoseEngine/` so Unity compiles it automatically, targeting **`netstandard2.1` + C# 9.0 + `Newtonsoft.Json`** with **zero `UnityEngine` graphics dependencies**.
- `PoseEvaluation` provides `GhostPose` (calibrated Personal Ghost aligned to live hips) and `Events` (`RepCompleted`, `CheckFixed`, `NeedVisibility`).
- Only 3D joint positions and visibility scores are stored or streamed — **never video frames or images**.
- `Recorded Clip` is the deterministic offline default for judges; `Sensor Bridge` (TCP `:7777`) falls back cleanly to `Recorded Clip` on disconnect.
- `Simulator` mode is always clearly labelled *"Simulated input"*.
