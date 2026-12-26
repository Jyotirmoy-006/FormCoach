# FormCoach

**Spatial full-body form coaching for PICO — joint by joint, with explainable rules and worst-moment 3D replay.**

FormCoach is a submission for the **Build with AI – PICO Space Program** (Unity Track + Best Use of Agentic Workflow). It evaluates standing exercises from 3D skeletal landmarks against explainable JSON rules so users see *what* to adjust — one tip at a time — without storing video or images.

---

## Why FormCoach?

Home exercisers lack a clear, spatial way to compare their body to proper form:

- **Phone apps** show a small 2D skeleton across the room.
- **VR fitness apps** (*Supernatural*, *FitXR*) track only head and hands.
- **Existing XR yoga/fitness apps** (*Alo Moves XR*, *Holo-Body*) display fixed instructors without measuring or correcting the user's own body.
- In a headset, you cannot see your own knees while squatting.

FormCoach combines **full-body tracking (including legs)**, **joint-by-joint 3D comparison**, **joint-anchored feedback**, **worst-moment 3D replay**, and **explainable JSON rules** — backed by published HCI/XR research:

| Research Paper | Design Principle Applied |
| --- | --- |
| *YouMove* (UIST 2013) | Overlaying the correct movement on the user's body doubled learning vs. video → **Personal Ghost** |
| *Physio@Home* (CHI 2015) | Target-range angle wedges at the joint + multiple viewpoints → **Angle Arcs + Side-View Panel** |
| *AR Motion Guidance* (arXiv:2510.00407, Oct 2025) | Optimal viewpoint depends on the exercise; less clutter helps → **Per-exercise camera view + One tip at a time** |
| *FenceXR* (arXiv:2609.19505, Sep 2026) | 3D replay + deviation overlay lifted novice error detection from 37.5% to 64.1% → **Worst-moment 3D replay** |

---

## MVP Standing Movements

Floor yoga poses are intentionally avoided in-headset. The three core movements are:

| Pose | Type | Default View | Side Auto-Detect | Checks |
| --- | --- | --- | --- | --- |
| **`squat`** | Dynamic reps (`standing → going_down → bottom → coming_up`) | `side` | No | Knee depth, chest/torso lean, knee cave (valgus) |
| **`warrior2`** | Static hold | `front` | Yes (front bent leg) | Front knee bend, arms level, torso vertical |
| **`tree`** | Static balance | `front` | Yes (raised ankle) | Hips level, raised knee turnout, torso lean |

---

## Architecture (Two-Track Split)

The repository splits cleanly into two independent tracks connected by a locked schema (`docs/CONTRACT.md`):

- **Track A (`pose-engine` branch — this workspace):**
  - `docs/CONTRACT.md` & `AGENT_CONTEXT.md` — shared data contracts & architecture invariants.
  - `unity/Assets/FormCoach/PoseEngine/` — pure C# engine (`System.Numerics.Vector3` only, **zero `UnityEngine` graphics dependencies**).
  - `engine-tests/FormCoach.PoseEngine.Tests/` — xUnit test suite covering math, visibility filtering, debounce, calibration, rep counting, and side detection.
  - `unity/Assets/FormCoach/PoseEngine/Rules/` — starter explainable rule JSONs (`squat.json`, `warrior2.json`, `tree.json`).
  - `recorder/` — Python Sensor Bridge test server (TCP `:7777` NDJSON), Recorded Clip exporter, Teach Mode rule synthesizer, and `unittest` contract suite.
- **Track B (`unity-app` branch — teammate):**
  - Unity 3D Spatial Mirror rig, Personal Ghost rendering, angle-range wedges, hand-pointer UI, TTS voice tips, and PICO Emulator/APK builds.

### Input Modes & Fallback Policy

1. **Recorded Clip (default for judges):** Offline, deterministic JSON clips (`version: 1`, `fps: 30`, 33 hip-centred landmarks in metres).
2. **Simulator:** Interactive presets and sliders, always explicitly labelled *"Simulated input"*.
3. **Sensor Bridge (TCP port `7777`):** Live NDJSON stream (`{ t, ok, world, vis }`) over Wi-Fi or, in the emulator, `adb reverse tcp:7777 tcp:7777`. Automatically falls back to the active Recorded Clip if disconnected.

> **Privacy:** Only 3D joint positions and visibility confidence scores are processed, streamed, or stored — never images or video.

---

## Repository Structure

```text
├── AGENT_CONTEXT.md                  # Track A scope, research context, and invariants
├── README.md                         # Project overview & quickstart
├── docs/
│   └── CONTRACT.md                   # Locked Recorded Clip v1, TCP :7777 NDJSON, and PoseFrame contract
├── recorder/
│   ├── contract_schema.py            # Shared MediaPipe 33-landmark schema, validators & Teach Mode synthesizer
│   ├── bridge_test.py                # TCP port 7777 NDJSON streaming test server (30 FPS)
│   ├── clip_recorder.py              # CLI Recorded Clip v1 exporter + --teach rule generator
│   ├── test_contract.py              # Automated Python unittest suite
│   └── clips/
│       └── squat_sample.json         # Sample 30-frame landmark-only clip
├── unity/
│   └── Assets/FormCoach/PoseEngine/  # Compiled by Unity (C# 9, .NET Standard 2.1)
│       ├── FormCoach.PoseEngine.asmdef  # noEngineReferences: true
│       ├── PoseContracts.cs          # CoreJoint (17), PoseFrame, DTOs, MediaPipeMapper
│       ├── PoseMath.cs               # Joint angle, axis tilt, knee valgus & 5s standing calibration
│       ├── RuleLoader.cs             # Strict JSON rule loader & validator (Newtonsoft.Json)
│       ├── PoseEngine.cs             # Smoothing, occlusion filter, debounce, rep FSM, worst-moment capture
│       ├── InputSources.cs           # IPoseInputSource (RecordedClip & Simulator)
│       ├── IsExternalInit.cs         # Enables C# 9 'init' on Unity
│       └── Rules/
│           ├── squat.json
│           ├── warrior2.json
│           └── tree.json
├── engine-tests/                     # .NET projects OUTSIDE Unity, same C# 9 limits
│   ├── FormCoach.PoseEngine/         # csproj that compiles the Unity sources above
│   └── FormCoach.PoseEngine.Tests/   # xUnit verification suite
└── workbench/                        # Track A browser workbench (file inspector, rule validator, test runner)
```

---

## Quickstart

### 1. Run Python Contract Tests
```bash
python3 -m unittest discover -s recorder -p "test_*.py" -v
```
Latest verified result:
```text
Ran 6 tests in 0.004s — OK
```

### 2. Export a Sample Recorded Clip or Run Teach Mode
```bash
# Export a 3-second landmark-only clip (schema v1)
python3 recorder/clip_recorder.py --pose squat --label too_shallow --view side --duration 3.0 --out recorder/clips/squat_sample.json

# Generate an updated rule JSON from 3 good rep peak frames (Teach Mode)
python3 recorder/clip_recorder.py --pose squat --teach --base-rule unity/Assets/FormCoach/PoseEngine/Rules/squat.json --out squat_taught.json
```

### 3. Start the Sensor Bridge Test Server (TCP `:7777`)
```bash
python3 recorder/bridge_test.py --port 7777 --fps 30
```
The PC script listens and the Unity app connects to it. In the PICO emulator, let the app reach this PC, then connect to `127.0.0.1:7777`:
```bash
adb -s emulator-5554 reverse tcp:7777 tcp:7777
```

### 4. Run Pure C# PoseEngine Unit Tests (local machine with .NET 8 SDK)
```bash
dotnet test engine-tests/FormCoach.PoseEngine.Tests
```
The engine project builds with **C# 9 + .NET Standard 2.1**, the same limits as Unity 6, so passing here means Unity compiles it too.

### 5. Run the Track A Browser Workbench
```bash
cd workbench
bun install && bun run dev     # npm also works: npm install --legacy-peer-deps && npm run dev
```
Use the workbench to browse, copy, or download every Track A file, validate edited rule JSONs, and run the 8-check Pose Engine parity suite.

---

## Shared Data Contract Snapshot

**Recorded Clip JSON (`version: 1`)**
```json
{
  "version": 1,
  "source": "mediapipe-pose-landmarker-full",
  "pose": "squat",
  "label": "too_shallow",
  "side": "none",
  "view": "side",
  "fps": 30,
  "joints": ["nose", "...33 MediaPipe landmark names"],
  "frames": [
    { "t": 0.033, "ok": true, "world": [[0.0, 1.62, 0.03], "...33 [x,y,z] metres"], "vis": [0.98, "...33 floats"] }
  ]
}
```

**Sensor Bridge NDJSON Line (TCP `:7777`)**
```json
{"t":0.033,"ok":true,"world":[[0.0,1.62,0.03],"...33"],"vis":[0.98,"...33"]}
```

See [`docs/CONTRACT.md`](docs/CONTRACT.md) for the complete 33 → 17 core joint mapping, rule JSON constraints, and fallback behavior.

---

## Target Milestones

- **20 Jan:** Should-tier cut-off
- **25 Jan:** Feature freeze
- **31 Jan:** Target submission *(Deadline: 1 Feb 2027, 12:00 PT)*

> **Agentic Workflow Submission:** Keep AI coding agent chat logs saved in a shared folder for the *Best Use of Agentic Workflow* category.

---

## License

Apache-2.0
