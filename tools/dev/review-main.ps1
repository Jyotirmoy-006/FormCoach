# Dev helper: scan origin/main for merge markers and Unity-incompatible C# features.
$repo = Join-Path $PSScriptRoot "..\.."
Set-Location $repo
$o = @()
$files = git ls-tree -r --name-only origin/main
$o += "=== Files with merge conflict markers ==="
foreach ($f in $files) {
    if ($f -match '\.(png|jpg|pdf|asset|unity|lock)$') { continue }
    $c = git show "origin/main:$f" 2>$null
    $n = @($c | Select-String -Pattern '^(<<<<<<<|=======$|>>>>>>>)').Count
    if ($n -gt 0) { $o += "  $f  ($n marker lines)" }
}
$o += "=== C# features Unity 6 (C# 9) cannot compile ==="
foreach ($f in ($files | Where-Object { $_ -match '^unity/PoseEngine/.*\.cs$' })) {
    $c = git show "origin/main:$f"
    $checks = [ordered]@{
        'file-scoped namespace (C#10)' = '^\s*namespace\s+[\w.]+\s*;'
        'global using (C#10)'          = '^\s*global\s+using'
        'record type (C#9 needs IsExternalInit)' = '\brecord\s+(class|struct)?\s*\w+'
        'init accessor (needs IsExternalInit)'   = '\binit\s*;'
        'required member (C#11)'       = '\brequired\s+\w'
        'raw string literal (C#11)'    = '"""'
        'list pattern (C#11)'          = 'is\s*\[|\bswitch\b.*\['
        'System.Text.Json (not in Unity)' = 'System\.Text\.Json'
    }
    foreach ($k in $checks.Keys) {
        $n = @($c | Select-String -Pattern $checks[$k]).Count
        if ($n -gt 0) { $o += "  $f : $k x$n" }
    }
    $usings = ($c | Select-String -Pattern '^\s*using\s+[\w.]+;' | ForEach-Object { $_.Line.Trim() }) -join ' '
    $usesLinq = @($c | Select-String -Pattern '\.(Select|Where|Any|First|OrderBy|ToList|ToArray|Sum|Average|Max|Min)\(').Count -gt 0
    $o += "  $f : usings=[$usings] linqUsed=$usesLinq"
}
$o += "=== Contract files on main ==="
$o += ($files | Where-Object { $_ -match 'Contracts|CONTRACT|PoseContracts' })
$o | Set-Content D:\SpaceProgram\evidence\review-main.txt -Encoding UTF8
