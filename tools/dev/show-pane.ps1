# Dev helper: bring the PICO Emulator to the front, open a settings pane, screenshot the desktop.
param([string]$Pane = "experimental")
$py = "D:\SpaceProgram\recorder\.venv\Scripts\python.exe"
$client = "D:\SpaceProgram\pico-home\6.3\emulator\skills\emulator-test-server-client\client.py"
Add-Type @"
using System; using System.Runtime.InteropServices;
public static class Win {
  [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
  [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int c);
}
"@
$emu = Get-Process qemu-system-x86_64 -ErrorAction SilentlyContinue | Where-Object { $_.MainWindowHandle -ne 0 } | Select-Object -First 1
if ($emu) { [Win]::ShowWindow($emu.MainWindowHandle, 9) | Out-Null; [Win]::SetForegroundWindow($emu.MainWindowHandle) | Out-Null }
Start-Sleep 1
$req = Join-Path $env:TEMP "fc_open_pane.json"
"{`"op`":`"open_pane`",`"pane`":`"$Pane`"}" | Set-Content $req
$r = (cmd /c "`"$py`" `"$client`" call @$req 2>&1") -join ' '
Start-Sleep 3
Add-Type -AssemblyName System.Windows.Forms, System.Drawing
$b = [System.Windows.Forms.SystemInformation]::VirtualScreen
$bmp = New-Object System.Drawing.Bitmap $b.Width, $b.Height
$g = [System.Drawing.Graphics]::FromImage($bmp); $g.CopyFromScreen($b.Left, $b.Top, 0, 0, $bmp.Size)
$bmp.Save("D:\SpaceProgram\evidence\pane.png", [System.Drawing.Imaging.ImageFormat]::Png); $g.Dispose(); $bmp.Dispose()
@("open_pane: " + ($r -replace '^.*"accepted":(\w+).*$', 'accepted=$1'), "emulator window found: " + [bool]$emu) | Set-Content D:\SpaceProgram\evidence\pane.txt
