# Dev helper: install workbench deps, type-check and production-build it.
$wb = Join-Path $PSScriptRoot "..\..\workbench"
Set-Location $wb
$o = @()
$i = cmd /c "npm install --no-audit --no-fund --cache D:\SpaceProgram\downloads\npm-cache 2>&1"
$o += "npm install exit: $LASTEXITCODE  " + (($i | Select-Object -Last 2) -join ' ')
$t = cmd /c "npx tsc --noEmit 2>&1"
$o += "tsc exit: $LASTEXITCODE"
$o += $t | Select-Object -First 10
$b = cmd /c "npx vite build 2>&1"
$o += "vite build exit: $LASTEXITCODE"
$o += $b | Select-Object -Last 6
$o | Set-Content D:\SpaceProgram\evidence\workbench.txt -Encoding UTF8
