# Dev helper: switch emulator to eye_hand, capture Test Server state + screenshot.
$adb = "D:\SpaceProgram\pico-home\6.3\emulator\system-images\platform-tools\adb.exe"
$py = "D:\SpaceProgram\recorder\.venv\Scripts\python.exe"
$client = "D:\SpaceProgram\pico-home\6.3\emulator\skills\emulator-test-server-client\client.py"
$o = @()
$o += "mode: " + ((cmd /c "`"$py`" `"$client`" mode eye_hand 2>&1") -join ' ')
Start-Sleep 5
$s = (cmd /c "`"$py`" `"$client`" state 2>&1") -join ' '
$s | Set-Content D:\SpaceProgram\evidence\ts-state2.json
$o += "fields: " + (([regex]::Matches($s, '"(mode|interactionMode|trackingModeName|onlineHand|guestReady|active)"\s*:\s*"?[\w]+"?') | ForEach-Object { $_.Value }) -join ' ')
& $adb -s emulator-5554 shell screencap -p /sdcard/s.png 2>&1 | Out-Null
& $adb -s emulator-5554 pull /sdcard/s.png D:\SpaceProgram\evidence\after-mode.png 2>&1 | Out-Null
$o | Set-Content D:\SpaceProgram\evidence\after-mode.txt
