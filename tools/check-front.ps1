# Win поверх полноэкранного окна и панель уведомлений. Около 20 секунд, данные выдуманные (--demo), чужие окна не трогает.
# Вместо игры - своё окно на весь экран поверх всех. Win не жмём: шлём бару то же сообщение, что приходит от клавиши.
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot; $shots = "$root\shots"; $data = "$shots\data-front"; $exe = "$root\src\bin\Release\net8.0-windows10.0.22621.0\WindowsBar.exe"
New-Item -ItemType Directory -Force $data | Out-Null; Remove-Item "$data\errors.log" -EA SilentlyContinue
'{"WeatherLatitude": 60, "WeatherLongitude": 30, "ShowMusic": false, "Language": "ru"}' | Set-Content "$data\settings.json" -Encoding UTF8; $env:WINDOWSBAR_DATA = $data
Add-Type -AssemblyName System.Windows.Forms, System.Drawing
Add-Type @"
using System; using System.Collections.Generic; using System.Runtime.InteropServices;
public static class R {
  [DllImport("user32.dll")] static extern bool SetProcessDPIAware(); static R() { SetProcessDPIAware(); }
  [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr FindWindow(string c, string t);
  [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern bool PostMessage(IntPtr h, uint m, IntPtr w, IntPtr l);
  [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
  [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
  [DllImport("user32.dll")] public static extern bool AllowSetForegroundWindow(int pid);
  [DllImport("user32.dll")] public static extern void keybd_event(byte k, byte s, uint f, IntPtr e);
  [DllImport("user32.dll")] static extern int GetWindowRgn(IntPtr h, IntPtr r);
  [DllImport("gdi32.dll")] static extern IntPtr CreateRectRgn(int a, int b, int c, int d);
  [DllImport("gdi32.dll")] static extern bool PtInRegion(IntPtr r, int x, int y);
  public static int Right(IntPtr h) { var r = CreateRectRgn(0, 0, 0, 0); GetWindowRgn(h, r); int o = 0; for (int x = 0; x < 8000; x++) if (PtInRegion(r, x, 67)) o = x; return o; }
}
"@
function Wait-Ui($ms) { $t = [Diagnostics.Stopwatch]::StartNew(); while ($t.ElapsedMilliseconds -lt $ms) { [Windows.Forms.Application]::DoEvents(); Start-Sleep -Milliseconds 10 } }
function Popup($n) { [R]::FindWindow('WindowsBar.Window', "Бар: $n") }
function Post($h, $m, $x, $y) { [void][R]::PostMessage($h, $m, [IntPtr]0, [IntPtr][int64](([int]$y -shl 16) -bor ([int]$x -band 0xFFFF))) }
function Click($x) { Post $mouse 0x201 $x 67; Wait-Ui 90; Post $mouse 0x202 $x 67 }
function Shot($n) { $s = [Windows.Forms.Screen]::PrimaryScreen.Bounds; $b = [Drawing.Bitmap]::new($s.Width, $s.Height); [Drawing.Graphics]::FromImage($b).CopyFromScreen($s.X, $s.Y, 0, 0, $b.Size); $b.Save("$shots\front-$n.png") }
function Win { [void][R]::AllowSetForegroundWindow($bar.Id); [void][R]::PostMessage([R]::FindWindow('WindowsBar.Window', 'Бар: ядро'), 0x312, [IntPtr]14, [IntPtr]0); Wait-Ui 900 }
function Seen { [R]::IsWindowVisible($mouse) }
& $exe --quit | Out-Null; Start-Sleep 1
$bar = Start-Process $exe '--try --demo --theme dark' -PassThru; Wait-Ui 2000
$mouse = Popup 'мышь'; $end = [R]::Right($mouse); $wifi = $end - 24 - 60 - 70 - 32
function Tap($h, $x, $y) { Post $h 0x202 (40 + $x) (40 + $y); Wait-Ui 700 }
[R]::keybd_event(0, 0, 0, [IntPtr]0); [void][R]::AllowSetForegroundWindow($bar.Id); Click $wifi; Wait-Ui 900; $q = Popup 'быстрые настройки'; Shot 'quick'
Tap $q (14 + 40 + 18) 386; $p = Popup 'уведомления'; "УВЕДОМЛЕНИЯ: открылись = $($p -ne 0), быстрые настройки ушли = $((Popup 'быстрые настройки') -eq 0)"; Shot 'notices'
Tap $p (352 - 14 - 16) (56 + 18); Shot 'removed'; "КРЕСТИК: панель осталась = $((Popup 'уведомления') -eq $p)"
function Drag($h, $y, $to) { Post $h 0x201 (40 + 100) (40 + $y); for ($x = 0; $x -le [Math]::Abs($to); $x += 15) { Post $h 0x200 (40 + 100 + $x * [Math]::Sign($to)) (40 + $y); Wait-Ui 12 }; Wait-Ui 120 }
Drag $p 100 60; Post $p 0x202 200 140; Wait-Ui 500; Shot 'back'; Drag $p 100 135; Shot 'swipe'; Post $p 0x202 275 140; Wait-Ui 700; Shot 'swiped'; "СМАХНУЛ: панель осталась = $((Popup 'уведомления') -eq $p), смотри front-back, front-swipe и front-swiped"
Tap $p 28 28; $q = Popup 'быстрые настройки'; "НАЗАД: вернулись в быстрые настройки = $($q -ne 0 -and (Popup 'уведомления') -eq 0)"
[void][R]::PostMessage($q, 0x100, [IntPtr]0x1B, [IntPtr]0); $t = [Diagnostics.Stopwatch]::StartNew(); Wait-Ui 50; Shot 'leaving'; while ((Popup 'быстрые настройки') -ne 0 -and $t.ElapsedMilliseconds -lt 2000) { Wait-Ui 10 }; "УХОДИТ ПЛАВНО: окно закрылось через $($t.ElapsedMilliseconds) мс вместе со снимком"; Wait-Ui 300
$s = [Windows.Forms.Screen]::PrimaryScreen.Bounds
$game = [Windows.Forms.Form]@{ Text = 'Проверка игры'; FormBorderStyle = 'None'; StartPosition = 'Manual'; Bounds = $s; BackColor = '#274060'; TopMost = $true }
$game.Show(); [R]::keybd_event(0, 0, 0, [IntPtr]0); $game.Activate(); Wait-Ui 1600
"ИГРА: впереди = $([R]::GetForegroundWindow() -eq $game.Handle), бар спрятан = $(-not (Seen))"
Win; "WIN: бар виден = $(Seen), «Пуск» открыт = $((Popup 'пуск') -ne 0)"; Shot 'win'
Click $wifi; Wait-Ui 900; "WI-FI: быстрые настройки = $((Popup 'быстрые настройки') -ne 0), «Пуск» закрыт = $((Popup 'пуск') -eq 0), бар виден = $(Seen)"; Shot 'wifi'
Wait-Ui 5000; "ЧЕРЕЗ 5 СЕКУНД С ОТКРЫТОЙ ПАНЕЛЬЮ: панель открыта = $((Popup 'быстрые настройки') -ne 0), бар виден = $(Seen)"
$q = Popup 'быстрые настройки'; if ($q -ne 0) { [void][R]::PostMessage($q, 0x100, [IntPtr]0x1B, [IntPtr]0) }; Wait-Ui 1700
"ESC: игра впереди = $([R]::GetForegroundWindow() -eq $game.Handle), бар спрятан = $(-not (Seen))"
Win; $on = Seen; Win; Wait-Ui 900; "WIN ДВАЖДЫ: показал = $on, спрятал = $(-not (Seen))"
$game.Close(); Wait-Ui 1600; "ИГРУ ЗАКРЫЛИ: бар виден = $(Seen)"
& $exe --quit | Out-Null; if (-not $bar.WaitForExit(4000)) { 'ЗАВИС'; $bar.Kill() }
if (Test-Path "$data\errors.log") { 'ОШИБКИ:'; Get-Content "$data\errors.log" -TotalCount 12 -Encoding UTF8 } else { 'ОШИБОК НЕТ' }
