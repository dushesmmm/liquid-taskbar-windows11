# Проверка «Пуска»: открытие, сетка, поиск, Enter, Esc, бар без стекла. Около 20 секунд.
# Клавиши шлёт прямо в окно «Пуска», буфер обмена и чужие окна не трогает. Запускать после сборки.
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot; $shots = "$root\shots"; $data = "$shots\data-start"
$exe = "$root\src\bin\Release\net8.0-windows10.0.22621.0\WindowsBar.exe"
New-Item -ItemType Directory -Force $data | Out-Null
Remove-Item "$data\*.json", "$data\errors.log", "$shots\probe-done.txt" -ErrorAction SilentlyContinue
# Погода выдуманного места, чтобы увидеть её в блоке с часами.
'{"WeatherLatitude": 60, "WeatherLongitude": 30, "ShowMusic": false}' | Set-Content "$data\settings.json" -Encoding UTF8
# По этому файлу проверяем, что Enter открывает найденное.
"@echo ok> ""$shots\probe-done.txt""" | Set-Content "$shots\qzxprobe.cmd" -Encoding ASCII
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

function Type-Text($h, $s) { foreach ($c in $s.ToCharArray()) { [void][N]::PostMessage($h, 0x102, [IntPtr][int]$c, [IntPtr]0) } }
function Clear-Text($h) { [void][N]::PostMessage($h, 0x102, [IntPtr]1, [IntPtr]0); [void][N]::PostMessage($h, 0x102, [IntPtr]8, [IntPtr]0) }
function Save-Start($n) { $b = [Drawing.Bitmap]::new(660, 560); $a = [Windows.Forms.Screen]::PrimaryScreen; $g = [Drawing.Graphics]::FromImage($b)
  $r = New-Object N+Box; [void][N]::GetWindowRect($start, [ref]$r); $g.CopyFromScreen($r.L, $r.T, 0, 0, $b.Size); $b.Save("$shots\start-$n.png") }
$t = [Diagnostics.Stopwatch]::StartNew() # закреплённое из родного «Пуска» читается в фоне
while (-not (Get-Content "$data\settings.json" -Raw -Encoding UTF8 | ConvertFrom-Json).StartPins -and $t.ElapsedMilliseconds -lt 12000) { Wait-Ui 200 }
"СЕТКА за $($t.ElapsedMilliseconds) мс: $(((Get-Content "$data\settings.json" -Raw -Encoding UTF8 | ConvertFrom-Json).StartPins | ForEach-Object Name) -join ', ')"; Wait-Ui 600
$i = [N]::Islands($mouse); $x = $i[0] + 27
$t = [Diagnostics.Stopwatch]::StartNew(); Click $x
while ((Popup 'пуск') -eq 0 -and $t.ElapsedMilliseconds -lt 2000) { Start-Sleep -Milliseconds 2 }
$start = Popup 'пуск'; $rows = [Math]::Ceiling((Get-Content "$data\settings.json" -Raw -Encoding UTF8 | ConvertFrom-Json).StartPins.Count / 6)
$drop = [int]((428 - 66 - 100 * $rows) / 2) # сетка ниже полного окна, она посередине
"ПУСК: открылся = $($start -ne 0) за $($t.ElapsedMilliseconds) мс"
if ($start -eq 0) { & $exe --quit; exit 1 }
Wait-Ui 500; Save-Start 'grid'
$r = New-Object N+Box; [void][N]::GetWindowRect($start, [ref]$r); $sb = [Windows.Forms.Screen]::PrimaryScreen.Bounds
"ЦЕНТР: окно сдвинуто от середины экрана на $(($r.L + $r.R - $sb.Left - $sb.Right) / 2) и $(($r.T + $r.B - $sb.Top - $sb.Bottom) / 2) точек"
$q = @{ layout = 'еудупкфь'; sum = '200+10%'; page = 'звук'; app = 'хром' }
foreach ($k in $q.Keys) { Clear-Text $start; Type-Text $start $q[$k]; Wait-Ui 600; Save-Start $k }
Clear-Text $start; Wait-Ui 100
[void][N]::PostMessage($start, 0x202, [IntPtr]0, [IntPtr](((40 + 30 + $drop) -shl 16) -bor (40 + 526))); Wait-Ui 400; Save-Shot 'restart' 800; Esc (Popup 'меню')
Click $x; Wait-Ui 300
Click $x; Wait-Ui 300; "ПОВТОРНЫЙ КЛИК: закрыл = $((Popup 'пуск') -eq 0)"
Click $x; Wait-Ui 300; $start = Popup 'пуск'; Esc $start; "ESC: закрыл = $((Popup 'пуск') -eq 0)"
Click $x; Wait-Ui 300; $start = Popup 'пуск'
Type-Text $start 'qzxprobe'; [void][N]::PostMessage($start, 0x100, [IntPtr]0x0D, [IntPtr]0) # Enter раньше, чем нашлись файлы
$t.Restart(); while (-not (Test-Path "$shots\probe-done.txt") -and $t.ElapsedMilliseconds -lt 4000) { Wait-Ui 50 }
"ENTER: открыл найденный файл = $(Test-Path "$shots\probe-done.txt"), «Пуск» закрылся = $((Popup 'пуск') -eq 0)"
Click ($i[-1] - 40); Wait-Ui 400; Esc (Popup 'календарь')
Save-Shot 'bar-weather' 90
$bar.Refresh(); "ПАМЯТЬ: $([int]($bar.PrivateMemorySize64 / 1MB)) МБ своей, $([int]($bar.WorkingSet64 / 1MB)) МБ рабочий набор"
& $exe --quit | Out-Null; [void]$bar.WaitForExit(3000); "ВЫХОД: код $($bar.ExitCode)"

$j = Get-Content "$data\settings.json" -Raw -Encoding UTF8 | ConvertFrom-Json; $j.ShowGlass = $false
$j | ConvertTo-Json -Depth 5 | Set-Content "$data\settings.json" -Encoding UTF8
$bar = Start-Process $exe '--try --theme dark' -PassThru; Wait-Ui 2500; Save-Shot 'bar-bare' 90
& $exe --quit | Out-Null; [void]$bar.WaitForExit(3000); "БЕЗ СТЕКЛА: код $($bar.ExitCode)"
Remove-Item "$shots\qzxprobe.cmd", "$shots\probe-done.txt" -ErrorAction SilentlyContinue
$log = "$data\errors.log"; if (Test-Path $log) { 'ОШИБКИ:'; Get-Content $log -Tail 15 }
