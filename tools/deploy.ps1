param([string]$Package = "com.formcoach.app", [int]$WaitSec = 60)
$adb = "D:\SpaceProgram\pico-home\6.3\emulator\system-images\platform-tools\adb.exe"
$apk = "$PSScriptRoot\..\unity\Builds\FormCoach.apk"
$cli = "D:\SpaceProgram\tools\node_modules\.bin\pico-cli.cmd"
$out = "D:\SpaceProgram\evidence\deploy.txt"
$env:PICO_HOME = "D:\SpaceProgram\pico-home"; $env:PICO_CLI_NO_TELEMETRY = "1"
$o = @("apk time: " + (Get-Item $apk).LastWriteTime)
$aapt = Get-ChildItem "D:\SpaceProgram\unity-editors\6000.6.12f1\Editor\Data\PlaybackEngines\AndroidPlayer\SDK\build-tools" -Recurse -Filter aapt.exe | Select-Object -First 1
$o += "manifest flags: " + ((& $aapt.FullName dump xmltree $apk AndroidManifest.xml 2>&1 | Select-String -Pattern 'handtracking|controller|HAND_TRACKING|CAMERA' -Context 0,1 | ForEach-Object { ($_.Line + ' ' + ($_.Context.PostContext -join ' ')).Trim() }) -join ' || ')
$o += "install: " + ((cmd /c "`"$cli`" app install `"$apk`" -r -g -d emulator-5554 2>&1") -join ' ')
& $adb -s emulator-5554 logcat -c 2>&1 | Out-Null
$o += "launch: " + ((cmd /c "`"$cli`" app launch $Package -d emulator-5554 2>&1") -join ' ')
Start-Sleep $WaitSec
$o += "pid after ${WaitSec}s: " + ((& $adb -s emulator-5554 shell pidof $Package 2>&1) -join '')
$o += "resumed: " + ((& $adb -s emulator-5554 shell "dumpsys activity activities | grep -E 'topResumedActivity'" 2>&1 | Select-Object -First 1) -join '')
$log = & $adb -s emulator-5554 logcat -d 2>&1
$o += "fatal lines: " + @($log | Select-String -Pattern 'FATAL EXCEPTION|Fatal signal|ANR in').Count
$o += ($log | Select-String -Pattern 'FATAL EXCEPTION|Fatal signal|ANR in|Intercepted|Process .*formcoach.* died' | Select-Object -First 5 | ForEach-Object { $_.Line.Substring(0, [math]::Min(220, $_.Line.Length)) })
$o += "--- FPS ---"
$o += ($log | Select-String -Pattern 'PxrMetric: FPS.*formcoach' | Select-Object -Last 3 | ForEach-Object { $_.Line.Substring(0, [math]::Min(200, $_.Line.Length)) })
$o += "--- Unity errors ---"
$o += ($log | Select-String -Pattern 'Unity .*(Error|Exception)' | Select-Object -First 5 | ForEach-Object { $_.Line.Substring(0, [math]::Min(220, $_.Line.Length)) })
& $adb -s emulator-5554 shell screencap -p /sdcard/s.png 2>&1 | Out-Null
& $adb -s emulator-5554 pull /sdcard/s.png D:\SpaceProgram\evidence\run.png 2>&1 | Out-Null
$o | Set-Content $out
