# Manual hand test: starts the emulator (if needed), installs + launches FormCoach in hand mode,
# closes the PICO overlay, and opens a live log window showing what the app receives.
# Usage: powershell -ExecutionPolicy Bypass -File tools\try-hands.ps1 [-NoInstall]
param([switch]$NoInstall)
$env:PICO_HOME = "D:\SpaceProgram\pico-home"; $env:PICO_CLI_NO_TELEMETRY = "1"
$env:JAVA_HOME = "C:\Program Files\Microsoft\jdk-17.0.20.101-hotspot"
$cli = "D:\SpaceProgram\tools\node_modules\.bin\pico-cli.cmd"
$adb = "D:\SpaceProgram\pico-home\6.3\emulator\system-images\platform-tools\adb.exe"
$py = "D:\SpaceProgram\recorder\.venv\Scripts\python.exe"
$client = "D:\SpaceProgram\pico-home\6.3\emulator\skills\emulator-test-server-client\client.py"
$apk = Join-Path $PSScriptRoot "..\unity\Builds\FormCoach.apk"
function Top { $t = ((& $adb -s emulator-5554 shell "dumpsys activity activities | grep -E 'topResumedActivity'" 2>&1 | Select-Object -First 1) -join ''); if ($t -match 'formcoach') { 'APP' } elseif ($t -match 'systemui') { 'SYSTEM_UI' } else { 'OTHER' } }

if (-not (Get-Process qemu-system-x86_64 -ErrorAction SilentlyContinue)) {
    Write-Host "Starting emulator (1-2 min)..." -ForegroundColor Cyan
    Start-Process cmd -ArgumentList "/c `"$cli`" emulator start --avd Pico_Emulator_6_3" -WindowStyle Minimized
}
Write-Host "Waiting for boot..." -ForegroundColor Cyan
for ($i = 0; $i -lt 40; $i++) { $b = ((& $adb -s emulator-5554 shell getprop sys.boot_completed 2>&1) -join '').Trim(); if ($b -eq '1') { break }; Start-Sleep 5 }
if ($b -ne '1') { Write-Host "Emulator did not boot. Check the emulator window." -ForegroundColor Red; exit 1 }

if (-not $NoInstall) {
    Write-Host "Installing APK..." -ForegroundColor Cyan
    cmd /c "`"$cli`" app install `"$apk`" -r -g -d emulator-5554" | Select-Object -Last 1
}
# Launch FIRST: launching the app resets the emulator to controller mode.
Write-Host "Launching FormCoach..." -ForegroundColor Cyan
cmd /c "`"$cli`" app launch com.formcoach.app -d emulator-5554 > NUL 2>&1"
Start-Sleep 6
Write-Host "Switching emulator to hand mode..." -ForegroundColor Cyan
cmd /c "`"$py`" `"$client`" mode eye_hand > NUL 2>&1"
Start-Sleep 4
# The mode switch can open the PICO home overlay. Pressing Back automatically is unsafe
# (if the app is already in front it opens "Back to Home - leave app?"), so ask the user instead.
if ((Top) -ne 'APP') { Write-Host "A PICO overlay is covering the app: click the X (or Cancel) in the emulator." -ForegroundColor Yellow }
Write-Host ("FormCoach in front: " + ((Top) -eq 'APP')) -ForegroundColor Green

# Live log window: only the lines that matter for the hand test.
$watch = "& '$adb' -s emulator-5554 logcat -c; Write-Host 'Live hand log (Ctrl+C to stop)' -ForegroundColor Cyan; " +
         "& '$adb' -s emulator-5554 logcat -v time -s Unity | Select-String -Pattern '\[HandProbe\]' | ForEach-Object { " +
         "`$l = `$_.Line; `$m = `$l.Substring(`$l.IndexOf('[HandProbe]')); " +
         "if (`$m -match 'PINCH_START|POKE_START') { Write-Host `$m -ForegroundColor Yellow } elseif (`$m -match 'PINCH_END') { Write-Host `$m -ForegroundColor DarkYellow } else { Write-Host `$m } }"
Start-Process powershell -ArgumentList "-NoExit", "-Command", $watch

# Open the emulator's Experimental panel, where the webcam (MediaPipe) Hand Tracking switch lives.
$req = Join-Path $env:TEMP "fc_open_pane.json"
'{"op":"open_pane","pane":"experimental"}' | Set-Content $req
cmd /c "`"$py`" `"$client`" call @$req > NUL 2>&1"

Write-Host ""
Write-Host "Ready. In the app: grey cube = idle, YELLOW = pinch, GREEN = fingertip inside the cube." -ForegroundColor Green
Write-Host "Webcam hands: in the emulator's Experimental panel, turn ON 'Hand Tracking', then hold your hand up to the webcam." -ForegroundColor Green
Write-Host "Synthetic pinch (no webcam):  powershell -ExecutionPolicy Bypass -File tools\handtest-native.ps1 -SkipDeploy"
