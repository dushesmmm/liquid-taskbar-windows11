# Бар у левого и правого края: блоки столбиком, «Пуск», меню, панели сбоку, рост значков, перетаскивание к другому краю. Около 40 секунд.
# Настройки в своей папке, музыка и погода выдуманные, мышь пользователя не трогает. Запускать после сборки. Картинки: shots\edge-*.png
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot; $shots = "$root\shots"; $data = "$shots\data-edge"
$exe = "$root\src\bin\Release\net8.0-windows10.0.22621.0\WindowsBar.exe"
New-Item -ItemType Directory -Force $data | Out-Null; Remove-Item "$data\*.json", "$data\errors.log" -ErrorAction SilentlyContinue
Add-Type -AssemblyName System.Windows.Forms, System.Drawing
Add-Type @'
using System; using System.Runtime.InteropServices;
public static class N {
  public struct Box { public int L, T, R, B; }
  [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
  static N() { SetProcessDPIAware(); }
  [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindowEx(IntPtr p, IntPtr a, string c, string t);
  [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out Box r);
  [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern bool PostMessage(IntPtr h, uint m, IntPtr w, IntPtr l);
  [DllImport("user32.dll")] static extern int GetWindowRgn(IntPtr h, IntPtr r);
  [DllImport("gdi32.dll")] static extern IntPtr CreateRectRgn(int a, int b, int c, int d);
  [DllImport("gdi32.dll")] static extern int GetRgnBox(IntPtr r, out Box b);
  [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr o);
  public static IntPtr Find(string t) { return FindWindowEx(IntPtr.Zero, IntPtr.Zero, "WindowsBar.Window", t); }
  public static Box Rect(IntPtr h) { Box b; GetWindowRect(h, out b); return b; }
  public static Box Shape(IntPtr h) { Box b; var r = CreateRectRgn(0, 0, 0, 0); GetWindowRgn(h, r); GetRgnBox(r, out b); DeleteObject(r); return b; }
}
'@
function Wait-Ui($ms) { $u = (Get-Date).AddMilliseconds($ms); while ((Get-Date) -lt $u) { [Windows.Forms.Application]::DoEvents(); Start-Sleep -Milliseconds 10 } }
function Post($m, $x, $y, $h = $mouse) { [void][N]::PostMessage($h, $m, [IntPtr]0, [IntPtr][int64](([int]($y -band 0xFFFF) -shl 16) -bor ([int]$x -band 0xFFFF))) }
$b = [Windows.Forms.Screen]::PrimaryScreen.Bounds
function Save-Shot($n, $w = 620, $right = $false) { $p = [Drawing.Bitmap]::new($w, $b.Height); $g = [Drawing.Graphics]::FromImage($p)
  $g.CopyFromScreen($(if ($right) { $b.Right - $w } else { $b.Left }), $b.Top, 0, 0, $p.Size); $p.Save("$shots\edge-$n.png"); $g.Dispose(); $p.Dispose() }
function Saved { Get-Content "$data\settings.json" -Raw -Encoding UTF8 | ConvertFrom-Json }
function Open-Bar($json) { $json | Set-Content "$data\settings.json" -Encoding UTF8; & $exe --quit | Out-Null; Start-Sleep -Milliseconds 700
  $script:bar = Start-Process $exe '--try --demo --theme dark' -PassThru; Wait-Ui 2300; if ($bar.HasExited) { throw "упал, код $($bar.ExitCode)" }; $script:mouse = [N]::Find('Бар: мышь') }
function Close-Bar { & $exe --quit | Out-Null; if (-not $bar.WaitForExit(4000)) { 'ВЫХОД: ЗАВИС'; $bar.Kill() } }
# Где панель: зазор до бара и помещается ли на экран.
function Show-Popup($n, $title, $right) { $h = [N]::Find("Бар: $title"); if ($h -eq [IntPtr]::Zero) { "$n, ${title}: НЕ ОТКРЫЛОСЬ"; return }
  $r = [N]::Rect($h); $s = [N]::Shape($mouse); $m = [N]::Rect($mouse); $gap = if ($right) { $m.L + $s.L - ($r.R - 40) } else { $r.L + 40 - ($m.L + $s.R) }
  "$n, ${title}: до бара $gap, сверху $($r.T + 40 - $b.Top), снизу $($b.Bottom - $r.B + 40)"; Save-Shot "$n-$title" 760 $right; Post 0x100 0 0 $h; [void][N]::PostMessage($h, 0x100, [IntPtr]0x1B, [IntPtr]0); Wait-Ui 350 }

$old = $env:WINDOWSBAR_DATA; $env:WINDOWSBAR_DATA = $data
try {
  foreach ($e in @(@(1, 'left', $false, 0), @(2, 'right', $true, 1))) {
    $edge, $n, $right, $place = $e
    Open-Bar "{`"BarEdge`": $edge, `"BarPlace`": $place, `"BarBottom`": 6, `"ShowLoad`": true, `"WeatherLatitude`": 60, `"WeatherLongitude`": 30, `"ClockSeconds`": $(if ($right) { 'true' } else { 'false' }), `"GrowIcons`": true, `"GrowTo`": 170}"
    $s = [N]::Shape($mouse); $m = [N]::Rect($mouse); "${n}: по X $($m.L + $s.L)-$($m.L + $s.R), по Y $($s.T)-$($s.B) из $($m.B - $m.T)"; Save-Shot $n 620 $right
    $x = 62
    Post 0x201 $x ($s.T + 22); Post 0x202 $x ($s.T + 22); Wait-Ui 600; Show-Popup $n 'пуск' $right
    Post 0x204 $x ($s.T + 22); Post 0x205 $x ($s.T + 22); Wait-Ui 500; Show-Popup $n 'меню' $right
    Post 0x201 $x ($s.B - 25); Post 0x202 $x ($s.B - 25); Wait-Ui 600; Show-Popup $n 'календарь' $right
    Post 0x200 $x ($s.T + 76); Wait-Ui 900; Show-Popup $n 'музыка' $right
    Post 0x2A3 0 0; Wait-Ui 300; Post 0x200 $x ($s.T + 230); Wait-Ui 300; Save-Shot "$n-grow" 620 $right; Post 0x2A3 0 0; Wait-Ui 300
    Close-Bar
  }
  # Снизу к левому краю, оттуда к правому, оттуда вниз.
  Open-Bar '{"BarBottom": 6}'
  foreach ($t in @(@('to-left', 30, 0.5), @('to-right', ($b.Width - 30), 0.1), @('to-bottom', ($b.Width / 2), 1))) {
    $n, $tx, $ty = $t; $s = [N]::Shape($mouse); $m = [N]::Rect($mouse); $x0 = $m.L + $s.L + 22; $y0 = $m.T + $s.T + 22; $x1 = $b.Left + $tx; $y1 = $b.Top + ($b.Height - 60) * $ty
    Post 0x201 ($x0 - $m.L) ($y0 - $m.T)
    foreach ($i in 1..15) { Post 0x200 ($x0 + ($x1 - $x0) * $i / 15 - $m.L) ($y0 + ($y1 - $y0) * $i / 15 - $m.T); Wait-Ui 15 }; Wait-Ui 300; Save-Shot $n $b.Width
    Post 0x202 ($x1 - $m.L) ($y1 - $m.T); Wait-Ui 1500; $mouse = [N]::Find('Бар: мышь'); $v = Saved; "${n}: край $($v.BarEdge) (0 снизу, 1 слева, 2 справа), место $($v.BarPlace), бар жив = $(-not $bar.HasExited)"
  }
  Close-Bar
} finally { & $exe --quit | Out-Null; $env:WINDOWSBAR_DATA = $old }
"ОШИБКИ: $(if (Test-Path "$data\errors.log") { Get-Content "$data\errors.log" -Raw -Encoding UTF8 } else { 'нет' })"
