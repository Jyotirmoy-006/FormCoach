# FormCoach — Shared Data Contract (Track A ↔ Track B)

**Version:** `1` (Locked for Phase 2)  
**Owner:** Track A (`pose-engine`) · Consumed by Track B (`unity-app`)

---

## 1. Recorded Clip JSON Schema (`version: 1`)

Stored under `recorder/clips/*.json`. Contains **only** 3D landmark positions and confidence scores — never images or video.

```json
{
  "version": 1,
  "source": "mediapipe-pose-landmarker-full",
  "pose": "squat",
  "label": "too_shallow",
  "side": "none",
  "view": "side",
  "fps": 30,
  "joints": [
    "nose", "left_eye_inner", "left_eye", "left_eye_outer",
    "right_eye_inner", "right_eye", "right_eye_outer",
    "left_ear", "right_ear", "mouth_left", "mouth_right",
    "left_shoulder", "right_shoulder", "left_elbow", "right_elbow",
    "left_wrist", "right_wrist", "left_pinky", "right_pinky",
    "left_index", "right_index", "left_thumb", "right_thumb",
    "left_hip", "right_hip", "left_knee", "right_knee",
    "left_ankle", "right_ankle", "left_heel", "right_heel",
    "left_foot_index", "right_foot_index"
  ],
  "frames": [
    {
      "t": 0.033,
      "ok": true,
      "world": [[0.0, 1.62, 0.03], "...33 [x, y, z] metres"],
      "vis": [0.98, "...33 floats in [0.0, 1.0]"]
    }
  ]
}
```

### Field Constraints
| Field | Type | Constraints |
| --- | --- | --- |
| `version` | `int` | Must equal `1` |
| `source` | `string` | Default `"mediapipe-pose-landmarker-full"` |
| `pose` | `string` | `"squat" \| "warrior2" \| "tree"` (or custom Teach Mode id) |
| `label` | `string` | Short clip slug, e.g. `"good_reps"`, `"too_shallow"` |
| `side` | `string` | `"none" \| "left" \| "right"` |
| `view` | `string` | `"side" \| "front"` |
| `fps` | `number` | Target `30` |
| `joints` | `string[33]` | Ordered MediaPipe landmark names |
| `frames[].t` | `float` | Seconds since clip/stream start, monotonically increasing |
| `frames[].ok` | `bool` | `false` drops frame cleanly from evaluation |
| `frames[].world` | `float[33][3]` | Hip-centred 3D metres (`+Y` up, `+Z` forward toward mirror) |
| `frames[].vis` | `float[33]` | Visibility confidence in `[0.0, 1.0]` |

---

## 2. Sensor Bridge NDJSON Stream (TCP Port `7777`)

Streamed over local Wi-Fi or USB tunnel (the PC script listens and Unity connects; in the emulator run `adb reverse tcp:7777 tcp:7777` and connect to `127.0.0.1:7777`). One UTF-8 JSON object per line (`\n`-delimited):

```json
{"t": 0.033, "ok": true, "world": [[0,1.62,0.03], ...33], "vis": [0.98, ...33]}
```

### Fallback Policy
- Track B reads lines asynchronously on a background thread without blocking rendering.
- If the socket fails to connect or stalls beyond `1.5 s`, Track B **automatically falls back to the active Recorded Clip** and keeps the session running deterministically.

---

## 3. Pure C# `PoseFrame` Contract (17 Core Joints)

Zero `UnityEngine` graphics dependencies — uses `System.Numerics.Vector3`.

```csharp
namespace FormCoach.PoseEngine;

public enum CoreJoint
{
    Nose = 0,
    LeftShoulder = 1,
    RightShoulder = 2,
    LeftElbow = 3,
    RightElbow = 4,
    LeftWrist = 5,
    RightWrist = 6,
    LeftHip = 7,
    RightHip = 8,
    LeftKnee = 9,
    RightKnee = 10,
    LeftAnkle = 11,
    RightAnkle = 12,
    LeftHeel = 13,
    RightHeel = 14,
    LeftFootIndex = 15,
    RightFootIndex = 16
}

public enum PoseEventKind
{
    RepCompleted = 0,
    CheckFixed = 1,
    NeedVisibility = 2
}

public sealed class PoseEvent
{
    public PoseEventKind Kind { get; init; }
    public string Message { get; init; } = string.Empty;
    public string? CheckId { get; init; }
    public CoreJoint? Joint { get; init; }
    public float TimestampSeconds { get; init; }
}

public readonly struct JointSample
{
    public System.Numerics.Vector3 Position { get; }
    public float Confidence { get; }
}

public sealed class PoseFrame
{
    public float TimestampSeconds { get; }
    public bool IsValid { get; }
    public JointSample[] Joints { get; } // Length 17 (indexed by (int)CoreJoint)
}

public sealed class PoseEvaluation
{
    public System.Numerics.Vector3[] GhostPose { get; init; } // Length 17, aligned to live hips
    public System.Collections.Generic.IReadOnlyList<PoseEvent> Events { get; init; }
    // ...Pose, Score, RepCount, SquatPhase, DetectedSide, JointStatuses, Evaluations, ActiveTip, WorstMoment
}
```

### MediaPipe 33 → 17 Core Joint Mapping
| `CoreJoint` | MediaPipe Index | Name |
| --- | --- | --- |
| `Nose` | `0` | `nose` |
| `LeftShoulder` | `11` | `left_shoulder` |
| `RightShoulder` | `12` | `right_shoulder` |
| `LeftElbow` | `13` | `left_elbow` |
| `RightElbow` | `14` | `right_elbow` |
| `LeftWrist` | `15` | `left_wrist` |
| `RightWrist` | `16` | `right_wrist` |
| `LeftHip` | `23` | `left_hip` |
| `RightHip` | `24` | `right_hip` |
| `LeftKnee` | `25` | `left_knee` |
| `RightKnee` | `26` | `right_knee` |
| `LeftAnkle` | `27` | `left_ankle` |
| `RightAnkle` | `28` | `right_ankle` |
| `LeftHeel` | `29` | `left_heel` |
| `RightHeel` | `30` | `right_heel` |
| `LeftFootIndex` | `31` | `left_foot_index` |
| `RightFootIndex` | `32` | `right_foot_index` |

---

## 4. Rule JSON Schema (`rules/*.json`)

- `version`: `1`
- `pose`: `"squat" | "warrior2" | "tree"`
- `type`: `"dynamic" | "static"`
- `cameraView`: `"side" | "front"`
- `autoDetectSide`: `bool`
- `confidenceThreshold`: `float` (default `0.60`; joints below are `LowConfidence` / greyed out and excluded from scoring)
- `holdDebounceSeconds`: `float` (default `0.18`; prevents single-frame color flicker)
- `checks[]`: each defines `id`, `label`, `metric` (`joint_angle | axis_tilt | knee_valgus | arm_level | hip_level | knee_turnout`), `joints[]`, `anchorJoint`, `sideBound`, `targetMin`, `targetMax`, `margin`, `priority` (lower = higher importance for "one tip at a time"), `tipLow`, `tipHigh`.

## 5. Unity compatibility rules (engine C#)

The engine is compiled by **Unity 6 (C# 9, .NET Standard 2.1 API)**, not .NET 8. `engine-tests/FormCoach.PoseEngine` builds the same sources with the same limits, so if `dotnet test` passes, Unity compiles it too.

- Engine sources live in `unity/Assets/FormCoach/PoseEngine/`. Unity only compiles code inside `Assets/`.
- No C# 10+ features: no `namespace X;`, `global using`, `record struct`, `required`, raw string literals or list patterns.
- JSON: **Newtonsoft.Json** (ships with Unity), not System.Text.Json.
- `init` accessors are fine (`IsExternalInit.cs` provides the missing type).
- No `UnityEngine` references (`noEngineReferences: true`); use `System.Numerics`.
- Clip and bridge coordinates: hip-centred metres, `+Y` up, `+Z` toward the camera. `recorder/record_clip.py` converts real MediaPipe output (`x, -y, -z`) before writing.
