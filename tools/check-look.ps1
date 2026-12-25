# Проверка ползунков: высота, отступ, прозрачность. И что строки поиска не прыгают, пока печатаешь. Около 15 секунд.
# Настройки в своей папке, мышь пользователя не трогает. Запускать после сборки.
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot; $shots = "$root\shots"; $data = "$shots\data-look"
$exe = "$root\src\bin\Release\net8.0-windows10.0.22621.0\WindowsBar.exe"
New-Item -ItemType Directory -Force $data | Out-Null
Remove-Item "$data\*.json", "$data\errors.log" -ErrorAction SilentlyContinue
# Погода выдуманного места, чтобы увидеть её в блоке с часами.
'{"WeatherLatitude": 60, "WeatherLongitude": 30, "ShowMusic": false}' | Set-Content "$data\settings.json" -Encoding UTF8
$env:WINDOWSBAR_DATA = $data
Add-Type -AssemblyName System.Windows.Forms, System.Drawing
Add-Type @'
using System; using System.Runtime.InteropServices;
public static class N {
  public struct Box { public int L, T, R, B; }
  [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr FindWindow(string c, string t);
  [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out Box r);
  [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern bool PostMessage(IntPtr h, uint m, IntPtr w, IntPtr l);
  [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
  [DllImport("user32.dll")] static extern int GetWindowRgn(IntPtr h, IntPtr r);
  [DllImport("gdi32.dll")] static extern IntPtr CreateRectRgn(int a, int b, int c, int d);
  [DllImport("gdi32.dll")] static extern bool PtInRegion(IntPtr r, int x, int y);
  [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr o);
  // Островки слева направо: начало, конец, начало, конец...
  public static int[] Islands(IntPtr h) {
    var r = CreateRectRgn(0, 0, 0, 0); GetWindowRgn(h, r); var o = new System.Collections.Generic.List<int>(); bool was = false;
    for (int x = 0; x < 8000; x++) { bool now = PtInRegion(r, x, 67); if (now != was) o.Add(x); was = now; }
    DeleteObject(r); return o.ToArray();
  }
}
'@
function Wait-Ui($ms) { $u = (Get-Date).AddMilliseconds($ms); while ((Get-Date) -lt $u) { [Windows.Forms.Application]::DoEvents(); Start-Sleep -Milliseconds 10 } }
function Post($m, $x, $y, $wp = 0) { [void][N]::PostMessage($mouse, $m, [IntPtr]$wp, [IntPtr][int64](([int]$y -shl 16) -bor ([int]$x -band 0xFFFF))) }
function Save-Shot($n, $h) { $b = [Drawing.Bitmap]::new(1200, $h); $a = [Windows.Forms.Screen]::PrimaryScreen; $g = [Drawing.Graphics]::FromImage($b)
  $g.CopyFromScreen($a.Bounds.Left + 360, $a.WorkingArea.Bottom - $h, 0, 0, $b.Size); $b.Save("$shots\$n.png") }
function Get-Pins { ((Get-Content "$data\settings.json" -Raw -Encoding UTF8 | ConvertFrom-Json).Pins | ForEach-Object Name) -join ', ' }

& $exe --quit | Out-Null; Start-Sleep 1
$bar = Start-Process $exe '--try --theme dark' -PassThru
Wait-Ui 1800
if ($bar.HasExited) { "ЗАПУСК: упал, код $($bar.ExitCode)"; exit 1 }
$cur = [Windows.Forms.Cursor]::Position
if ($cur.Y -gt [Windows.Forms.Screen]::PrimaryScreen.WorkingArea.Bottom - 80 -and $cur.X -ge 0) { 'ВНИМАНИЕ: мышь стоит на баре, результаты могут врать' }
$mouse = [N]::FindWindow('WindowsBar.Window', 'Бар: мышь'); $cy = 67
function Click($x, $down = 0x201) { Post $down $x $cy; Post ($down + 1) $x $cy }
function Popup($n) { [N]::FindWindow('WindowsBar.Window', "Бар: $n") }
function Esc($h) { [void][N]::PostMessage($h, 0x100, [IntPtr]0x1B, [IntPtr]0); Wait-Ui 200 }

function Type-Text($h, $s) { foreach ($c in ([string]$s).ToCharArray()) { [void][N]::PostMessage($h, 0x102, [IntPtr][int]$c, [IntPtr]0) } }
function Clear-Text($h) { [void][N]::PostMessage($h, 0x102, [IntPtr]1, [IntPtr]0); [void][N]::PostMessage($h, 0x102, [IntPtr]8, [IntPtr]0) }
function Save-Start($n) { $b = [Drawing.Bitmap]::new(660, 560); $a = [Windows.Forms.Screen]::PrimaryScreen; $g = [Drawing.Graphics]::FromImage($b)
  $r = New-Object N+Box; [void][N]::GetWindowRect($start, [ref]$r); $g.CopyFromScreen($r.L, $r.T, 0, 0, $b.Size); $b.Save("$shots\start-$n.png") }

function Get-Saved { Get-Content "$data\settings.json" -Raw -Encoding UTF8 | ConvertFrom-Json }
function Drag($h, $row, $from, $to) { $y = 40 + 48 + 62 * $row + 38
  function At($x) { [IntPtr](($y -shl 16) -bor (40 + 18 + $x)) }
  [void][N]::PostMessage($h, 0x201, [IntPtr]1, (At $from)); foreach ($k in 1..10) { [void][N]::PostMessage($h, 0x200, [IntPtr]1, (At ([int]($from + ($to - $from) * $k / 10)))); Wait-Ui 25 }
  [void][N]::PostMessage($h, 0x202, [IntPtr]0, (At $to)); Wait-Ui 300 }
Wait-Ui 500
$i = [N]::Islands($mouse); Click ($i[0] + 27) 0x204; Wait-Ui 400; $m = Popup 'меню'
foreach ($k in 0x28, 0x28, 0x28, 0x28, 0x0D) { [void][N]::PostMessage($m, 0x100, [IntPtr]$k, [IntPtr]0) }; Wait-Ui 400
$look = Popup 'вид'; "ОКНО: открылось = $($look -ne 0)"; Save-Shot 'look-usual' 460
Drag $look 0 140 270; Save-Shot 'look-tall' 460; $a = (Get-Saved).BarHeight
Drag $look 0 270 10; Drag $look 1 70 0; Save-Shot 'look-small' 460; $b = Get-Saved
"ВЫСОТА: $a, потом $($b.BarHeight). ОТСТУП: $($b.BarBottom). Окно на месте = $((Popup 'вид') -eq $look)"
Drag $look 0 10 140; Drag $look 2 270 60; Save-Shot 'look-dense' 460; "ПРОЗРАЧНОСТЬ: $((Get-Saved).GlassClear)%"
[void][N]::PostMessage($look, 0x202, [IntPtr]0, [IntPtr](((40 + 26) -shl 16) -bor (40 + 316 - 28))); Wait-Ui 400
$b = Get-Saved; "СБРОС: $($b.BarHeight), $($b.BarBottom), $($b.GlassClear)%"; Esc $look
 $mouse = [N]::FindWindow('WindowsBar.Window', 'Бар: мышь'); $i = [N]::Islands($mouse)
Add-Type 'using System; using System.Runtime.InteropServices; public static class K { [DllImport("user32.dll")] public static extern void keybd_event(byte k, byte s, uint f, IntPtr e); public static void Press(byte k) { keybd_event(k, 0, 1, IntPtr.Zero); keybd_event(k, 0, 3, IntPtr.Zero); } }'
Click ($i[-1] - 160); Wait-Ui 1500; $quick = Popup 'быстрые настройки'; "БЫСТРЫЕ НАСТРОЙКИ: открылись = $($quick -ne 0)"; Save-Shot 'quick' 540
function Tap($h, $px, $py) { [void][N]::PostMessage($h, 0x202, [IntPtr]0, [IntPtr](((40 + $py) -shl 16) -bor (40 + $px))) }
Tap $quick 160 106; Wait-Ui 500; $m = Popup 'меню'; Save-Shot 'quick-sound' 540
"СПИСОК КОЛОНОК: открылся = $($m -ne 0), панель осталась = $((Popup 'быстрые настройки') -eq $quick)"; Esc $m
"ESC В СПИСКЕ: закрыл только его = $((Popup 'меню') -eq 0 -and (Popup 'быстрые настройки') -eq $quick)"
Tap $quick 50 265; $t = [Diagnostics.Stopwatch]::StartNew(); while ((Popup 'пипетка') -eq 0 -and $t.ElapsedMilliseconds -lt 3000) { Wait-Ui 20 }; Write-Host "ПИПЕТКА: за $($t.ElapsedMilliseconds) мс"; Wait-Ui 200; $pick = Popup 'пипетка'; "ПИПЕТКА: открылась = $($pick -ne 0)"
$cur = [Windows.Forms.Cursor]::Position; $c1 = [Drawing.Bitmap]::new(260, 160); [Drawing.Graphics]::FromImage($c1).CopyFromScreen($cur.X - 40, $cur.Y - 40, 0, 0, $c1.Size); $c1.Save("$shots\picker.png")
Esc $pick; "ПИПЕТКА: Esc закрыл = $((Popup 'пипетка') -eq 0 -and (Popup 'цвет') -eq 0)"
# Клавиши громкости: шаг вниз и сразу назад.
[K]::Press(0xAE); Wait-Ui 350; "ГРОМКОСТЬ С КЛАВИАТУРЫ: своя плашка = $((Popup 'громкость') -ne 0)"; Save-Shot 'toast' 220
[K]::Press(0xAF); Wait-Ui 2200; "ПЛАШКА: сама ушла = $((Popup 'громкость') -eq 0)"
Click ($i[0] + 27); Wait-Ui 500; $start = Popup 'пуск'; $sb = [Windows.Forms.Screen]::PrimaryScreen.Bounds
$bmp = [Drawing.Bitmap]::new(150, 20); $g = [Drawing.Graphics]::FromImage($bmp); $lost = 0; $shots2 = 0
Type-Text $start 't'; Wait-Ui 700 # от первой буквы окно раскрывается, это не мигание
foreach ($c in 'elegram'.ToCharArray()) {
  Type-Text $start $c; Wait-Ui 60
  foreach ($n in 1..4) { # нижняя строка должна стоять на месте в каждом кадре
    $g.CopyFromScreen([int]($sb.Width / 2) - 210, [int]($sb.Height / 2) - 214 + 60 + 7 * 44 + 12, 0, 0, $bmp.Size); $white = 0
    for ($px = 0; $px -lt 150; $px += 1) { for ($py = 4; $py -lt 18; $py += 3) { if ($bmp.GetPixel($px, $py).GetBrightness() -gt 0.7) { $white++ } } }
    $shots2++; if ($white -lt 20) { $lost++ }; Wait-Ui 15 } }
"ПОИСК: строка интернета пропадала в $lost кадрах из $shots2"
Save-Shot 'look-search' 1000
Esc $start; & $exe --quit | Out-Null; [void]$bar.WaitForExit(3000); "ВЫХОД: код $($bar.ExitCode)"
$log = "$data\errors.log"; if (Test-Path $log) { 'ОШИБКИ:'; Get-Content $log -Tail 15 }
