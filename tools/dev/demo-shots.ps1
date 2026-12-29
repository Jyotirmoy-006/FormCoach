# Dev helper: install + launch FormCoach, then take screenshots at given seconds after the demo starts.
param([int[]]$At = @(14, 24, 37, 49), [switch]$NoInstall)
$env:PICO_HOME = "D:\SpaceProgram\pico-home"; $env:PICO_CLI_NO_TELEMETRY = "1"
$env:JAVA_HOME = "C:\Program Files\Microsoft\jdk-17.0.20.101-hotspot"
$cli = "D:\SpaceProgram\tools\node_modules\.bin\pico-cli.cmd"
$adb = "D:\SpaceProgram\pico-home\6.3\emulator\system-images\platform-tools\adb.exe"
$apk = Join-Path $PSScriptRoot "..\..\unity\Builds\FormCoach.apk"
$ev = "D:\SpaceProgram\evidence"
$o = @()
if (-not (Get-Process qemu-system-x86_64 -ErrorAction SilentlyContinue)) {
    Start-Process cmd -ArgumentList "/c `"$cli`" emulator start --avd Pico_Emulator_6_3" -WindowStyle Minimized
}
for ($i = 0; $i -lt 40; $i++) { $b = ((& $adb -s emulator-5554 shell getprop sys.boot_completed 2>&1) -join '').Trim(); if ($b -eq '1') { break }; Start-Sleep 5 }
if (-not $NoInstall) { $o += "install: " + (((cmd /c "`"$cli`" app install `"$apk`" -r -g -d emulator-5554 2>&1") -join ' ') -replace '^.*(Success|Failure.*)$', '$1') }
& $adb -s emulator-5554 logcat -c 2>&1 | Out-Null
cmd /c "`"$cli`" app launch com.formcoach.app -d emulator-5554 > NUL 2>&1"
# Wait until the demo logs its first segment, then time shots from there.
$start = $null
for ($i = 0; $i -lt 60; $i++) { Start-Sleep 1; if ((& $adb -s emulator-5554 logcat -d -s Unity 2>&1 | Select-String 'segment 0') ) { $start = Get-Date; break } }
if (-not $start) { $o += "demo did not start"; $o | Set-Content "$ev\demo-shots.txt"; exit }
$n = 0
foreach ($s in $At) {
    $wait = $s - ((Get-Date) - $start).TotalSeconds
    if ($wait -gt 0) { Start-Sleep -Milliseconds ([int]($wait * 1000)) }
    & $adb -s emulator-5554 shell screencap -p /sdcard/s.png 2>&1 | Out-Null
    & $adb -s emulator-5554 pull /sdcard/s.png "$ev\shot$n.png" 2>&1 | Out-Null
    $o += "shot$n at ${s}s"
    $n++
}
$log = & $adb -s emulator-5554 logcat -d 2>&1
$o += "fatal: " + @($log | Select-String -Pattern 'FATAL EXCEPTION|Fatal signal|ANR in').Count
$o += "unity exceptions: " + @($log | Select-String -Pattern 'Unity.*(Exception|Error)' | Where-Object { $_.Line -notmatch 'AssetPackManager|play\.core' }).Count
$o += $log | Select-String -Pattern 'Unity.*(Exception)' | Where-Object { $_.Line -notmatch 'AssetPackManager|play\.core' } | Select-Object -First 4 | ForEach-Object { $_.Line.Substring(0, [math]::Min(220, $_.Line.Length)) }
$o += $log | Select-String -Pattern 'PxrMetric: FPS.*formcoach' | Select-Object -Last 1 | ForEach-Object { $_.Line.Substring($_.Line.IndexOf('FPS'), 30) }
$o | Set-Content "$ev\demo-shots.txt" -Encoding UTF8
