$pk = "$PSScriptRoot\..\unity\Library\PackageCache\com.bytedance.pico.xr@463d59614f7e"
$o = @()
foreach ($n in 'class PXR_ProjectSetting', 'enum HandTrackingSupport') {
    $f = Get-ChildItem $pk -Recurse -Filter *.cs | Select-String -Pattern $n | Select-Object -First 1
    $o += "$n -> $($f.Path)"
    $o += (Get-Content $f.Path | Select-String -Pattern '^\s*namespace ' | Select-Object -First 1).Line
    $o += (Get-Content $f.Path | Select-String -Pattern 'GetProjectConfig\(|HandsOnly|ControllersAndHands|handTrackingSupportType|public bool handTracking' | Select-Object -First 5 | ForEach-Object { $_.Line.Trim() }) -join ' | '
    $d = Split-Path $f.Path
    while ($d -and -not (Get-ChildItem $d -Filter *.asmdef -ErrorAction SilentlyContinue)) { $d = Split-Path $d }
    $o += "asmdef: " + ((Get-ChildItem $d -Filter *.asmdef).Name -join ',')
}
$o | Set-Content D:\SpaceProgram\evidence\types.txt
