$env:PICO_HOME = "D:\SpaceProgram\pico-home"; $env:PICO_CLI_NO_TELEMETRY = "1"
$cli = "D:\SpaceProgram\tools\node_modules\.bin\pico-cli.cmd"
$adb = "D:\SpaceProgram\pico-home\6.3\emulator\system-images\platform-tools\adb.exe"
$out = "D:\SpaceProgram\evidence\handtest2.txt"
function Top { ((& $adb -s emulator-5554 shell "dumpsys activity activities | grep -E 'topResumedActivity'" 2>&1 | Select-Object -First 1) -join '').Trim() }
$o = @()
$o += "top before: " + (Top)
$o += "close overlay: " + ((cmd /c "`"$cli`" emulator input tap --source eye_hand --x 0.512 --y 0.805 --hold-ms 300 2>&1") -join ' ')
Start-Sleep 3
$o += "top after close: " + (Top)
& $adb -s emulator-5554 logcat -c 2>&1 | Out-Null
Start-Sleep 4
foreach ($p in @(@(0.45, 0.55), @(0.55, 0.55), @(0.5, 0.5))) {
    $o += "tap: " + ((cmd /c "`"$cli`" emulator input tap --source eye_hand --x $($p[0]) --y $($p[1]) --hold-ms 1200 2>&1") -join ' ').Substring(0, 60)
    Start-Sleep 2
}
Start-Sleep 3
$o += "top end: " + (Top)
$log = & $adb -s emulator-5554 logcat -d 2>&1
$o += "--- HandProbe ---"
$o += $log | Select-String -Pattern '\[HandProbe\]' | Select-Object -Last 16 | ForEach-Object { $l = $_.Line; $l.Substring($l.IndexOf('[HandProbe]')) }
& $adb -s emulator-5554 shell screencap -p /sdcard/s.png 2>&1 | Out-Null
& $adb -s emulator-5554 pull /sdcard/s.png D:\SpaceProgram\evidence\hand-screen2.png 2>&1 | Out-Null
$o | Set-Content $out
