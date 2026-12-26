# Dev helper: run Track A tests (C# xunit + Python contract tests) and report results.
param([string]$TestProject = "unity\PoseEngine.Tests", [string]$Tag = "baseline")
$repo = Join-Path $PSScriptRoot "..\.."
$dotnet = "D:\SpaceProgram\tools\dotnet\dotnet.exe"
$py = "D:\SpaceProgram\recorder\.venv\Scripts\python.exe"
$env:DOTNET_CLI_TELEMETRY_OPTOUT = "1"; $env:DOTNET_NOLOGO = "1"
$env:NUGET_PACKAGES = "D:\SpaceProgram\downloads\nuget"
$out = "D:\SpaceProgram\evidence\verify-$Tag.txt"
$o = @()
$o += "=== dotnet test $TestProject ==="
$t = & $dotnet test (Join-Path $repo $TestProject) 2>&1
$o += $t | Select-String -Pattern 'error|Passed!|Failed!|Total tests|warning CS' | Select-Object -First 30 | ForEach-Object { $_.Line.Trim() }
$o += "=== python test_contract.py ==="
Push-Location (Join-Path $repo "recorder")
$p = & $py -m pytest -q test_contract.py 2>&1
if ($LASTEXITCODE -ne 0 -and ($p -join ' ') -match 'No module named pytest') { $p = & $py test_contract.py 2>&1 }
Pop-Location
$o += $p | Select-Object -Last 12 | ForEach-Object { "$_" }
$o | Set-Content $out -Encoding UTF8
