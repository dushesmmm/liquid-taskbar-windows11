# Снимает настоящий бар: каждый ховер, клик и меню, в shots\real-*.png. С ними сверяем сайт (docs/SITE.md). Около 40 секунд, данные выдуманные (--demo), мышь не трогает. Рассчитано на экран 1920x1080 и масштаб 100%.
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot; $shots = "$root\shots"; $data = "$shots\data-look2"; $exe = "$root\src\bin\Release\net8.0-windows10.0.22621.0\WindowsBar.exe"
New-Item -ItemType Directory -Force $data | Out-Null; Remove-Item "$data\errors.log" -EA SilentlyContinue
'{"WeatherLatitude": 60, "WeatherLongitude": 30, "ShowMusic": true, "ShowLoad": true, "ShowGpu": true, "ShowTokens": true, "ShowWeather": true, "WeatherPlace": "Город", "ClockWeekday": true, "ClockDate": true, "Language": "ru"}' | Set-Content "$data\settings.json" -Encoding UTF8; $env:WINDOWSBAR_DATA = $data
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
  public static string All(IntPtr h) { var r = CreateRectRgn(0,0,0,0); GetWindowRgn(h, r); string o=""; bool was=false; for (int x=0;x<8000;x++){bool n=PtInRegion(r,x,67); if(n!=was)o+=x+" "; was=n;} return o; }
  [DllImport("user32.dll")] public static extern IntPtr GetWindow(IntPtr h, uint c);
  public static int Right(IntPtr h) { var r = CreateRectRgn(0, 0, 0, 0); GetWindowRgn(h, r); int o = 0; for (int x = 0; x < 8000; x++) if (PtInRegion(r, x, 67)) o = x; return o; }
}
"@
function Wait-Ui($ms) { $t = [Diagnostics.Stopwatch]::StartNew(); while ($t.ElapsedMilliseconds -lt $ms) { [Windows.Forms.Application]::DoEvents(); Start-Sleep -Milliseconds 10 } }
function Popup($n) { [R]::FindWindow('WindowsBar.Window', "Бар: $n") }
function Post($h, $m, $x, $y) { [void][R]::PostMessage($h, $m, [IntPtr]0, [IntPtr][int64](([int]$y -shl 16) -bor ([int]$x -band 0xFFFF))) }
function Click($x) { Post $mouse 0x201 $x 67; Wait-Ui 90; Post $mouse 0x202 $x 67 }
function Shot($n) { $s = [Windows.Forms.Screen]::PrimaryScreen.Bounds; $b = [Drawing.Bitmap]::new($s.Width, $s.Height); [Drawing.Graphics]::FromImage($b).CopyFromScreen($s.X, $s.Y, 0, 0, $b.Size); $c = $b.Clone([Drawing.Rectangle]::new(360, 480, 1200, 600), $b.PixelFormat); $c.Save("$shots\real-$n.png") }
function Win { [void][R]::AllowSetForegroundWindow($bar.Id); [void][R]::PostMessage([R]::FindWindow('WindowsBar.Window', 'Бар: ядро'), 0x312, [IntPtr]14, [IntPtr]0); Wait-Ui 900 }
function Seen { [R]::IsWindowVisible($mouse) }

$back = [Windows.Forms.Form]@{ FormBorderStyle = 'None'; StartPosition = 'Manual'; Bounds = [Drawing.Rectangle]::new(300, 400, 1320, 680); BackColor = '#2a4a86'; ShowInTaskbar = $false; TopMost = $true }
$had = @(Get-CimInstance Win32_Process -Filter "Name='WindowsBar.exe'" | Where-Object CommandLine -notmatch '--wallpaper').Count
& $exe --quit | Out-Null; Start-Sleep 1
$back.Show(); [Windows.Forms.Application]::DoEvents()
$bar = Start-Process $exe '--try --demo --theme dark' -PassThru; Wait-Ui 2500
try {
$mouse = Popup 'мышь'; $a = @([R]::All($mouse).Trim() -split ' ' | ForEach-Object { [int]$_ }); "островки: $a"
$n = $a.Count
function Esc { foreach ($k in 'меню','быстрые настройки','погода','календарь','музыка','скорость сети','окна','пуск') { $h = Popup $k; if ($h -ne 0) { [void][R]::PostMessage($h, 0x100, [IntPtr]0x1B, [IntPtr]0) } }; Post $mouse 0x2A3 0 0; Wait-Ui 350 }
function Hov($x, $name, $ms = 900) { Post $mouse 0x200 $x 67; Wait-Ui $ms; Shot $name; Esc }
function Rc($x, $name) { Post $mouse 0x204 $x 67; Wait-Ui 60; Post $mouse 0x205 $x 67; Wait-Ui 600; Shot $name; Esc }
function Lc($x, $name, $ms = 700) { Click $x; Wait-Ui $ms; Shot $name; Esc }
Shot 'bar'
$st = $a[$n - 2]; $cl = $a[$n - 4]; $ld = $a[$n - 6]
Hov ($cl + 22) 'claude-hover'; Hov ($st + 24) 'net-hover' 1800; Hov ($st + 60) 'vol-hover'; Hov ($st + 100) 'wea-hover'; Hov ($ld + 40) 'load-hover'
Hov ($a[2] + 60) 'music-hover'; Hov ($a[0] + 22) 'start-hover'
foreach ($k in 0..2) { Hov ($a[4] + 24 + 40 * $k) "app-hover$k" }
Lc ($cl + 22) 'claude-click'; Rc ($cl + 22) 'claude-right'
Lc ($st + 24) 'net-click'; Rc ($st + 24) 'net-right'
Lc ($st + 60) 'vol-click'; Rc ($st + 60) 'vol-right'
Lc ($st + 100) 'wea-click'; Rc ($st + 100) 'wea-right'
Lc ($a[$n - 1] - 35) 'clock-click'; Rc ($a[$n - 1] - 35) 'clock-right'
Rc ($ld + 40) 'load-right'
Rc ($a[2] + 60) 'music-right'; Rc ($a[0] + 22) 'start-right'; Rc ($a[4] + 24) 'app-right'; 
Lc ($a[0] + 22) 'start-click' 1000
} finally { & $exe --quit | Out-Null; if (-not $bar.WaitForExit(4000)) { 'ЗАВИС'; $bar.Kill() }; $back.Close(); Remove-Item Env:WINDOWSBAR_DATA; Start-Sleep 1; if ($had) { Start-Process "$root\app\WindowsBar.exe" } }
if (Test-Path "$data\errors.log") { Get-Content "$data\errors.log" -TotalCount 8 }
