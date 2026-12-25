# FormCoach shared contract v1 (DRAFT – lock after both sides approve)

This is the only interface between the **engine side** (Python + pure C# pose engine) and the **app side**
(Unity spatial app, PICO builds). If both sides follow it, neither blocks the other.

Code: `unity/Assets/FormCoach/Core/Contracts/` (`PoseFrame.cs`, `FrameResult.cs`, `Interfaces.cs`).
The `FormCoach.Core` assembly has **no UnityEngine references**, so it builds in Unity *and* in a plain .NET test project.

**Change rule:** anything in `Core/Contracts/` or in this file changes only through a PR approved by both people.
Additive changes (new optional field, new enum value at the end) bump to v1.x. Breaking changes bump to v2.

---

## 1. Data flow

```
IPoseSource  --PoseFrame-->  IFormEngine.Process()  --FrameResult-->  Unity app (render, voice, UI)
 (clip / simulator / bridge / PICO trackers)
```

- One `PoseFrame` in, one `FrameResult` out, about 30 times a second.
- The app never computes angles or decides colors. The engine never touches Unity objects.

## 2. Joints (17, fixed order)

| # | Joint | From MediaPipe Pose (33) |
|---|---|---|
| 0 | Head | 0 nose |
| 1 | Neck | mean of 11, 12 (shoulders) |
| 2 / 3 | Left/RightShoulder | 11 / 12 |
| 4 / 5 | Left/RightElbow | 13 / 14 |
| 6 / 7 | Left/RightWrist | 15 / 16 |
| 8 | Pelvis | mean of 23, 24 (hips) |
| 9 / 10 | Left/RightHip | 23 / 24 |
| 11 / 12 | Left/RightKnee | 25 / 26 |
| 13 / 14 | Left/RightAnkle | 27 / 28 |
| 15 / 16 | Left/RightFoot | 31 / 32 (foot_index) |

Left/right always means the **subject's anatomical side** (MediaPipe already reports it that way).
Derived joints take the **lower** confidence of their two sources.

## 3. Coordinate space ("sensor space")

- Metres, origin at Pelvis, **Y up**, **X = sensor's right**, **Z = away from sensor** (Unity handedness).
- From MediaPipe world landmarks: `X = x, Y = -y, Z = z`, then subtract Pelvis.
- No mirroring in data. Mirroring is only a display choice in the app (Spatial Mirror view).
- `time` = seconds, monotonic within a session or clip.

## 4. Confidence and visibility

- `confidence[j]` is 0..1 (MediaPipe `visibility`).
- Below `ConfidencePolicy.MinVisible` (0.5) a joint is **not judged**: its status is `NotVisible` (grey), its checks are skipped, and no tip is produced from it.
- If a check the exercise needs stays not visible for more than 1.5 s, the engine raises `NeedVisibility` with a speakable message ("Turn sideways so I can see your knees").

## 5. Engine output (`FrameResult`) – what the app relies on

| Field | Meaning for the app |
|---|---|
| `joints[17]` | Color per joint: NotJudged (default style), Good green, Warn yellow, Bad red, NotVisible grey |
| `checks[]` | One per active rule. Contains everything to draw an **angle arc**: anchor joint, a/b joints, current value, target min/max, margin, fix direction |
| `tip` | **At most one** active tip (text + anchor joint + direction). The app shows and speaks it. The engine handles hold time so tips don't flicker |
| `score` | 0..100 for the current rep/hold, -1 if not available |
| `phase`, `repCount` | Squat state machine output |
| `events[]` | RepCompleted, HoldStarted/Broken, TipChanged, CheckFixed (app plays "good" sound), NeedVisibility, CalibrationDone |
| `reference` | The correct pose on the **user's calibrated skeleton**, Pelvis-aligned, same space as input. Null before calibration. Drives the Personal Ghost |
| `side` | "left"/"right" front or standing leg for asymmetric poses |

Stability rules (engine side): smoothing, a color must hold for about 0.3 s before it changes, and a tip must hold for about 1 s before it changes.

## 6. Rule file (exercise definition) – JSON

One file per exercise: `unity/Assets/FormCoach/Exercises/<id>.json` (also loadable from disk for Teach Mode).
Parsed with Newtonsoft.Json (available in Unity and on NuGet).

```json
{
  "version": 1,
  "id": "warrior2",
  "name": "Warrior II",
  "type": "hold",
  "view": "front",
  "sides": "auto",
  "level": { "beginner": 1.5, "regular": 1.0, "advanced": 0.7 },
  "checks": [
    {
      "id": "front_knee",
      "kind": "angle",
      "joints": ["Hip", "Knee", "Ankle"],
      "limb": "front",
      "target": [85, 100],
      "margin": 12,
      "priority": 1.0,
      "when": "hold",
      "tipLow":  "Straighten your front knee a little",
      "tipHigh": "Bend your front knee more"
    },
    {
      "id": "arms_level",
      "kind": "vsHorizontal",
      "joints": ["Shoulder", "Wrist"],
      "limb": "both",
      "target": [0, 10],
      "margin": 10,
      "priority": 0.6,
      "when": "hold",
      "tipHigh": "Lift your arms to shoulder height"
    }
  ]
}
```

Squat adds a rep definition:

```json
"type": "reps",
"rep": { "driver": { "kind": "angle", "joints": ["Hip", "Knee", "Ankle"], "limb": "both" },
         "standingAbove": 160, "bottomBelow": 110 },
"checks": [ { "id": "depth", "when": "bottom", "...": "..." } ]
```

Field rules:
- `kind`: `angle` (3 joints, angle at the middle one), `vsVertical` / `vsHorizontal` (2 joints, segment angle against the Y axis or the horizontal plane).
- `joints`: side-less names (`Hip`, `Knee`, …). `limb` resolves them: `left`, `right`, `both` (both checked, worst wins), `front`/`back` (front leg = the more bent knee; standing/raised for Tree uses `standing`/`raised`).
- `when`: `always`, `hold` (only while holding), `bottom` (only at the bottom of a rep).
- `target` and `margin` are in degrees. `level` multiplies `margin` (and widens `target` by the same factor around its centre).
- `tipLow` is used when value < target min, `tipHigh` when value > target max.
- Teach Mode outputs exactly this format (plus an optional `"generated": { "from": "<clip>", "date": "…" }`).

## 7. Clip file (recordings) – unchanged from recorder v1

Written by `recorder/record_clip.py`. Raw MediaPipe 33 landmarks; a C# adapter converts them to `PoseFrame`.

```json
{ "version": 1, "source": "mediapipe-pose-landmarker-full",
  "coords": "mediapipe_world_m_x_right_y_down_z_away",
  "pose": "squat", "label": "too_shallow", "side": "none", "view": "side",
  "fps": 30, "duration": 20.0, "joints": ["nose", "...33 names"],
  "frames": [ { "t": 0.033, "ok": true, "world": [[x,y,z], "...33"], "vis": [0.98, "...33"] } ] }
```

Clips are personal body data and stay out of git (`recorder/clips/` is ignored). Share test clips privately, or
commit only anonymised ones under `unity/Assets/FormCoach/Clips/` after both agree.

## 8. Sensor Bridge wire format

- TCP, app listens on **7777**. Emulator: `adb -s emulator-5554 forward tcp:7777 tcp:7777`.
- Newline-delimited JSON, **one clip frame per line** plus `"ts"` (sender clock, seconds):
  `{"ts":12.345,"t":3.21,"ok":true,"world":[[x,y,z],...33],"vis":[...33]}`
- The app replies `ack <ts>` per frame (latency measurement). The sender may ignore it.
- Verified on 25 Dec: 30 Hz, about 1 KB/frame, median round-trip 2.6 ms through the emulator.

## 9. Ownership (to avoid merge conflicts)

| Path | Owner |
|---|---|
| `recorder/` (record, Teach Mode, bridge streamer) | Engine side |
| `unity/Assets/FormCoach/Core/Engine/` | Engine side |
| `unity/Assets/FormCoach/Core/Sources/` (clip, simulator, bridge adapters – pure C#) | Engine side |
| `unity/Assets/FormCoach/Exercises/*.json` | Engine side |
| `engine-tests/` (.NET test project linking `Core/**/*.cs`) | Engine side |
| `unity/Assets/FormCoach/App/`, all scenes, prefabs, materials, `ProjectSettings/`, `Packages/` | App side |
| `tools/` build/deploy scripts, PICO builds | App side |
| `unity/Assets/FormCoach/Core/Contracts/`, `docs/CONTRACT.md` | **Both** (PR + both approve) |

Unity scenes and prefabs are YAML files that merge badly, so only the app side edits them.

## 10. Workflow

- `main` always builds. Work on branches: `engine/<topic>` and `app/<topic>`. Merge by PR; the other person skims it.
- Engine side, without Unity: install the .NET 8 SDK and create `engine-tests/` (NUnit or xUnit, `netstandard2.1`-compatible code, C# 9 max, no `record`/`init`). Link `../unity/Assets/FormCoach/Core/**/*.cs`. Run `dotnet test`.
- Until the real engine lands, the app side uses a **stub engine** that returns fixed `FrameResult`s, so the UI can be built in parallel.
- Daily update (3 lines):
  ```
  Done:    …
  Next:    …
  Blocked: …
  ```

## 11. Open questions to settle before locking

1. Hold times (0.3 s color, 1 s tip): OK?
2. Is `priority` from the rule file enough to pick the single tip, or should it be weighted by how far out of range the value is? (Proposal: priority × normalised error.)
3. Score formula: proposal = mean over checks of (1 for Good, 0.5 for Warn, 0 for Bad) × 100, for the rep/hold.
4. Should `FrameResult.reference` also be provided **before** calibration, using average adult proportions? (Proposal: yes, flagged by `Calibration.done = false`.)
