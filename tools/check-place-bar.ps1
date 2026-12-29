# Место бара: тащит его за «Пуск» влево, вправо и в середину, смотрит, куда он сел и где открылся «Пуск». Около 15 секунд.
# Настройки в своей папке, мышь пользователя не трогает: сообщения идут прямо в окно. Запускать после сборки. Картинки: shots\place-*.png
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot; $shots = "$root\shots"; $data = "$shots\data-place"
$exe = "$root\src\bin\Release\net8.0-windows10.0.22621.0\WindowsBar.exe"
New-Item -ItemType Directory -Force $data | Out-Null; Remove-Item "$data\*.json", "$data\errors.log" -ErrorAction SilentlyContinue
'{"ShowMusic": false, "BarBottom": 6}' | Set-Content "$data\settings.json" -Encoding UTF8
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
function Post($m, $x, $y = 67) { [void][N]::PostMessage($mouse, $m, [IntPtr]0, [IntPtr][int64](([int]$y -shl 16) -bor ([int]$x -band 0xFFFF))) }
function Save-Shot($n) { $s = [N]::Rect($mouse); $b = [Drawing.Bitmap]::new($wide, 700); $g = [Drawing.Graphics]::FromImage($b)
  $g.CopyFromScreen($s.L, $s.B - 740, 0, 0, $b.Size); $b.Save("$shots\place-$n.png"); $g.Dispose(); $b.Dispose() }
# Тащим за «Пуск» на $by пикселей, на полпути снимок.
function Move-Bar($by, $n) { $x = [N]::Shape($mouse).L + 22; Post 0x201 $x
  foreach ($i in 1..20) { Post 0x200 ($x + $by * $i / 20); Wait-Ui 12; if ($i -eq 10) { Save-Shot "$n-half" } }
  Post 0x202 ($x + $by); Wait-Ui 900 }
function Show-Place($n) { $s = [N]::Shape($mouse); $saved = (Get-Content "$data\settings.json" -Raw -Encoding UTF8 | ConvertFrom-Json).BarPlace
  Save-Shot $n; "${n}: слева $($s.L), справа $($wide - $s.R), в настройках $saved (0 центр, 1 слева, 2 справа)" }
function Show-Start($n) { Post 0x201 ([N]::Shape($mouse).L + 22); Post 0x202 ([N]::Shape($mouse).L + 22); Wait-Ui 600
  $h = [N]::Find('Бар: пуск'); if ($h -eq [IntPtr]::Zero) { "$n, «ПУСК»: не открылся"; return }
  $r = [N]::Rect($h); $s = [N]::Rect($mouse); Save-Shot "$n-start"; "$n, «ПУСК»: от левого края $($r.L + 40 - $s.L), до правого $($s.R - $r.R + 40)"
  [void][N]::PostMessage($h, 0x100, [IntPtr]0x1B, [IntPtr]0); Wait-Ui 300 }

$old = $env:WINDOWSBAR_DATA; $env:WINDOWSBAR_DATA = $data
& $exe --quit | Out-Null; Start-Sleep 1
$bar = Start-Process $exe '--try --theme dark' -PassThru
try {
  Wait-Ui 2000
  if ($bar.HasExited) { "ЗАПУСК: упал, код $($bar.ExitCode). Код 1 - уже открыт другой бар"; exit 1 }
  $mouse = [N]::Find('Бар: мышь'); $r = [N]::Rect($mouse); $wide = $r.R - $r.L
  Show-Place 'center'; Show-Start 'center'
  Move-Bar (-$wide) 'left'; Show-Place 'left'; Show-Start 'left'
  Move-Bar $wide 'right'; Show-Place 'right'; Show-Start 'right'
  $s = [N]::Shape($mouse); Move-Bar (($wide - $s.R - $s.L) / 2) 'back'; Show-Place 'back'
  # Мышь отобрали на полпути: бар всё равно садится на место.
  $x = [N]::Shape($mouse).L + 22; Post 0x201 $x; Post 0x200 ($x - 100); Wait-Ui 50; [void][N]::PostMessage($mouse, 0x215, [IntPtr]0, [IntPtr]0); Wait-Ui 900; Show-Place 'lost'
} finally {
  & $exe --quit | Out-Null; [void]$bar.WaitForExit(3000); $env:WINDOWSBAR_DATA = $old
}
"ОШИБКИ: $(if (Test-Path "$data\errors.log") { Get-Content "$data\errors.log" -Raw } else { 'нет' })"
