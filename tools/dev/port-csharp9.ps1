# One-off port of the pose engine to Unity-compatible C# 9:
#  - file-scoped namespace -> block namespace (body indented 4 spaces)
#  - '#nullable enable' at the top (keeps her nullable annotations meaningful in Unity)
#  - System.Text.Json -> Newtonsoft.Json (ships with Unity)
# Logic is not changed.
$dir = Join-Path $PSScriptRoot "..\..\unity\Assets\FormCoach\PoseEngine"
foreach ($f in Get-ChildItem $dir -Filter *.cs) {
    $lines = [System.Collections.Generic.List[string]](Get-Content $f.FullName -Encoding UTF8)
    $nsIdx = -1
    for ($i = 0; $i -lt $lines.Count; $i++) { if ($lines[$i] -match '^\s*namespace\s+([\w.]+)\s*;\s*$') { $nsIdx = $i; $ns = $Matches[1]; break } }
    if ($nsIdx -ge 0) {
        $head = $lines.GetRange(0, $nsIdx)
        $body = $lines.GetRange($nsIdx + 1, $lines.Count - $nsIdx - 1)
        while ($body.Count -gt 0 -and $body[$body.Count - 1].Trim() -eq '') { $body.RemoveAt($body.Count - 1) }
        while ($body.Count -gt 0 -and $body[0].Trim() -eq '') { $body.RemoveAt(0) }
        $new = New-Object System.Collections.Generic.List[string]
        $new.Add('#nullable enable')
        $new.AddRange([string[]]$head)
        $new.Add("namespace $ns")
        $new.Add('{')
        foreach ($l in $body) { if ($l.Trim() -eq '') { $new.Add('') } else { $new.Add('    ' + $l) } }
        $new.Add('}')
        $lines = $new
    }
    $text = ($lines -join "`r`n") + "`r`n"
    $text = $text.Replace('using System.Text.Json.Serialization;', 'using Newtonsoft.Json;')
    $text = $text.Replace('using System.Text.Json;', 'using Newtonsoft.Json;')
    $text = $text.Replace('[JsonPropertyName(', '[JsonProperty(')
    [System.IO.File]::WriteAllText($f.FullName, $text, (New-Object System.Text.UTF8Encoding($false)))
    "ported $($f.Name)"
}
