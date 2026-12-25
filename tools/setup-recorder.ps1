# Creates the Python environment for the recorder / Sensor Bridge and downloads the pose model.
# Usage: powershell -ExecutionPolicy Bypass -File tools\setup-recorder.ps1
$rec = Join-Path $PSScriptRoot "..\recorder"
$venv = Join-Path $rec ".venv"
if (-not (Test-Path $venv)) { python -m venv $venv }
& "$venv\Scripts\python.exe" -m pip install --upgrade pip --quiet
& "$venv\Scripts\python.exe" -m pip install -r (Join-Path $rec "requirements.txt") --quiet

$models = Join-Path $rec "models"
New-Item -ItemType Directory -Force $models | Out-Null
$model = Join-Path $models "pose_landmarker_full.task"
if (-not (Test-Path $model)) {
    # Google MediaPipe Pose Landmarker (full), Apache-2.0
    Invoke-WebRequest "https://storage.googleapis.com/mediapipe-models/pose_landmarker/pose_landmarker_full/float16/latest/pose_landmarker_full.task" -OutFile $model
}
& "$venv\Scripts\python.exe" (Join-Path $rec "record_clip.py") --help | Select-Object -First 3
"Recorder ready: $venv"
