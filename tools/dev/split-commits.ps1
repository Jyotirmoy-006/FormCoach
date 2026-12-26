# One-off: commit the engine MOVE first (original content, so git records renames),
# then everything else (port + fixes) as a second commit that is easy to review.
$repo = Join-Path $PSScriptRoot "..\.."
Set-Location $repo
$author = @('-c', 'user.name=Jyotirmoy-006', '-c', 'user.email=Jyotirmoy-006@users.noreply.github.com')
$tmp = "D:\SpaceProgram\evidence\port-backup"
New-Item -ItemType Directory -Force $tmp | Out-Null
$files = 'InputSources.cs', 'PoseContracts.cs', 'PoseEngine.cs', 'PoseMath.cs', 'RuleLoader.cs'
$new = 'unity/Assets/FormCoach/PoseEngine'
# 1) back up ported versions, put original content at the new paths
foreach ($f in $files) {
    Copy-Item "$new/$f" "$tmp/$f" -Force
    $orig = git show "origin/main:unity/PoseEngine/$f"
    [System.IO.File]::WriteAllText((Join-Path $repo "$new/$f"), (($orig -join "`n") + "`n"), (New-Object System.Text.UTF8Encoding($false)))
}
git add -A $new unity/PoseEngine 2>&1 | Out-Null
git @author commit -q -m "Move pose engine into Unity Assets (no content changes)" -- unity/PoseEngine "$new/*.cs" "$new/*.asmdef" "$new/Rules/*.json" 2>&1 | Out-Null
# 2) restore ported versions and commit the rest
foreach ($f in $files) { Copy-Item "$tmp/$f" "$new/$f" -Force }
git add -A 2>&1 | Out-Null
$msg = @"
Port pose engine to Unity (C# 9) and fix merge leftovers

- Engine compiles in Unity 6: block namespaces, #nullable enable, Newtonsoft.Json
  instead of System.Text.Json, IsExternalInit for 'init'. Logic unchanged.
- engine-tests/: .NET projects outside Unity; engine builds as netstandard2.1 + C# 9
  so 'dotnet test' fails the same way Unity would. Tests load rules from the output
  folder (fixes 3 failing tests caused by a working-directory path).
- Resolve merge conflict markers in .gitignore and recorder/bridge_test.py
  (kept Track A server version; emulator uses adb reverse).
- record_clip.py writes contract coordinates (+Y up, +Z toward camera).
- Workbench moved to workbench/ with updated import paths.
- Newtonsoft listed explicitly in Unity manifest. Docs updated; CONTRACT.md adds
  Unity compatibility rules.

Verified: dotnet test 7/7, python test_contract 6/6, Unity batch compile 0 errors.
"@
git @author commit -q -m $msg 2>&1 | Out-Null
$o = @()
$o += git log --oneline -n 3
$o += "--- renames detected in move commit ---"
$o += git show --stat --format="" -M HEAD~1 | Select-Object -Last 12
$o += "--- working tree clean: " + (@(git status --short).Count -eq 0)
$o | Set-Content D:\SpaceProgram\evidence\split.txt -Encoding UTF8
