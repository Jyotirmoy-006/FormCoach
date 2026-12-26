# Dev helper: capture ONLY the PICO Emulator's own windows (main + settings panes) with PrintWindow.
# Does not capture the rest of the desktop.
$out = "D:\SpaceProgram\evidence"
Add-Type -AssemblyName System.Drawing
Add-Type @"
using System; using System.Text; using System.Collections.Generic; using System.Runtime.InteropServices;
public static class EmuWin {
  public delegate bool EnumProc(IntPtr h, IntPtr l);
  [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc cb, IntPtr l);
  [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
  [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
  [DllImport("user32.dll")] static extern int GetWindowText(IntPtr h, StringBuilder s, int n);
  [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
  [DllImport("user32.dll")] public static extern bool PrintWindow(IntPtr h, IntPtr hdc, uint f);
  [StructLayout(LayoutKind.Sequential)] public struct RECT { public int L, T, R, B; }
  public static List<string> Find(uint pid) {
    var res = new List<string>();
    EnumWindows((h, l) => { uint p; GetWindowThreadProcessId(h, out p);
      if (p == pid && IsWindowVisible(h)) { var sb = new StringBuilder(256); GetWindowText(h, sb, 256); res.Add(h.ToInt64() + "|" + sb); }
      return true; }, IntPtr.Zero);
    return res;
  }
}
"@
$emu = Get-Process qemu-system-x86_64 -ErrorAction SilentlyContinue | Select-Object -First 1
if (-not $emu) { "emulator not running" | Set-Content "$out\emuwin.txt"; exit }
$list = [EmuWin]::Find([uint32]$emu.Id)
$o = @(); $i = 0
foreach ($w in $list) {
    $h = [IntPtr]([int64]($w.Split('|')[0])); $title = $w.Split('|', 2)[1]
    $r = New-Object EmuWin+RECT; [EmuWin]::GetWindowRect($h, [ref]$r) | Out-Null
    $wd = $r.R - $r.L; $ht = $r.B - $r.T
    if ($wd -lt 50 -or $ht -lt 50) { continue }
    $bmp = New-Object System.Drawing.Bitmap $wd, $ht
    $g = [System.Drawing.Graphics]::FromImage($bmp); $hdc = $g.GetHdc()
    [EmuWin]::PrintWindow($h, $hdc, 2) | Out-Null
    $g.ReleaseHdc($hdc); $g.Dispose()
    $file = "$out\emuwin$i.png"; $bmp.Save($file, [System.Drawing.Imaging.ImageFormat]::Png); $bmp.Dispose()
    $o += "emuwin$i.png  ${wd}x${ht}  '$title'"; $i++
}
$o | Set-Content "$out\emuwin.txt"
