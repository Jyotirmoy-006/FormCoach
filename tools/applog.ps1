param([string]$Package = "com.formcoach.app")
$adb = "D:\SpaceProgram\pico-home\6.3\emulator\system-images\platform-tools\adb.exe"
$log = & $adb -s emulator-5554 logcat -d 2>&1
$log | Select-String -Pattern "$Package|Unity|PxrUnity|PXR|houdini|Process .* died|Force stopping|ActivityTaskManager: START" |
    Select-Object -First 80 | ForEach-Object { $_.Line.Substring(0, [math]::Min(230, $_.Line.Length)) } |
    Set-Content D:\SpaceProgram\evidence\applog.txt
