<<<<<<< HEAD
<div align="center">
<img width="1200" height="475" alt="GHBanner" src="https://ai.google.dev/static/site-assets/images/share-ais-513315318.png" />
</div>

# Run and deploy your AI Studio app

This contains everything you need to run your app locally.

View your app in AI Studio: https://ai.studio/apps/2c5a646b-0536-4ba6-bdc8-67952d8e0840

## Run Locally

**Prerequisites:**  Node.js


1. Install dependencies:
   `npm install`
2. Set the `GEMINI_API_KEY` in [.env.local](.env.local) to your Gemini API key
3. Run the app:
   `npm run dev`
=======
# FormCoach

A spatial form coach for workouts and yoga on PICO. Your tracked body is compared joint by joint
with a life-size reference, with colored joints, angle arcs and spoken tips at the joint that needs fixing.

Built for the **Build with AI – PICO Space Program** hackathon (Unity track), developed with AI coding agents and the PICO CLI.

> Status: early development (Phase 1 feasibility done, Phase 2 pose engine next). Not medical advice.

## Repository layout

| Folder | Contents |
|---|---|
| `unity/` | Unity 6000.6.12f1 project (PICO XR mode, PICO Unity SDK 6.3.x) |
| `recorder/` | Python tools: clip recorder (MediaPipe Pose), Sensor Bridge test |
| `tools/` | PowerShell scripts: build APK, deploy to emulator, feasibility tests |
| `docs/` | Project plan, market research, innovation analysis |

## How it works

1. **Input** – Recorded Clip, Simulator, or Live (a PC/phone runs MediaPipe Pose and streams joints to the headset over the Sensor Bridge, TCP port 7777). Later: PICO Motion Trackers.
2. **Pose engine** (pure C#) – joint angles, JSON rule files per exercise, per-joint status, one tip at a time, rep counting.
3. **Spatial view** – spatial mirror, personal ghost, angle arcs, voice tips, worst-moment replay.

Only joint positions are processed and stored, never images or video.

## Setup (Windows)

Requirements: Unity 6000.6.12f1 with Android Build Support, [pico-cli](https://www.npmjs.com/package/@picoxr/pico-cli) (Node 20+), PICO Emulator 6.3.x, Python 3.11.

```powershell
# Recorder / Sensor Bridge environment + pose model
powershell -ExecutionPolicy Bypass -File tools\setup-recorder.ps1

# Build the APK (unity\Builds\FormCoach.apk)
powershell -ExecutionPolicy Bypass -File tools\build.ps1 -Tag build

# Install, launch and run a 60 s health check in the running emulator
powershell -ExecutionPolicy Bypass -File tools\deploy.ps1
```

The scripts contain machine-specific paths (Unity editor, emulator, pico-cli) at the top; adjust them for your machine.

### Sensor Bridge test
```powershell
adb -s emulator-5554 forward tcp:7777 tcp:7777
recorder\.venv\Scripts\python.exe recorder\bridge_test.py --seconds 10
```

## Notes
- The PICO SDK forces ARM64; the x86_64 emulator runs it through translation.
- The build sets hand tracking to *HandsOnly*; otherwise PICO OS blocks launch as "controller only".
- Third-party: Google MediaPipe (Apache-2.0), PICO Unity SDK (per its license), Unity packages (Unity Companion License).

## License
TBD.
>>>>>>> eeb9d12e6ee24615de50a83b8881a8c27147fcfa
