# Hand input test: deploy app, inject synthetic hands through the emulator Test Server, read [HandProbe] log.
# Usage: powershell -ExecutionPolicy Bypass -File tools\handtest-native.ps1 [-Seq open-right.json] [-SkipDeploy]
param([string]$Seq = "pinch-right.json", [switch]$SkipDeploy, [string]$Out = "D:\SpaceProgram\evidence\handtest-native.txt")
$env:PICO_HOME = "D:\SpaceProgram\pico-home"; $env:PICO_CLI_NO_TELEMETRY = "1"
$cli = "D:\SpaceProgram\tools\node_modules\.bin\pico-cli.cmd"
$adb = "D:\SpaceProgram\pico-home\6.3\emulator\system-images\platform-tools\adb.exe"
$py = "D:\SpaceProgram\recorder\.venv\Scripts\python.exe"
$client = "D:\SpaceProgram\pico-home\6.3\emulator\skills\emulator-test-server-client\client.py"
function Top { $t = ((& $adb -s emulator-5554 shell "dumpsys activity activities | grep -E 'topResumedActivity'" 2>&1 | Select-Object -First 1) -join ''); if ($t -match 'formcoach') { 'APP' } elseif ($t -match 'systemui') { 'SYSTEM_UI' } else { $t.Trim() } }
$o = @()
for ($i = 0; $i -lt 30; $i++) { $b = ((& $adb -s emulator-5554 shell getprop sys.boot_completed 2>&1) -join '').Trim(); if ($b -eq '1') { break }; Start-Sleep 10 }
$o += "boot=$b"
if (-not $SkipDeploy) {
    $o += "install: " + (((cmd /c "`"$cli`" app install `"$PSScriptRoot\..\unity\Builds\FormCoach.apk`" -r -g -d emulator-5554 2>&1") -join ' ') -replace '^.*(Success|Failure.*)$', '$1')
}
$o += "mode: " + (((cmd /c "`"$py`" `"$client`" mode eye_hand 2>&1") -join ' ') -replace '^.*"accepted":(\w+).*$', 'accepted=$1')
Start-Sleep 4
cmd /c "`"$cli`" app launch com.formcoach.app -d emulator-5554 > NUL 2>&1"
Start-Sleep 8
# Switching to eye_hand opens the PICO system home overlay on top of the app; Back closes it.
if ((Top) -ne 'APP') { & $adb -s emulator-5554 shell input keyevent KEYCODE_BACK 2>&1 | Out-Null; Start-Sleep 2 }
$o += "top before: " + (Top)
& $adb -s emulator-5554 logcat -c 2>&1 | Out-Null
Start-Sleep 3
$o += "inject $Seq : " + (((cmd /c "`"$py`" `"$client`" --timeout 15 call @$PSScriptRoot\$Seq 2>&1") -join ' ') -replace '^.*"state":"(\w+)".*$', 'state=$1')
foreach ($s in 1, 1, 1, 2, 2) { Start-Sleep $s; $o += "  top: " + (Top) }
Start-Sleep 2
$log = & $adb -s emulator-5554 logcat -d 2>&1
$o += "--- HandProbe ---"
$o += $log | Select-String -Pattern '\[HandProbe\]' | Select-Object -Last 10 | ForEach-Object { $l = $_.Line; $l.Substring($l.IndexOf('[HandProbe]')) }
& $adb -s emulator-5554 shell screencap -p /sdcard/s.png 2>&1 | Out-Null
& $adb -s emulator-5554 pull /sdcard/s.png D:\SpaceProgram\evidence\handtest-native.png 2>&1 | Out-Null
$o | Set-Content $Out
