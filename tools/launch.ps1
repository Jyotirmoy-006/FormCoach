param([string]$Package = "com.formcoach.app", [int]$WaitSec = 60)
$adb = "D:\SpaceProgram\pico-home\6.3\emulator\system-images\platform-tools\adb.exe"
$out = "D:\SpaceProgram\evidence\launch.txt"
& $adb -s emulator-5554 logcat -c 2>&1 | Out-Null
$o = @()
$o += "start: " + ((& $adb -s emulator-5554 shell am start -W -n "$Package/com.unity3d.player.UnityPlayerActivity" 2>&1) -join ' | ')
Start-Sleep $WaitSec
$o += "pid after ${WaitSec}s: " + ((& $adb -s emulator-5554 shell pidof $Package 2>&1) -join '')
$o += "resumed: " + ((& $adb -s emulator-5554 shell "dumpsys activity activities | grep -E 'topResumedActivity'" 2>&1 | Select-Object -First 1) -join '')
$log = & $adb -s emulator-5554 logcat -d 2>&1
$o += "fatal lines: " + @($log | Select-String -Pattern 'FATAL EXCEPTION|Fatal signal|ANR in').Count
$o += ($log | Select-String -Pattern 'FATAL EXCEPTION|Fatal signal|ANR in|Process .*formcoach.* died' | Select-Object -First 5 | ForEach-Object { $_.Line })
$o += "--- Unity log ---"
$o += ($log | Select-String -Pattern ' Unity |PxrUnity|AndroidRuntime' | Select-Object -First 40 | ForEach-Object { $_.Line.Substring(0, [math]::Min(220, $_.Line.Length)) })
$o += "--- FPS ---"
$o += ($log | Select-String -Pattern 'PxrMetric: FPS.*formcoach' | Select-Object -Last 3 | ForEach-Object { $_.Line.Substring(0, [math]::Min(220, $_.Line.Length)) })
& $adb -s emulator-5554 shell screencap -p /sdcard/s.png 2>&1 | Out-Null
& $adb -s emulator-5554 pull /sdcard/s.png D:\SpaceProgram\evidence\first-run.png 2>&1 | Out-Null
$o | Set-Content $out
