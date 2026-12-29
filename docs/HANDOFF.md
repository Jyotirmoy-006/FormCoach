# FormCoach – agent handoff (read this first)

Last updated: 26 Dec 2026. Hackathon: *Build with AI – PICO Space Program* (Unity track).
Deadline: 1 Feb 2027 12:00 PT. Target submit: 31 Jan. Feature freeze: 25 Jan.

## 1. What the app is
Spatial form coach for squats, Warrior II, Tree Pose on PICO (XR mode, hands-only).
Body joints (PoseFrame, 17 joints) → pure C# pose engine → Unity shows a mirror figure + side view,
joint colours, one tip at a time, angle arcs, score/reps. Inputs: Simulator (auto demo), Recorded Clip,
Live via Sensor Bridge (PC MediaPipe → TCP 7777). Only joint data, never video.

## 2. Team / ownership
- **Track A (teammate, GitHub `alwaysalearner1234`)**: `unity/Assets/FormCoach/PoseEngine/`, `engine-tests/`, `recorder/`, rule JSONs, `workbench/`.
- **Track B (repo owner `Jyotirmoy-006`)**: `unity/Assets/FormCoach/App/`, scenes, ProjectSettings, Packages, `tools/`, PICO builds, video.
- Shared (ask first): `docs/CONTRACT.md`, engine public types, rule JSON schema.
- **Every PR: request review from `alwaysalearner1234`.** Branches `app/<topic>`, never push to `main`.

## 3. Machine paths (Windows, PowerShell 5.1)
| Thing | Path |
|---|---|
| Repo | `D:\SpaceProgram\FormCoach` |
| Unity 6000.6.12f1 | `D:\SpaceProgram\unity-editors\6000.6.12f1\Editor\Unity.exe` |
| pico-cli 1.0.1 | `D:\SpaceProgram\tools\node_modules\.bin\pico-cli.cmd` (set `PICO_HOME=D:\SpaceProgram\pico-home`) |
| Emulator adb (use this one only) | `D:\SpaceProgram\pico-home\6.3\emulator\system-images\platform-tools\adb.exe` |
| Emulator test server client | `D:\SpaceProgram\pico-home\6.3\emulator\skills\emulator-test-server-client\client.py` |
| Python venv (MediaPipe 1.5) | `D:\SpaceProgram\recorder\.venv\Scripts\python.exe` |
| .NET 8 SDK | `D:\SpaceProgram\tools\dotnet\dotnet.exe` |
| GitHub CLI (logged in) | `D:\SpaceProgram\tools\gh\bin\gh.exe` |
| Logs / screenshots (never commit) | `D:\SpaceProgram\evidence\` |

## 4. Everyday commands
```powershell
# Build APK -> unity\Builds\FormCoach.apk ; result in D:\SpaceProgram\evidence\<Tag>-result.txt
powershell -ExecutionPolicy Bypass -File tools\build.ps1 -Tag b1
# Start emulator (~6 GB RAM, close other apps)
D:\SpaceProgram\tools\node_modules\.bin\pico-cli.cmd emulator start --avd Pico_Emulator_6_3
# Install + launch + timed screenshots (evidence\arc0..2.png, evidence\run-shots.txt)
powershell -ExecutionPolicy Bypass -File tools\dev\run-shots.ps1 -At 14,24,37
# Install + 25 s log/FPS check (evidence\demo-check.txt)
powershell -ExecutionPolicy Bypass -File tools\dev\demo-check.ps1
# Engine tests (must stay green)
D:\SpaceProgram\tools\dotnet\dotnet.exe test engine-tests\FormCoach.PoseEngine.Tests
cd recorder; D:\SpaceProgram\recorder\.venv\Scripts\python.exe test_contract.py
# Stop emulator
D:\SpaceProgram\tools\node_modules\.bin\pico-cli.cmd emulator stop
```
Logcat tags: `[FormCoach]` (demo, 1 line/s), `[HandProbe]`, `[BridgeProbe]`, `[CameraProbe]`.

## 5. Hard-won gotchas (do not relearn)
1. **Engine code must compile as C# 9 / netstandard2.1**: no `namespace X;`, no `required`, no System.Text.Json (use Newtonsoft). `IsExternalInit.cs` makes `init` work. `engine-tests` enforces this.
2. Unity only compiles code inside `Assets/`.
3. Build script sets **hand tracking HandsOnly** – without it PICO blocks launch ("ControllerOnly").
4. APK is **ARM64 only** (PICO SDK forces it); x86_64 emulator runs it via libhoudini.
5. Use the **emulator's adb**; Android Studio's adb conflicts. If pico-cli install hangs, use `adb install -r -g`.
6. **Launching the app resets the emulator to controller mode.** Switch hands *after* launch: `python client.py mode eye_hand`.
7. Switching to eye_hand may open the PICO home overlay over the app. **Do not auto-press Back** if the app is already in front (opens "Back to Home – leave app?"). In hand mode the mouse can't click the 3D view; switch to `controller_right` and use `tools\dev\tap-cancel.ps1`.
8. Webcam hand tracking: emulator **Setting window → Labs → Hand Tracking** (separate window "PicoExtendedWindow"). Synthetic hands: `tools\handtest-native.ps1 -Seq pinch-right.json`. Native pinch = `HandAimStatus.AimIndexPinching` (works).
9. Sensor Bridge: Track A's PC script is the **server**; Unity must connect to it. Emulator: `adb -s emulator-5554 reverse tcp:7777 tcp:7777`, app connects to `127.0.0.1:7777`. Verified 30 Hz, ~2.6 ms RTT.
10. Coordinates on the wire/clips: hip-centred metres, **+Y up, +Z toward camera**. `PoseFigure` converts (mirror flips X, Z→-Z).
11. Harmless log noise: `OpenXR ... XR_ERROR_FUNCTION_UNSUPPORTED` (TriangleMeshFB), `AssetPackManager ClassNotFound`.
12. Unity batch build sometimes logs success but the shell drops output – always read the `evidence\*-result.txt` file.
13. Privacy: never screenshot the whole desktop; use `tools\dev\capture-emulator.ps1` (emulator windows only). Repo is public: no clips/keys/evidence.
14. Judges' instructions must say: after switching to hand mode, close the PICO overlay (×), then return to FormCoach.

## 6. Code map (Track B)
- `unity/Assets/FormCoach/App/FormCoachDemo.cs` – auto-start (RuntimeInitializeOnLoad), scripted Simulator programme, wires engine → figures/arcs/panel.
- `PoseFigure.cs` – 17 spheres + bones, status colours, mirror option, `JointLocal()`.
- `ArcOverlay.cs` – angle arc (target, margin bands, gap, needle, label); halo when arc is edge-on.
- `InfoPanel.cs` – world-space TextMesh panel.
- `RuleLibrary.cs` + `Editor/RuleLibraryBuilder.cs` – packs `PoseEngine/Rules/*.json` into `Resources/FormCoachRuleLibrary.asset` (also called from `Assets/Editor/BuildApk.cs`).
- `Assets/Scripts/Diagnostics/*` – Phase 1 probes (camera probe off unless flag file; hand probe draws a test cube – remove later).
- Engine API: `new PoseEngine().Evaluate(frame, rule)` → `PoseEvaluation { JointStatuses, Evaluations, ActiveTip, Score, RepCount, SquatPhase, DetectedSide, WorstMoment }`. Inputs: `SimulatorPoseInputSource`, `RecordedClipPoseInputSource`, `MediaPipeMapper.ToPoseFrame`.

## 7. Status
Done: toolchain, emulator, hands-only launch, pinch detection, Sensor Bridge probe, engine ported to Unity (PR #4), first screen (PR #5), angle arcs (branch `app/week1`, pushed, no PR yet). 60 FPS, no crashes.

Waiting on Track A: GhostPose + Events in `PoseEvaluation`; squat depth judged only at Bottom (knee red while standing now); real clips via `recorder/record_clip.py` (NOT `clip_recorder.py`, synthetic); Teach Mode on real clips.

Owner to-dos: PICO developer account, join PICO Discord, register app.picospaceprogram.com, pick license (MIT suggested), recorder self-test. Eligibility: both members in India → no cash prizes unless an eligible Representative joins.

## 8. Next tasks (Track B, in order)
1. Spoken tips (Android TextToSpeech via AndroidJavaObject, offline, speak on tip change only, cooldown ~3 s, plus "good" sound on fix).
2. Hand-pointer menu: ray from `HandAimState.aimRayPose`, pinch to select; pick pose (Squat/Warrior II/Tree) and mode (Demo/Simulator/Recorded Clip). Keep auto-demo as default/fallback.
3. Recorded Clip mode (`RecordedClipPoseInputSource`, clips under `Assets/FormCoach/Clips/`, load via TextAsset).
4. Remove probe test cube / probes from release build.
5. Week 1 PR `app/week1` → `main`, review `alwaysalearner1234`. Check-in 1 Jan.
Later: Personal Ghost (needs GhostPose), worst-moment 3D replay, calibration screen, Sensor Bridge client, passthrough room, tutorial, video (≤3 min, real footage; AI intro only as labelled concept).
Docs: `docs/CONTRACT.md`, `docs/FormCoach_Plan.pdf`, `docs/FormCoach_Innovation_Analysis.pdf`, `docs/FormCoach_Market_Research.pdf`.

## 9. Working rules for the agent
- Verify, don't assume: build, deploy, read logs, look at a screenshot before saying "done".
- Small focused changes; follow existing style; no refactors unless asked.
- Run commands from script files and write results to `D:\SpaceProgram\evidence\` (long inline PowerShell output is often dropped).
- Ask before deleting, force-pushing, or changing shared files.
