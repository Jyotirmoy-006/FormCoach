# One-off: update workbench/src/App.tsx after moving the workbench into workbench/ and the engine into Unity Assets.
$f = Join-Path $PSScriptRoot "..\..\workbench\src\App.tsx"
$c = [System.IO.File]::ReadAllText($f)
# 1) Import specifiers are now one folder deeper.
$c = [regex]::Replace($c, "from '\.\./(AGENT_CONTEXT\.md|docs/|unity/|recorder/)", "from '../../`$1")
# 2) New engine locations (most specific first).
$c = $c.Replace('unity/PoseEngine/FormCoach.PoseEngine.csproj', 'engine-tests/FormCoach.PoseEngine/FormCoach.PoseEngine.csproj')
$c = $c.Replace('unity/PoseEngine.Tests/FormCoach.PoseEngine.Tests.csproj', 'engine-tests/FormCoach.PoseEngine.Tests/FormCoach.PoseEngine.Tests.csproj')
$c = $c.Replace('unity/PoseEngine.Tests/PoseEngineTests.cs', 'engine-tests/FormCoach.PoseEngine.Tests/PoseEngineTests.cs')
$c = $c.Replace('dotnet test unity/PoseEngine.Tests', 'dotnet test engine-tests/FormCoach.PoseEngine.Tests')
$c = $c.Replace('unity/PoseEngine.Tests/', 'engine-tests/FormCoach.PoseEngine.Tests/')
$c = $c.Replace('unity/PoseEngine/', 'unity/Assets/FormCoach/PoseEngine/')
[System.IO.File]::WriteAllText($f, $c, (New-Object System.Text.UTF8Encoding($false)))
Select-String -Path $f -Pattern "\?raw'" | ForEach-Object { $_.Line.Trim() }
"old paths left: " + @(Select-String -Path $f -Pattern 'unity/PoseEngine[/.]').Count
