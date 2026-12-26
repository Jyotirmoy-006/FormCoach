# Dev helper: (re)start emulator if needed, install + launch FormCoach, collect demo logs, FPS and screenshots.
param([int]$WaitSec = 25)
$env:PICO_HOME = "D:\SpaceProgram\pico-home"; $env:PICO_CLI_NO_TELEMETRY = "1"
$env:JAVA_HOME = "C:\Program Files\Microsoft\jdk-17.0.20.101-hotspot"
$cli = "D:\SpaceProgram\tools\node_modules\.bin\pico-cli.cmd"
$adb = "D:\SpaceProgram\pico-home\6.3\emulator\system-images\platform-tools\adb.exe"
$apk = Join-Path $PSScriptRoot "..\..\unity\Builds\FormCoach.apk"
$ev = "D:\SpaceProgram\evidence"
$o = @()
if (-not (Get-Process qemu-system-x86_64 -ErrorAction SilentlyContinue)) {
    Start-Process cmd -ArgumentList "/c `"$cli`" emulator start --avd Pico_Emulator_6_3" -WindowStyle Minimized
    $o += "started emulator"
}
for ($i = 0; $i -lt 40; $i++) { $b = ((& $adb -s emulator-5554 shell getprop sys.boot_completed 2>&1) -join '').Trim(); if ($b -eq '1') { break }; Start-Sleep 5 }
$o += "boot=$b"
$o += "install: " + (((cmd /c "`"$cli`" app install `"$apk`" -r -g -d emulator-5554 2>&1") -join ' ') -replace '^.*(Success|Failure.*)$', '$1')
& $adb -s emulator-5554 logcat -c 2>&1 | Out-Null
cmd /c "`"$cli`" app launch com.formcoach.app -d emulator-5554 > NUL 2>&1"
Start-Sleep $WaitSec
$t = ((& $adb -s emulator-5554 shell "dumpsys activity activities | grep -E 'topResumedActivity'" 2>&1 | Select-Object -First 1) -join '')
$o += "top: " + $(if ($t -match 'formcoach') { 'APP' } elseif ($t -match 'systemui') { 'SYSTEM_UI' } else { $t.Trim() })
$o += "pid: " + ((& $adb -s emulator-5554 shell pidof com.formcoach.app 2>&1) -join '')
& $adb -s emulator-5554 shell screencap -p /sdcard/s.png 2>&1 | Out-Null
& $adb -s emulator-5554 pull /sdcard/s.png "$ev\demo1.png" 2>&1 | Out-Null
Start-Sleep 12
& $adb -s emulator-5554 shell screencap -p /sdcard/s.png 2>&1 | Out-Null
& $adb -s emulator-5554 pull /sdcard/s.png "$ev\demo2.png" 2>&1 | Out-Null
$log = & $adb -s emulator-5554 logcat -d 2>&1
$o += "fatal: " + @($log | Select-String -Pattern 'FATAL EXCEPTION|Fatal signal|ANR in').Count
$o += "--- Unity errors/exceptions ---"
$o += $log | Select-String -Pattern ' E Unity|Exception' | Where-Object { $_.Line -notmatch 'AssetPackManager|play\.core' } | Select-Object -First 6 | ForEach-Object { $_.Line.Substring(0, [math]::Min(220, $_.Line.Length)) }
$o += "--- FormCoach ---"
$o += $log | Select-String -Pattern '\[FormCoach\]' | Select-Object -First 40 | ForEach-Object { $l = $_.Line; $l.Substring($l.IndexOf('[FormCoach]')) }
$o += "--- FPS ---"
$o += $log | Select-String -Pattern 'PxrMetric: FPS.*formcoach' | Select-Object -Last 2 | ForEach-Object { $_.Line.Substring($_.Line.IndexOf('FPS'), 60) }
$o | Set-Content "$ev\demo-check.txt" -Encoding UTF8
