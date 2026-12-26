$root = "D:\SpaceProgram\pico-home\6.3\emulator"
$out = "D:\SpaceProgram\evidence\emu-features.txt"
$o = @()
$o += "--- top-level ---"
$o += Get-ChildItem $root -Name
$o += "--- files named like webcam/body/hand/mediapipe ---"
$o += Get-ChildItem $root -Recurse -File -ErrorAction SilentlyContinue |
    Where-Object { $_.Name -match 'webcam|body|hand|mediapipe|pose|landmark|tracker|motion' -and $_.FullName -notmatch 'system-images' } |
    Select-Object -First 40 | ForEach-Object { $_.FullName.Replace($root, '') + "  " + [math]::Round($_.Length / 1KB) + "KB" }
$o += "--- config/text files mentioning webcam or body ---"
$o += Get-ChildItem $root -Recurse -File -Include *.json,*.ini,*.cfg,*.txt,*.xml,*.yaml,*.qml -ErrorAction SilentlyContinue |
    Where-Object { $_.FullName -notmatch 'system-images' -and $_.Length -lt 2MB } |
    Select-String -Pattern 'webcam|body.?track|BodyTrack|hand.?track|mediapipe' -CaseSensitive:$false |
    Select-Object -First 30 | ForEach-Object { $_.Path.Replace($root, '') + ":" + $_.LineNumber + " " + $_.Line.Trim().Substring(0, [math]::Min(160, $_.Line.Trim().Length)) }
$o | Set-Content $out
