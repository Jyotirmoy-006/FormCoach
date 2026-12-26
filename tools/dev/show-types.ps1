# Dev helper: print C# type definitions from the PICO XR package.
param([string[]]$Types = @('struct HandAimState', 'struct HandJointLocations', 'enum HandAimStatus', 'enum ActiveInputDevice', 'enum HandType', 'struct HandJointLocation'))
$proj = Join-Path $PSScriptRoot "..\..\unity"
$pk = (Get-ChildItem (Join-Path $proj "Library\PackageCache") -Directory -Filter 'com.bytedance.pico.xr@*').FullName
$files = Get-ChildItem $pk -Recurse -Filter *.cs
$o = @()
foreach ($t in $Types) {
    $m = $files | Select-String -Pattern "$t\b" | Select-Object -First 1
    if (-not $m) { $o += "$t : not found"; continue }
    $o += "=== $t ($($m.Filename))"
    $lines = Get-Content $m.Path
    $i = $m.LineNumber - 1
    $o += $lines[$i..([math]::Min($i + 18, $lines.Count - 1))] | Where-Object { $_.Trim() -ne '' } | ForEach-Object { '  ' + $_.Trim() } | Select-Object -First 15
}
$o | Set-Content D:\SpaceProgram\evidence\types2.txt
