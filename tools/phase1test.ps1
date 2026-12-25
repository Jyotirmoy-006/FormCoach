$adb = "D:\SpaceProgram\pico-home\6.3\emulator\system-images\platform-tools\adb.exe"
$py = "D:\SpaceProgram\recorder\.venv\Scripts\python.exe"
$out = "D:\SpaceProgram\evidence\phase1test.txt"
$o = @()
for ($i = 0; $i -lt 30; $i++) { $b = ((& $adb -s emulator-5554 shell getprop sys.boot_completed 2>&1) -join '').Trim(); if ($b -eq '1') { break }; Start-Sleep 10 }
$o += "boot=$b"
powershell -NoProfile -ExecutionPolicy Bypass -File $PSScriptRoot\deploy.ps1 -WaitSec 20
$o += Get-Content D:\SpaceProgram\evidence\deploy.txt | Select-Object -Skip 2 -First 5
$o += "forward: " + ((& $adb -s emulator-5554 forward tcp:7777 tcp:7777 2>&1) -join ' ')
$o += "--- bridge_test ---"
$o += (& $py $PSScriptRoot\..\recorder\bridge_test.py --seconds 10 2>&1) | ForEach-Object { "$_" }
Start-Sleep 3
$log = & $adb -s emulator-5554 logcat -d 2>&1
$o += "--- BridgeProbe log ---"
$o += $log | Select-String -Pattern '\[BridgeProbe\]' | Select-Object -First 12 | ForEach-Object { $l = $_.Line; $l.Substring($l.IndexOf('[BridgeProbe]')) }
$o += "--- HandProbe log (first) ---"
$o += $log | Select-String -Pattern '\[HandProbe\]' | Select-Object -First 6 | ForEach-Object { $l = $_.Line; $l.Substring($l.IndexOf('[HandProbe]')) }
$o | Set-Content $out
