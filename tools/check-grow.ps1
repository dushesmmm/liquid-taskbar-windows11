# Значки растут под мышью: ведём мышь сообщениями, снимаем бар крупно, потом ползунок в настройках. Около 15 секунд, работающий бар закрывает.
# Картинка: shots\grow.png - сверху вниз: покой, на значке, между двумя, на крайнем, мышь на торчащей части, ушла
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot; $exe = "$root\src\bin\Release\net8.0-windows10.0.22621.0\WindowsBar.exe"; $data = "$root\shots\data-grow"
New-Item -ItemType Directory -Force $data | Out-Null; Remove-Item "$data\*.log" -EA SilentlyContinue
'{"ShowMusic": false, "ShowWeather": false, "GrowIcons": true, "GrowTo": 200, "Language": "ru"}' | Set-Content "$data\settings.json" -Encoding UTF8
Add-Type -AssemblyName System.Windows.Forms, System.Drawing
Add-Type @'
using System; using System.Runtime.InteropServices;
public static class G { public struct Box { public int L, T, R, B; }
  [DllImport("user32.dll")] static extern bool SetProcessDPIAware(); static G() { SetProcessDPIAware(); }
  [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr FindWindow(string c, string t);
  [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out Box r);
  [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern bool PostMessage(IntPtr h, uint m, IntPtr w, IntPtr l);
  [DllImport("user32.dll")] static extern int GetWindowRgn(IntPtr h, IntPtr r);
  [DllImport("gdi32.dll")] static extern IntPtr CreateRectRgn(int a, int b, int c, int d);
  [DllImport("gdi32.dll")] static extern bool PtInRegion(IntPtr r, int x, int y);
  [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr o);
  public static bool In(IntPtr h, int x, int y) { var r = CreateRectRgn(0, 0, 0, 0); GetWindowRgn(h, r); var o = PtInRegion(r, x, y); DeleteObject(r); return o; }
  // Середины островков по строке y: начало и конец каждого.
  public static int[] Islands(IntPtr h) { var l = new System.Collections.Generic.List<int>(); bool was = false; for (int x = 0; x < 8000; x++) { var now = In(h, x, 62); if (now != was) l.Add(x); was = now; } return l.ToArray(); }
}
'@
function Wait-Ui($ms) { $t = [Diagnostics.Stopwatch]::StartNew(); while ($t.ElapsedMilliseconds -lt $ms) { [Windows.Forms.Application]::DoEvents(); Start-Sleep -Milliseconds 10 } }
function Post($m, $x, $y = 62) { [void][G]::PostMessage($mouse, $m, [IntPtr]0, [IntPtr][int64](([int]$y -shl 16) -bor ([int]$x -band 0xFFFF))) }
$pics = [Collections.Generic.List[Drawing.Bitmap]]::new()
function Shot { $r = New-Object G+Box; [void][G]::GetWindowRect($mouse, [ref]$r); $b = [Drawing.Bitmap]::new(560, 90); [Drawing.Graphics]::FromImage($b).CopyFromScreen($r.L + $isl[2] - 90, $r.T, 0, 0, $b.Size); $pics.Add($b) }
$s = [Windows.Forms.Screen]::PrimaryScreen.Bounds
$old = $env:WINDOWSBAR_DATA; $env:WINDOWSBAR_DATA = $data
& $exe --quit | Out-Null; Start-Sleep 1
$back = [Windows.Forms.Form]@{ FormBorderStyle = 'None'; StartPosition = 'Manual'; Bounds = [Drawing.Rectangle]::new($s.X, $s.Bottom - 300, $s.Width, 300); BackColor = '#26415e'; ShowInTaskbar = $false; TopMost = $true }; $back.Show()
$bar = Start-Process $exe '--try --demo --theme dark' -PassThru
try {
  Wait-Ui 2200; $mouse = [G]::FindWindow('WindowsBar.Window', 'Бар: мышь'); $isl = [G]::Islands($mouse)
  $x = $isl[2] + 4; $n = [int](($isl[3] - $isl[2] - 8) / 40); "ПРОГРАММ: $n"
  Shot; $on = $x + 40 * 1 + 20
  Post 0x200 $on; Wait-Ui 300; Shot; "НАД БАРОМ ЛОВИТ МЫШЬ: над значком $([G]::In($mouse, $on, 30)), над соседом через один $([G]::In($mouse, ($on + 80), 30))"
  Post 0x200 ($on + 20); Wait-Ui 250; Shot
  Post 0x200 ($x + 40 * ($n - 1) + 20); Wait-Ui 250; Shot
  Post 0x200 $on; Wait-Ui 100; Post 0x200 $on 30; Wait-Ui 250; Shot
  Post 0x2A3 0; Wait-Ui 500; Shot; "УШЛА: над баром мышь не ловим $(-not [G]::In($mouse, $on, 30))"
  $o = [Drawing.Bitmap]::new(1120, 180 * $pics.Count); $g = [Drawing.Graphics]::FromImage($o); for ($k = 0; $k -lt $pics.Count; $k++) { $g.DrawImage($pics[$k], 0, 180 * $k, 1120, 178) }; $o.Save("$root\shots\grow.png")
  "БАР ЖИВ: $(-not $bar.HasExited)"
} finally { & $exe --quit | Out-Null; [void]$bar.WaitForExit(4000); $back.Close(); $env:WINDOWSBAR_DATA = $old }
"ОШИБКИ: $(if (Test-Path "$data\errors.log") { Get-Content "$data\errors.log" -Raw } else { 'нет' })"
