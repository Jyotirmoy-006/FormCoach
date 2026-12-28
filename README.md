# FormCoach

**A spatial form coach for workouts and yoga on PICO — your body and a calibrated "Personal Ghost", side by side in 3D.**

Built for the **Build with AI – PICO Space Program** hackathon (Unity Track + Best Use of Agentic Workflow; deadline **February 1, 2027 at 12:00 PM PT**, feature freeze January 25, target submission January 31, 2027).

> **Not medical advice.** FormCoach is a fitness & movement-awareness prototype for standing exercises only. Stop immediately if you feel pain.

---

## What FormCoach Does

| Feature | Implementation |
| --- | --- |
| **Spatial Mirror + Side View** | Live 17-joint 3D figure placed ~2.2 m ahead facing you like a mirror, paired with a smaller side-view panel for squat depth and torso lean (`PoseFigure.cs`, `FormCoachDemo.cs`). Passthrough is on by default. |
| **Personal Ghost ("You, Done Right")** | 5-second standing calibration averages and clamps your bone lengths, then rebuilds the ideal pose on *your* skeleton aligned to your live hips (`PoseMath.BuildPersonalGhost`, `CalibrationGuide.cs`). |
| **Angle Arcs + One-Tip Coach** | Color-coded joints (`green` / `yellow` / `red` / `grey` when occluded) with hold-time debounce, Physio@Home target-range angle arcs + live needle, floating 3D arrow, and one spoken/text tip at a time (`AngleArcVisual.cs`, `CoachAudio.cs`). |
| **Worst-Moment 3D Replay** | Freezes your worst frame next to your Personal Ghost on a turntable so you can inspect from any angle, with Ghost vs. Deviation-Only toggle (`WorstMomentReplay.cs`). |
| **3 Input Modes (1 Shared Engine)** | **Recorded Clip** (default offline judge-safe path, 12 clips packed via `ClipLibrary`), **Simulator** (presets & sliders, labelled `SIMULATED INPUT`), and **Sensor Bridge** (`TCP :7777` NDJSON with `"sensor lost"` fallback). |
| **Hands-Only Spatial Menu** | Native PICO `PXR_HandTracking` index-tip poke & pinch menu (`HandsOnlyMenu.cs`, `PicoHandPointerBridge.cs`) — pose switcher, input mode, level, replay, tutorial, stop / `"This hurts"` button, and disclaimer. |
| **Should-Have Extras** | 1. Adaptive targets (`Beginner` / `Regular` / `Advanced`) + safety variations (`AdaptiveDifficulty.cs`). 2. Hands-free pause/end gestures (`HandsFreeController.cs`). 3. Session metrics & JSON trend tracking (`SessionMetricsStore.cs`). 4. Offline-first AI Coach summary with zero API keys in the APK (`AiCoachService.cs`). |
| **Explainable Rules & Teach Mode** | Human-readable JSON rule files (`squat.json`, `warrior2.json`, `tree.json`) and Python Teach Mode synthesis from 3 good reps (`recorder/clip_recorder.py --teach`). |

**Privacy invariant:** Only 3D joint positions and visibility confidence scores are processed, streamed, or stored — **never video frames or images**.

---

## Repository Structure

```text
FormCoach/
├── AGENT_CONTEXT.md                  # Shared architecture invariants & agent log context
├── LICENSE                           # MIT License
├── docs/
│   ├── CONTRACT.md                   # Recorded Clip v1 & Sensor Bridge TCP :7777 spec
│   ├── FormCoach_Plan.pdf            # Product plan, stack & roadmap
│   ├── FormCoach_Market_Research.pdf # Competitor & academic research (YouMove, Physio@Home, FenceXR)
│   └── FormCoach_Innovation_Analysis.pdf # Must/Should prioritization
├── unity/
│   ├── Assets/FormCoach/
│   │   ├── PoseEngine/               # Pure C# 9 (netstandard2.1, zero UnityEngine refs, Newtonsoft.Json)
│   │   │   ├── Rules/                # squat.json, warrior2.json, tree.json
│   │   │   ├── PoseContracts.cs      # PoseFrame, PoseEvaluation, GhostPose, PoseEvent
│   │   │   ├── PoseMath.cs           # Joint angles, tilt, valgus, calibration, BuildPersonalGhost
│   │   │   ├── PoseEngine.cs         # Smoothing, debounce, rep FSM, events, worst-moment capture
│   │   │   ├── RuleLoader.cs         # JSON rule loader + validator
│   │   │   ├── InputSources.cs       # RecordedClip & Simulator sources
│   │   │   └── IsExternalInit.cs     # C# 9 init-only setter support for netstandard2.1
│   │   └── App/                      # Unity Spatial Mirror app
│   │       ├── Clips/                # 12 offline Recorded Clip v1 JSON files (packed into APK)
│   │       ├── Editor/               # RuleLibraryBuilder.cs, ClipLibraryBuilder.cs
│   │       ├── FormCoachDemo.cs      # Spatial Mirror, Ghost, Replay, Modes & HUD orchestrator
│   │       ├── PoseFigure.cs         # Live, translucent Ghost & Deviation-Only figure
│   │       ├── AngleArcVisual.cs     # Physio@Home target-range arc, needle & floating 3D arrow
│   │       ├── CoachAudio.cs         # Synthesized event chimes + Android/PICO TTS
│   │       ├── CalibrationGuide.cs   # 3-step guide + 5s standing calibration
│   │       ├── WorstMomentReplay.cs  # Frozen 3D worst frame vs Personal Ghost
│   │       ├── HandsOnlyMenu.cs      # World-space poke/pinch menu
│   │       ├── SensorBridgeClient.cs # TCP :7777 NDJSON client w/ fallback
│   │       ├── AdaptiveDifficulty.cs # Beginner / Regular / Advanced + safety hints
│   │       ├── HandsFreeController.cs# Raise-hands pause, step-out end
│   │       ├── SessionMetricsStore.cs# JSON history & cross-session trend tracking
│   │       ├── AiCoachService.cs     # Offline-first coaching summary (no API keys)
│   │       ├── RuleLibrary.cs / ClipLibrary.cs / InfoPanel.cs
│   └── Assets/Scripts/
│       ├── Diagnostics/              # HandProbe.cs, CameraProbe.cs, BridgeProbe.cs
│       └── Input/                    # PicoHandPointerBridge.cs (native PXR_HandTracking)
├── engine-tests/                     # External netstandard2.1 + xUnit suite (dotnet test)
├── recorder/
│   ├── contract_schema.py            # Shared v1 schema, Teach Mode, Y-down -> Y-up normalizer
│   ├── generate_clips.py             # Generates all 12 deterministic MVP clips + parity evaluator
│   ├── bridge_test.py                # Dual-mode TCP :7777 utility (--mode serve | --mode probe)
│   ├── clip_recorder.py              # Synthetic clip & Teach Mode CLI
│   ├── record_clip.py                # Live webcam MediaPipe recorder (no images saved)
│   ├── test_contract.py              # 9 automated contract, clip & Teach Mode tests
│   └── clips/                        # Local generated MVP clip files
└── tools/                            # PowerShell APK build, deploy & emulator scripts
```

---

## Automated Tests

```bash
# 1. Regenerate all 12 MVP clips (Squat, Warrior II, Tree Pose: good + 3 mistakes each)
python3 recorder/generate_clips.py

# 2. Python contract, clip rule-outcome, Teach Mode & coordinate-normalization tests
python3 -m unittest discover -s recorder -p "test_*.py" -v

# 3. Pure C# PoseEngine tests (compiled against netstandard2.1 + C# 9 + Newtonsoft.Json)
dotnet test engine-tests/FormCoach.PoseEngine.Tests
```

---

## PICO Emulator 6.3.x Testing Instructions

1. **Sync bundled assets in Unity 6 (`6000.6.12f1`):**
   - Open `unity/` in Unity Hub.
   - Run **FormCoach → Sync Rule Library** and **FormCoach → Sync Clip Library** (also runs automatically on Editor load and before build).
2. **Build & deploy APK (Windows PowerShell):**
   ```powershell
   .\tools\build.ps1
   .\tools\deploy.ps1
   ```
3. **Run in PICO Emulator 6.3.x (hands-only, no controller needed):**
   - Launch **FormCoach**. It starts immediately in **Recorded Clip** mode (default judge-safe offline path) with passthrough on, showing the live figure ~2.2 m ahead, the translucent Personal Ghost overlay, and the side-view panel.
   - Use hand tracking (**index-tip poke** or **pinch**) on the left world-space menu to switch poses (`Squat`, `Warrior II`, `Tree Pose`), input modes (`Recorded Clip`, `Simulator`, `Sensor Bridge`), difficulty (`Beginner`, `Regular`, `Advanced`), `Worst Replay`, `Ghost / Dev`, `5s Calibrate`, `Passthrough`, `Guide / Tips`, and `STOP · This Hurts`.
4. **Optional live Sensor Bridge over `adb`:**
   ```bash
   # Stream live synthetic 30 FPS NDJSON pose frames matching docs/CONTRACT.md
   adb -s emulator-5554 reverse tcp:7777 tcp:7777
   python3 recorder/bridge_test.py --mode serve --host 0.0.0.0 --port 7777 --fps 30

   # Or test Phase 1 BridgeProbe.cs round-trip latency ("ts" / "ack <ts>")
   adb -s emulator-5554 forward tcp:7777 tcp:7777
   python3 recorder/bridge_test.py --mode probe --host 127.0.0.1 --seconds 10
   ```
   Disconnecting the bridge displays `"sensor lost"` and automatically falls back to the active Recorded Clip.
5. **Teach Mode (generate a rule JSON from 3 good reps):**
   ```bash
   python3 recorder/clip_recorder.py --pose squat --teach \
     --base-rule unity/Assets/FormCoach/PoseEngine/Rules/squat.json \
     --out squat_taught.json
   ```

---

## Research Basis

- **YouMove** (*UIST 2013*): Overlaying the ideal movement on the user's own body roughly doubled short-term movement learning vs. video.
- **Physio@Home** (*CHI 2015*): Target-range angle wedges at joints and multi-view cues help users judge exact range.
- **AR Motion Guidance** (*arXiv:2510.00407*): Best viewpoint varies by exercise; showing fewer cues (**one tip at a time**) outperforms visual clutter.
- **FenceXR** (*arXiv:2609.19505*): Frozen 3D worst-moment replays with ghost/deviation overlays significantly improve error recognition.

## License

MIT — see [`LICENSE`](LICENSE).
