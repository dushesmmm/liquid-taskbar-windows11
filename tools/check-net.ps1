# Проверка списков Wi-Fi и Bluetooth и меню экранов. Около 15 секунд. Ни к чему не подключается.
# Настройки в своей папке, мышь пользователя не трогает. Запускать после сборки.
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot; $shots = "$root\shots"; $data = "$shots\data-net"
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
  [DllImport("user32.dll")] public static extern IntPtr SendMessageW(IntPtr h, uint m, IntPtr w, IntPtr l);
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
function Tap($h, $px, $py, $m = 0x202) { [void][N]::PostMessage($h, $m, [IntPtr]0, [IntPtr](((40 + $py) -shl 16) -bor (40 + $px))) }
function Key($h, $k) { [void][N]::PostMessage($h, 0x100, [IntPtr]$k, [IntPtr]0) }
$i = [N]::Islands($mouse) # график скорости так не проверить: без настоящей мыши Windows сразу шлёт «мышь ушла»
Click ($i[-1] - 160); Wait-Ui 900; $quick = Popup 'быстрые настройки'; Save-Shot 'net-quick' 540
$r = New-Object N+Box; [void][N]::GetWindowRect($mouse, [ref]$r); $q = New-Object N+Box; [void][N]::GetWindowRect($quick, [ref]$q); $bx = $r.L + $i[-1] - 160
function Hit($x, $y) { [int64][N]::SendMessageW($quick, 0x84, [IntPtr]0, [IntPtr][int64](($y -shl 16) -bor ($x -band 0xFFFF))) }
"ТЕНЬ НАД КНОПКОЙ: накрывает её = $($q.B -gt $r.T + 50), пропускает мышь = $((Hit $bx ($r.T + 50)) -eq -1), сама панель ловит = $((Hit $bx ($q.T + 200)) -eq 1)"
Tap $quick 160 42; Wait-Ui 1500; $wifi = Popup 'Wi-Fi'; Save-Shot 'net-wifi' 540
"WI-FI: список открылся = $($wifi -ne 0), панель ушла = $((Popup 'быстрые настройки') -eq 0)"
Tap $wifi 150 400 0x20A; [void][N]::PostMessage($wifi, 0x20A, [IntPtr](-120 * 65536), [IntPtr]0); Wait-Ui 500; Save-Shot 'net-scroll' 540
Tap $wifi 330 28; Wait-Ui 1200; "ОБНОВИТЬ: список на месте = $((Popup 'Wi-Fi') -eq $wifi)"
# Поле пароля: ищем первую незнакомую сеть, набираем и бросаем.
foreach ($n in 1..12) { Key $wifi 0x28 }; Wait-Ui 200; Key $wifi 0x0D; Wait-Ui 400; Type-Text $wifi 'пример-123'; Wait-Ui 300; Save-Shot 'net-password' 540
Key $wifi 0x1B; Wait-Ui 300; "ПАРОЛЬ: Esc убрал поле, список остался = $((Popup 'Wi-Fi') -eq $wifi)"
Tap $wifi 28 28; Wait-Ui 900; $quick = Popup 'быстрые настройки'; "НАЗАД: панель вернулась = $($quick -ne 0 -and (Popup 'Wi-Fi') -eq 0)"
Tap $quick 330 42; Wait-Ui 3500; $bt = Popup 'Bluetooth'; Save-Shot 'net-bluetooth' 540; "BLUETOOTH: список открылся = $($bt -ne 0)"
Tap $bt 28 28; Wait-Ui 900; $quick = Popup 'быстрые настройки'
Tap $quick 50 332; Wait-Ui 500; Save-Shot 'net-displays' 540; "ЭКРАНЫ: меню = $((Popup 'меню') -ne 0), панель осталась = $((Popup 'быстрые настройки') -eq $quick)"
Esc (Popup 'меню'); Esc $quick
# «Работа»: набор свой, выдуманный, ничего не запускаем
function Work { (Get-Saved).Work -join ' ; ' }
Click ($i[-1] - 160); Wait-Ui 900; $quick = Popup 'быстрые настройки'; Tap $quick 310 335 0x205; Wait-Ui 700; $w = Popup 'Работа'
Type-Text $w 'example.com/a'; Wait-Ui 200; Key $w 0x0D; Wait-Ui 300; Tap $w 330 28; Wait-Ui 200; Type-Text $w 'вк'; Key $w 0x0D; Wait-Ui 300
Tap $w 330 28; Wait-Ui 200; Type-Text $w 'калькулятор'; Key $w 0x0D; Wait-Ui 300; Tap $w 330 28; Wait-Ui 200; Type-Text $w 'хром'; Wait-Ui 900; Save-Shot 'work-find' 540; foreach ($n in 1..4) { Type-Text $w "`b" }; Wait-Ui 300; Save-Shot 'work-hint' 540; Type-Text $w 'абвгдчепуха'; Wait-Ui 400; Key $w 0x0D; Wait-Ui 300; Save-Shot 'work-wrong' 540; Key $w 0x1B
"РАБОТА: открылась = $($w -ne 0), набор: $(Work)"
Tap $w 100 81; Wait-Ui 300; Save-Shot 'work' 540; Tap $w 100 131 0x205; Wait-Ui 400; $m = Popup 'меню'; Save-Shot 'work-menu' 540; Key $m 0x28; Key $m 0x0D; Wait-Ui 400; "РАБОТА: первую выключил, вторую поднял: $(Work)"
Tap $w 100 81 0x205; Wait-Ui 400; $m = Popup 'меню'; Key $m 0x26; Key $m 0x0D; Wait-Ui 400; "РАБОТА: удалил верхнюю: $(Work)"
Tap $w 28 28; Wait-Ui 900; $quick = Popup 'быстрые настройки'; "РАБОТА: назад = $($quick -ne 0 -and (Popup 'Работа') -eq 0)"; Esc $quick
"ВСЁ ЗАКРЫТО = $((Popup 'быстрые настройки') -eq 0)"
& $exe --quit | Out-Null; if ($bar.WaitForExit(3000)) { "ВЫХОД: код $($bar.ExitCode)" } else { 'ВЫХОД: завис' }
if (Test-Path "$data\errors.log") { 'ОШИБКИ:'; Get-Content "$data\errors.log" -TotalCount 12 -Encoding UTF8 }
