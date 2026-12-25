param([int]$WaitSec = 40)
$adb = "D:\SpaceProgram\pico-home\6.3\emulator\system-images\platform-tools\adb.exe"
$out = "D:\SpaceProgram\evidence\probe.txt"
powershell -NoProfile -ExecutionPolicy Bypass -File $PSScriptRoot\deploy.ps1 -WaitSec $WaitSec
$o = Get-Content D:\SpaceProgram\evidence\deploy.txt | Select-Object -Skip 2 -First 6
$log = & $adb -s emulator-5554 logcat -d 2>&1
$o += "--- CameraProbe ---"
$o += ($log | Select-String -Pattern '\[CameraProbe\]' | ForEach-Object { $l = $_.Line; $i = $l.IndexOf('[CameraProbe]'); $l.Substring($i) })
$o += "--- camera service errors ---"
$o += ($log | Select-String -Pattern 'CameraService|Camera3|camera.*(denied|error|fail)' -CaseSensitive:$false | Select-Object -First 8 | ForEach-Object { $_.Line.Substring(0, [math]::Min(200, $_.Line.Length)) })
$o | Set-Content $out
