# Dev helper: try ways to dismiss the PICO system home overlay, then inject hands and read [HandProbe].
param([string]$Seq = "open-right.json")
$adb = "D:\SpaceProgram\pico-home\6.3\emulator\system-images\platform-tools\adb.exe"
$py = "D:\SpaceProgram\recorder\.venv\Scripts\python.exe"
$client = "D:\SpaceProgram\pico-home\6.3\emulator\skills\emulator-test-server-client\client.py"
function Top { $t = ((& $adb -s emulator-5554 shell "dumpsys activity activities | grep -E 'topResumedActivity'" 2>&1 | Select-Object -First 1) -join ''); if ($t -match 'formcoach') { 'APP' } elseif ($t -match 'systemui') { 'SYSTEM_UI' } else { $t.Trim() } }
$o = @("top start: " + (Top))
foreach ($k in 'KEYCODE_BACK', 'KEYCODE_ESCAPE') {
    if ((Top) -eq 'APP') { break }
    & $adb -s emulator-5554 shell input keyevent $k 2>&1 | Out-Null
    Start-Sleep 2
    $o += "after ${k}: " + (Top)
}
if ((Top) -ne 'APP') {
    $o += "am start: " + ((& $adb -s emulator-5554 shell am start -n com.formcoach.app/com.unity3d.player.UnityPlayerActivity 2>&1) -join ' ')
    Start-Sleep 3
    $o += "after am start: " + (Top)
}
$s = (cmd /c "`"$py`" `"$client`" state 2>&1") -join ' '
$o += "ts mode: " + (([regex]::Matches($s, '"trackingModeName"\s*:\s*"\w+"') | Select-Object -First 1).Value)
& $adb -s emulator-5554 logcat -c 2>&1 | Out-Null
Start-Sleep 2
$o += "inject: " + (((cmd /c "`"$py`" `"$client`" --timeout 15 call @$PSScriptRoot\..\$Seq 2>&1") -join ' ') -replace '^.*"state":"(\w+)".*$', 'state=$1' -replace '^.*"message":"([^"]+)".*$', 'error=$1')
foreach ($i in 1..4) { Start-Sleep 1; $o += "  top: " + (Top) }
Start-Sleep 2
$log = & $adb -s emulator-5554 logcat -d 2>&1
$o += $log | Select-String -Pattern '\[HandProbe\]' | Select-Object -Last 6 | ForEach-Object { $l = $_.Line; $l.Substring($l.IndexOf('[HandProbe]')) }
$o | Set-Content D:\SpaceProgram\evidence\dismiss-test.txt
