# Dev helper: tap a point in the emulator viewport with the controller ray (default: dialog Cancel button).
param([double]$X = 0.517, [double]$Y = 0.70)
$env:PICO_HOME = "D:\SpaceProgram\pico-home"; $env:PICO_CLI_NO_TELEMETRY = "1"
$cli = "D:\SpaceProgram\tools\node_modules\.bin\pico-cli.cmd"
$adb = "D:\SpaceProgram\pico-home\6.3\emulator\system-images\platform-tools\adb.exe"
$py = "D:\SpaceProgram\recorder\.venv\Scripts\python.exe"
$client = "D:\SpaceProgram\pico-home\6.3\emulator\skills\emulator-test-server-client\client.py"
function Top { $t = ((& $adb -s emulator-5554 shell "dumpsys activity activities | grep -E 'topResumedActivity'" 2>&1 | Select-Object -First 1) -join ''); if ($t -match 'formcoach') { 'APP' } elseif ($t -match 'systemui') { 'SYSTEM_UI' } else { 'OTHER' } }
$o = @("top before: " + (Top))
$o += "mode: " + (((cmd /c "`"$py`" `"$client`" mode controller_right 2>&1") -join ' ') -replace '^.*"accepted":(\w+).*$', 'accepted=$1')
Start-Sleep 3
$o += "tap: " + (((cmd /c "`"$cli`" emulator input tap --source controller --hand right --x $X --y $Y --hold-ms 300 2>&1") -join ' ').Substring(0, 60))
Start-Sleep 3
$o += "top after: " + (Top)
& $adb -s emulator-5554 shell screencap -p /sdcard/s.png 2>&1 | Out-Null
& $adb -s emulator-5554 pull /sdcard/s.png D:\SpaceProgram\evidence\after-tap.png 2>&1 | Out-Null
$o | Set-Content D:\SpaceProgram\evidence\tap-cancel.txt
