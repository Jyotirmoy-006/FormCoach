$env:PICO_HOME = "D:\SpaceProgram\pico-home"; $env:PICO_CLI_NO_TELEMETRY = "1"
$cli = "D:\SpaceProgram\tools\node_modules\.bin\pico-cli.cmd"
$adb = "D:\SpaceProgram\pico-home\6.3\emulator\system-images\platform-tools\adb.exe"
$py = "D:\SpaceProgram\recorder\.venv\Scripts\python.exe"
$client = "D:\SpaceProgram\pico-home\6.3\emulator\skills\emulator-test-server-client\client.py"
$out = "D:\SpaceProgram\evidence\handtest3.txt"
function Top { ((& $adb -s emulator-5554 shell "dumpsys activity activities | grep -E 'topResumedActivity'" 2>&1 | Select-Object -First 1) -join '').Trim() }
$o = @()
$o += "relaunch: " + ((cmd /c "`"$cli`" app launch com.formcoach.app -d emulator-5554 2>&1") -join ' ').Substring(0, 50)
Start-Sleep 6
$o += "top: " + (Top)
$o += "mode: " + ((cmd /c "`"$py`" `"$client`" mode eye_hand 2>&1") -join ' ' | ForEach-Object { $_.Substring(0, [math]::Min(120, $_.Length)) })
Start-Sleep 2
& $adb -s emulator-5554 logcat -c 2>&1 | Out-Null
$o += "inject: " + ((cmd /c "`"$py`" `"$client`" --timeout 15 call @$PSScriptRoot\pinch-seq.json 2>&1") -join ' ' | ForEach-Object { $_.Substring(0, [math]::Min(300, $_.Length)) })
Start-Sleep 7
$o += "top after: " + (Top)
$log = & $adb -s emulator-5554 logcat -d 2>&1
$o += "--- HandProbe ---"
$o += $log | Select-String -Pattern '\[HandProbe\]' | Select-Object -Last 14 | ForEach-Object { $l = $_.Line; $l.Substring($l.IndexOf('[HandProbe]')) }
& $adb -s emulator-5554 shell screencap -p /sdcard/s.png 2>&1 | Out-Null
& $adb -s emulator-5554 pull /sdcard/s.png D:\SpaceProgram\evidence\hand-screen3.png 2>&1 | Out-Null
$o | Set-Content $out
