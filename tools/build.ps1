param([string]$Tag = "build")
$u = "D:\SpaceProgram\unity-editors\6000.6.12f1\Editor\Unity.exe"
$proj = "$PSScriptRoot\..\unity"
$log = "D:\SpaceProgram\evidence\unity-$Tag.log"
$res = "D:\SpaceProgram\evidence\$Tag-result.txt"
"running" | Set-Content $res
$p = Start-Process $u -ArgumentList "-batchmode -nographics -quit -projectPath `"$proj`" -buildTarget Android -executeMethod BuildApk.Build -logFile `"$log`"" -PassThru
$p.WaitForExit()
$o = @("exit: " + $p.ExitCode)
$o += Select-String -Path $log -Pattern '\[BuildApk\]|error CS' | ForEach-Object { $l = $_.Line.Trim(); $l.Substring(0, [math]::Min(250, $l.Length)) } | Select-Object -First 8
$o | Set-Content $res
