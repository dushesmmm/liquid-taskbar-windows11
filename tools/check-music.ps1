# Панель песни по наведению на обложку: кнопки, перемотка. Около 10 секунд, плеер выдуманный (--demo), мышь пользователя не трогает.
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot; $shots = "$root\shots"; $data = "$shots\data-music"; $exe = "$root\src\bin\Release\net8.0-windows10.0.22621.0\WindowsBar.exe"
New-Item -ItemType Directory -Force $data | Out-Null; Remove-Item "$data\errors.log" -EA SilentlyContinue
'{"WeatherLatitude": 60, "WeatherLongitude": 30, "ShowMusic": true, "Language": "ru"}' | Set-Content "$data\settings.json" -Encoding UTF8; $env:WINDOWSBAR_DATA = $data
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
  public static int Left(IntPtr h, int n) { var r = CreateRectRgn(0, 0, 0, 0); GetWindowRgn(h, r); bool was = false; for (int x = 0; x < 8000; x++) { bool now = PtInRegion(r, x, 67); if (now && !was && n-- == 0) return x; was = now; } return 0; }
  public static int Right(IntPtr h) { var r = CreateRectRgn(0, 0, 0, 0); GetWindowRgn(h, r); int o = 0; for (int x = 0; x < 8000; x++) if (PtInRegion(r, x, 67)) o = x; return o; }
}
"@
function Wait-Ui($ms) { $t = [Diagnostics.Stopwatch]::StartNew(); while ($t.ElapsedMilliseconds -lt $ms) { [Windows.Forms.Application]::DoEvents(); Start-Sleep -Milliseconds 10 } }
function Popup($n) { [R]::FindWindow('WindowsBar.Window', "Бар: $n") }
function Post($h, $m, $x, $y) { [void][R]::PostMessage($h, $m, [IntPtr]0, [IntPtr][int64](([int]$y -shl 16) -bor ([int]$x -band 0xFFFF))) }
function Click($x) { Post $mouse 0x201 $x 67; Wait-Ui 90; Post $mouse 0x202 $x 67 }
function Shot($n) { $s = [Windows.Forms.Screen]::PrimaryScreen.Bounds; $b = [Drawing.Bitmap]::new($s.Width, $s.Height); [Drawing.Graphics]::FromImage($b).CopyFromScreen($s.X, $s.Y, 0, 0, $b.Size); $b.Save("$shots\music-$n.png") }
function Win { [void][R]::AllowSetForegroundWindow($bar.Id); [void][R]::PostMessage([R]::FindWindow('WindowsBar.Window', 'Бар: ядро'), 0x312, [IntPtr]14, [IntPtr]0); Wait-Ui 900 }
function Seen { [R]::IsWindowVisible($mouse) }
& $exe --quit | Out-Null; Start-Sleep 1
$bar = Start-Process $exe '--try --demo --theme dark' -PassThru; Wait-Ui 2000
$mouse = Popup 'мышь'; $x = [R]::Left($mouse, 1) + 60
function Song { (Get-Content "$data\demo.txt" -EA SilentlyContinue) }
function Tap($x, $y) { Post $p 0x202 (40 + $x) (40 + $y); Wait-Ui 450 }
Post $mouse 0x200 $x 67; Wait-Ui 800; $p = Popup 'музыка'; "НАВЕЛИ НА ОБЛОЖКУ: панель = $($p -ne 0), фокус не взяла = $([R]::GetForegroundWindow() -ne $p)"; Shot 'open'
if ($p -ne 0) {
  $y = 14 + 72 + 16 + 32 + 22; $mid = 164
  foreach ($m in 'обычное', 'умное', 'выключено') { Tap ($mid - 104) $y; Wait-Ui 300; Shot "shuffle-$m" }
  Tap ($mid + 52) $y; "СЛЕДУЮЩИЙ: $(Song)"; Tap ($mid - 52) $y; "ПРЕДЫДУЩИЙ: $(Song)"; Tap $mid $y; "ПАУЗА: $(Song)"; Shot 'paused'; Tap $mid $y; "ИГРАТЬ: $(Song)"
  Post $p 0x201 (40 + 239) (40 + 105); Post $p 0x202 (40 + 239) (40 + 105); Wait-Ui 1200; Shot 'seek'
  Post $p 0x201 (40 + 90) (40 + 201); Post $p 0x202 (40 + 90) (40 + 201); Wait-Ui 300; Shot 'volume'
   [void][R]::PostMessage($p, 0x100, [IntPtr]0x1B, [IntPtr]0); Wait-Ui 400; "ESC: закрылась = $((Popup 'музыка') -eq 0)"
}
& $exe --quit | Out-Null; if (-not $bar.WaitForExit(4000)) { 'ЗАВИС'; $bar.Kill() }
if (Test-Path "$data\errors.log") { 'ОШИБКИ:'; Get-Content "$data\errors.log" -TotalCount 12 -Encoding UTF8 } else { 'ОШИБОК НЕТ' }
