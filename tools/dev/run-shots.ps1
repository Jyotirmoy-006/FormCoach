# Dev helper: adb install (no pico-cli), launch, screenshots at fixed demo times -> evidence\arc*.png
param([int[]]$At = @(14, 24, 37))
$env:PICO_HOME = "D:\SpaceProgram\pico-home"; $env:PICO_CLI_NO_TELEMETRY = "1"
$adb = "D:\SpaceProgram\pico-home\6.3\emulator\system-images\platform-tools\adb.exe"
$cli = "D:\SpaceProgram\tools\node_modules\.bin\pico-cli.cmd"
$apk = Join-Path $PSScriptRoot "..\..\unity\Builds\FormCoach.apk"
$ev = "D:\SpaceProgram\evidence"
Remove-Item "$ev\arc*.png" -ErrorAction SilentlyContinue
$o = @("install: " + ((& $adb -s emulator-5554 install -r -g $apk 2>&1) -join ' '))
& $adb -s emulator-5554 logcat -c 2>&1 | Out-Null
cmd /c "`"$cli`" app launch com.formcoach.app -d emulator-5554 > NUL 2>&1"
$start = $null
for ($i = 0; $i -lt 60; $i++) { Start-Sleep 1; if (& $adb -s emulator-5554 logcat -d -s Unity 2>&1 | Select-String 'segment 0') { $start = Get-Date; break } }
if (-not $start) { $o += "demo did not start"; $o | Set-Content "$ev\run-shots.txt"; exit }
$n = 0
foreach ($s in $At) {
    $wait = $s - ((Get-Date) - $start).TotalSeconds
    if ($wait -gt 0) { Start-Sleep -Milliseconds ([int]($wait * 1000)) }
    & $adb -s emulator-5554 shell screencap -p /sdcard/s.png 2>&1 | Out-Null
    & $adb -s emulator-5554 pull /sdcard/s.png "$ev\arc$n.png" 2>&1 | Out-Null
    $o += "arc$n at ${s}s"; $n++
}
$log = & $adb -s emulator-5554 logcat -d 2>&1
$o += "fatal: " + @($log | Select-String -Pattern 'FATAL EXCEPTION|Fatal signal|ANR in').Count
$o += "managed exceptions: " + @($log | Select-String -Pattern ' Unity .*Exception' | Where-Object { $_.Line -notmatch 'AssetPackManager|play\.core' }).Count
$o += $log | Select-String -Pattern 'PxrMetric: FPS.*formcoach' | Select-Object -Last 1 | ForEach-Object { $_.Line.Substring($_.Line.IndexOf('FPS'), 12) }
$o | Set-Content "$ev\run-shots.txt" -Encoding UTF8
