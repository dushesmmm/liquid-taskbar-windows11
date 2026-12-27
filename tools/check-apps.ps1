# Проверка программ на баре: метка, клик, список окон, меню, календарь, перетаскивание, громкость. Около 20 секунд.
# Мышь пользователя не трогает: сообщения идут прямо в окно бара. Настройки берёт из своей папки.
# Запускать после check.ps1, он собирает.
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot; $shots = "$root\shots"; $data = "$shots\data-apps"
$exe = "$root\src\bin\Release\net8.0-windows10.0.22621.0\WindowsBar.exe"
Remove-Item "$data\settings.json" -ErrorAction SilentlyContinue
$env:WINDOWSBAR_DATA = $data
Add-Type -AssemblyName System.Windows.Forms, System.Drawing
Add-Type @'
using System; using System.Runtime.InteropServices;
public static class N {
  public struct Box { public int L, T, R, B; }
  [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr FindWindow(string c, string t);
  [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out Box r);
  [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr h, uint m, IntPtr w, IntPtr l);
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
$i0 = [N]::Islands($mouse)
"ОСТРОВКОВ: $($i0.Count / 2). ЗАКРЕПЛЕНО: $(Get-Pins)"

$f = [Windows.Forms.Form]::new(); $f.Text = 'Проверка бара'; $f.Width = 300; $f.Height = 200; $f.Show(); Wait-Ui 1300
$i1 = [N]::Islands($mouse)
"ЦЕНТР: программы сдвинуты от середины экрана на $(($i1[4] + $i1[5]) / 2 - [Windows.Forms.Screen]::PrimaryScreen.Bounds.Width / 2) точек"
"НОВОЕ ОКНО: программы заняли на $(($i1[5] - $i1[4]) - ($i0[5] - $i0[4])) точек больше"
Save-Shot 'apps' 90
# Своя программа последняя, если только PowerShell не был открыт раньше.
$x = $i1[5] - 7 - 23
$f.WindowState = 'Minimized'; Wait-Ui 400
Click $x; Wait-Ui 600; $back = $f.WindowState; $front = [N]::GetForegroundWindow() -eq $f.Handle
Click $x; Wait-Ui 600
"КЛИК: вернул свёрнутое = $($back -eq 'Normal'), было впереди = $front, второй клик свернул = $($f.WindowState -eq 'Minimized')"
$f2 = [Windows.Forms.Form]::new(); $f2.Text = 'Второе окно'; $f2.Width = 300; $f2.Height = 200; $f2.Show(); Wait-Ui 1200
Post 0x2A3 0 0; Wait-Ui 50; Post 0x200 $x $cy; $hov = $false; foreach ($t in 1..45) { Wait-Ui 20; if ((Popup 'окна') -ne 0) { $hov = $true; Wait-Ui 60; break } }; Save-Shot 'windows' 330; Wait-Ui 700
"НАВЕДЕНИЕ: показало окна = $(if ($hov) { $true } else { "не проверено, настоящей мыши над баром нет" }), мышь не рядом - закрылось = $((Popup 'окна') -eq 0)"
Click $x; Wait-Ui 400; $one = (Popup 'окна') -ne 0; Click $x; Wait-Ui 300
"ДВА ОКНА: клик открыл превью = $one, повторный закрыл = $((Popup 'окна') -eq 0)"
# Подглядывание: стрелка выбирает окно, на экране остаётся только оно.
$f.WindowState = 'Normal'; $f.BackColor = 'Magenta'; $f2.BackColor = 'Lime'; $f.SetDesktopLocation(60, 60); $f2.SetDesktopLocation(460, 60); Wait-Ui 300
function Seen { $b = [Drawing.Bitmap]::new(800, 300); [Drawing.Graphics]::FromImage($b).CopyFromScreen($f.Left, $f.Top, 0, 0, $b.Size)
  "$($b.GetPixel(150, 120).ToArgb() -eq [Drawing.Color]::Magenta.ToArgb())/$($b.GetPixel(550, 120).ToArgb() -eq [Drawing.Color]::Lime.ToArgb())" }
$f.TopMost = $true; $f2.TopMost = $true; Wait-Ui 200; $s0 = Seen; if ($s0 -ne 'True/True') { 'ВНИМАНИЕ: тестовые окна чем-то закрыты, подглядывание не считается' }; Click $x; Wait-Ui 400; $m = Popup 'окна'; $s = foreach ($k in 0x25, 0x27) { [void][N]::PostMessage($m, 0x100, [IntPtr]$k, [IntPtr]0); Wait-Ui 900; Seen }
Esc $m; Wait-Ui 500
"ПОДГЛЯДЫВАНИЕ: видно по одному окну = $((($s | Sort-Object) -join ' ') -eq 'False/True True/False'), после Esc как было = $((Seen) -eq $s0) ($s)"
$f.TopMost = $false; $f2.TopMost = $false
Click $x; Wait-Ui 400; $m = Popup 'окна'
$held = [N]::GetForegroundWindow() -eq $m
foreach ($k in 0x27, 0x0D) { [void][N]::PostMessage($m, 0x100, [IntPtr]$k, [IntPtr]0) }; Wait-Ui 600
$fg = [N]::GetForegroundWindow()
if ($held) { "ВЫБОР ИЗ СПИСКА: наше окно впереди = $($fg -eq $f.Handle -or $fg -eq $f2.Handle)" }
else { 'ВЫБОР ИЗ СПИСКА: не проверено, Windows не дала фокус (пользователь работает в другом окне)' }
$f.Close(); $f2.Close(); Wait-Ui 1200
$i2 = [N]::Islands($mouse); "ОКНА ЗАКРЫТЫ: ширина как была = $(($i2[5] - $i2[4]) -eq ($i0[5] - $i0[4]))"

# Меню Проводника и Chrome: у каждого своё.
$n = 0
foreach ($name in 'explorer', 'chrome') {
  $x = $i2[4] + 7 + 46 * $(if ($name -eq 'chrome') { 2 } else { 0 }) + 23
  Post 0x200 $x $cy; Wait-Ui 480; Save-Shot "windows-$name" 330
  Click $x 0x204; Wait-Ui 500; Save-Shot "menu-$name" 700; Esc (Popup 'меню')
}
Click ($i2[-1] - 40); Wait-Ui 400; $cal = Popup 'календарь'; Save-Shot 'calendar' 460
"КАЛЕНДАРЬ: открылся = $($cal -ne 0)"; Esc $cal
"КАЛЕНДАРЬ: Esc закрыл = $((Popup 'календарь') -eq 0)"
Click ($i2[-1] - 40) 0x204; Wait-Ui 450; $m = Popup 'меню'; Save-Shot 'menu-clock' 330
foreach ($k in 0x28, 0x0D) { [void][N]::PostMessage($m, 0x100, [IntPtr]$k, [IntPtr]0) }; Wait-Ui 400; Save-Shot 'seconds' 90
"ЧАСЫ: секунды включились = $((Get-Content "$data\settings.json" -Raw -Encoding UTF8 | ConvertFrom-Json).ClockSeconds)"
Click ($i2[7] - 30); Wait-Ui 500; Save-Shot 'claude' 330; Esc (Popup 'меню')
Click ($i2[0] + 27) 0x204; Wait-Ui 500; Save-Shot 'menu-bar' 520; Esc (Popup 'меню')

$x = $i2[4] + 7 + 23
Post 0x201 $x $cy; foreach ($d in 10, 25, 40, 52) { Post 0x200 ($x + $d) $cy; Wait-Ui 30 }; Post 0x202 ($x + 52) $cy; Wait-Ui 400
"ПЕРЕТАЩИЛИ первую вправо: $(Get-Pins)"

# Музыку перетаскиваем за программы, потом пробуем утащить «Пуск».
$x = $i2[2] + 60; $to = [int](($i2[4] + $i2[5]) / 2) - $x + 60
Post 0x201 $x $cy; foreach ($k in 1..6) { Post 0x200 ($x + $to * $k / 6) $cy; Wait-Ui 30 }; Save-Shot 'drag' 90; Post 0x202 ($x + $to) $cy; Wait-Ui 500
Save-Shot 'dropped' 90
Post 0x201 ($i2[0] + 27) $cy; Post 0x200 ($i2[0] + 400) $cy; Wait-Ui 60; Post 0x202 ($i2[0] + 400) $cy; Wait-Ui 400
"БЛОКИ: $((Get-Content "$data\settings.json" -Raw -Encoding UTF8 | ConvertFrom-Json).Blocks -join ', ')"
$i2 = [N]::Islands($mouse)

# Громкость: шаг вниз и сразу назад.
$r = New-Object N+Box; [void][N]::GetWindowRect($mouse, [ref]$r)
$vx = $i2[-1] - 7 - 78 - 18
function Wheel($d) { [void][N]::PostMessage($mouse, 0x20A, [IntPtr][int64]([int]$d -shl 16), [IntPtr][int64]((($r.T + $cy) -shl 16) -bor (($r.L + $vx) -band 0xFFFF))) }
Wheel -120; Wait-Ui 400; Save-Shot 'volume' 90; Wheel 120; Wait-Ui 300
& $exe --quit | Out-Null; [void]$bar.WaitForExit(3000)
"ВЫХОД: код $($bar.ExitCode)"
$log = "$data\errors.log"; if (Test-Path $log) { 'ОШИБКИ:'; Get-Content $log -Tail 15 }
