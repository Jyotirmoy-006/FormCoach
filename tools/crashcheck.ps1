param([string]$Package = "com.formcoach.app", [int]$WaitSec = 60)
$adb = "D:\SpaceProgram\pico-home\6.3\emulator\system-images\platform-tools\adb.exe"
$out = "D:\SpaceProgram\evidence\crashcheck.txt"
Start-Sleep $WaitSec
$o = @()
$o += "pid: " + ((& $adb -s emulator-5554 shell pidof $Package 2>&1) -join '')
$o += "resumed: " + ((& $adb -s emulator-5554 shell "dumpsys activity activities | grep -E 'topResumedActivity'" 2>&1 | Select-Object -First 1) -join '')
$log = & $adb -s emulator-5554 logcat -d 2>&1
$o += "fatal lines: " + @($log | Select-String -Pattern 'FATAL EXCEPTION|Fatal signal|ANR in').Count
$o += ($log | Select-String -Pattern 'FATAL EXCEPTION|Fatal signal|ANR in' | Select-Object -First 5 | ForEach-Object { $_.Line })
$o += "unity lines: " + @($log | Select-String -Pattern ' Unity ').Count
$o += "unity errors: " + @($log | Select-String -Pattern ' Unity .*(Error|Exception)').Count
$o += ($log | Select-String -Pattern ' Unity .*(Error|Exception)' | Select-Object -First 5 | ForEach-Object { $_.Line.Substring(0, [math]::Min(220, $_.Line.Length)) })
& $adb -s emulator-5554 shell screencap -p /sdcard/s.png 2>&1 | Out-Null
& $adb -s emulator-5554 pull /sdcard/s.png D:\SpaceProgram\evidence\first-run.png 2>&1 | Out-Null
$o | Set-Content $out
