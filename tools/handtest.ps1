$env:PICO_HOME = "D:\SpaceProgram\pico-home"; $env:PICO_CLI_NO_TELEMETRY = "1"
$cli = "D:\SpaceProgram\tools\node_modules\.bin\pico-cli.cmd"
$adb = "D:\SpaceProgram\pico-home\6.3\emulator\system-images\platform-tools\adb.exe"
$out = "D:\SpaceProgram\evidence\handtest.txt"
$o = @()
$o += "status before: " + ((cmd /c "`"$cli`" emulator input status 2>&1") -join ' | ')
$o += "mode: " + ((cmd /c "`"$cli`" emulator input mode eye_hand 2>&1") -join ' | ')
& $adb -s emulator-5554 logcat -c 2>&1 | Out-Null
Start-Sleep 4
$o += "tap1: " + ((cmd /c "`"$cli`" emulator input tap --source eye_hand --x 0.5 --y 0.5 --hold-ms 800 2>&1") -join ' | ')
Start-Sleep 2
$o += "tap2: " + ((cmd /c "`"$cli`" emulator input tap --source eye_hand --x 0.55 --y 0.6 --hold-ms 800 2>&1") -join ' | ')
Start-Sleep 4
$o += "status after: " + ((cmd /c "`"$cli`" emulator input status 2>&1") -join ' | ')
$log = & $adb -s emulator-5554 logcat -d 2>&1
$o += "--- HandProbe ---"
$o += $log | Select-String -Pattern '\[HandProbe\]' | Select-Object -Last 14 | ForEach-Object { $l = $_.Line; $l.Substring($l.IndexOf('[HandProbe]')) }
$o += "pid: " + ((& $adb -s emulator-5554 shell pidof com.formcoach.app 2>&1) -join '')
$o += "resumed: " + ((& $adb -s emulator-5554 shell "dumpsys activity activities | grep -E 'topResumedActivity'" 2>&1 | Select-Object -First 1) -join '')
$o | Set-Content $out
