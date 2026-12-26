$env:PICO_HOME = "D:\SpaceProgram\pico-home"; $env:PICO_CLI_NO_TELEMETRY = "1"
$cli = "D:\SpaceProgram\tools\node_modules\.bin\pico-cli.cmd"
$adb = "D:\SpaceProgram\pico-home\6.3\emulator\system-images\platform-tools\adb.exe"
$py = "D:\SpaceProgram\recorder\.venv\Scripts\python.exe"
$client = "D:\SpaceProgram\pico-home\6.3\emulator\skills\emulator-test-server-client\client.py"
$out = "D:\SpaceProgram\evidence\handtest5.txt"
function Top { $t = ((& $adb -s emulator-5554 shell "dumpsys activity activities | grep -E 'topResumedActivity'" 2>&1 | Select-Object -First 1) -join ''); if ($t -match 'formcoach') { 'APP' } elseif ($t -match 'systemui') { 'SYSTEM_UI' } else { $t.Trim() } }
$o = @()
$o += "mode: " + (((cmd /c "`"$py`" `"$client`" mode eye_hand 2>&1") -join ' ') -replace '^(.{80}).*', '$1')
Start-Sleep 4
$o += "top after mode switch: " + (Top)
cmd /c "`"$cli`" app launch com.formcoach.app -d emulator-5554 > NUL 2>&1"
Start-Sleep 6
$o += "top after relaunch: " + (Top)
& $adb -s emulator-5554 logcat -c 2>&1 | Out-Null
$o += "inject: " + (((cmd /c "`"$py`" `"$client`" --timeout 15 call @$PSScriptRoot\open-right.json 2>&1") -join ' ') -replace '^.*"state":"(\w+)".*$', 'state=$1')
foreach ($s in 1, 2, 2, 3) { Start-Sleep $s; $o += "  top +$($s)s: " + (Top) }
$log = & $adb -s emulator-5554 logcat -d 2>&1
$o += "--- HandProbe ---"
$o += $log | Select-String -Pattern '\[HandProbe\]' | Select-Object -Last 12 | ForEach-Object { $l = $_.Line; $l.Substring($l.IndexOf('[HandProbe]')) }
$o += "--- system UI triggers ---"
$o += $log | Select-String -Pattern 'HomeGesture|home.*gesture|palm|SystemGesture|launcher.*show|showLaunchpad' -CaseSensitive:$false | Select-Object -First 6 | ForEach-Object { $_.Line.Substring(0, [math]::Min(200, $_.Line.Length)) }
$o | Set-Content $out

