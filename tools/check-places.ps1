# Живые обои на любой раскладке мониторов: главный слева, справа, посередине, три в ряд, разная высота, перестановка на ходу. Около 50 секунд.
# Мониторы выдуманные: окна обоев ложатся в невидимое окно за краем экрана. Обои пользователя закрываются и потом запускаются снова. Картинка: shots\places.png
# -Rooms - вместо этого «Винил» и «Шесть дисков» со стеной на соседнем, главный 16:9, 4:3 и боком. Около 40 секунд
param([string]$User = "$PSScriptRoot\..\app\WindowsBar.exe", [switch]$Rooms)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot; $shots = "$root\shots"; $data = "$shots\data-places"
$exe = "$root\src\bin\Release\net8.0-windows10.0.22621.0\WindowsBar.exe"
New-Item -ItemType Directory -Force $data | Out-Null; Remove-Item "$data\errors.log" -ErrorAction SilentlyContinue
Add-Type -AssemblyName System.Drawing, System.Windows.Forms
Add-Type -ReferencedAssemblies System.Drawing, System.Windows.Forms @'
using System; using System.Collections.Generic; using System.Drawing; using System.Drawing.Imaging; using System.Runtime.InteropServices; using System.Windows.Forms;
public class Host : NativeWindow {
  public struct Box { public int L, T, R, B; }
  [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
  [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindowEx(IntPtr p, IntPtr a, string c, string t);
  [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out Box r);
  [DllImport("user32.dll")] static extern bool PrintWindow(IntPtr h, IntPtr dc, uint f);
  [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr a, int x, int y, int w, int t, uint f);
  static Host() { SetProcessDPIAware(); }
  public Host(int w, int h) { CreateHandle(new CreateParams { Style = unchecked((int)0x90000000), ExStyle = 0x08000080, X = 0, Y = -h - 3000, Width = w, Height = h }); }
  public List<IntPtr> Kids() { var o = new List<IntPtr>(); var h = IntPtr.Zero; while ((h = FindWindowEx(Handle, h, null, "WindowsBar.Wallpaper")) != IntPtr.Zero) o.Add(h); return o; }
  public Rectangle Where(IntPtr k) { Box r, p; GetWindowRect(k, out r); GetWindowRect(Handle, out p); return new Rectangle(r.L - p.L, r.T - p.T, r.R - r.L, r.B - r.T); }
  // Сдвинуть окно обоев, как это делает проводник.
  public void Push(IntPtr k, int x) { SetWindowPos(k, IntPtr.Zero, x, 0, 0, 0, 0x15); }
  public Bitmap Shot(int w, int h) {
    var all = new Bitmap(w, h, PixelFormat.Format32bppArgb);
    using (var G = Graphics.FromImage(all)) { G.Clear(Color.Magenta);
      foreach (var k in Kids()) { var r = Where(k); using (var b = new Bitmap(r.Width, r.Height, PixelFormat.Format32bppRgb)) { using (var g = Graphics.FromImage(b)) { var dc = g.GetHdc(); PrintWindow(k, dc, 2); g.ReleaseHdc(dc); } G.DrawImageUnscaled(b, r.X, r.Y); } } }
    return all; }
  // Насколько отличаются столбцы по обе стороны линии x и соседние столбцы рядом с ней.
  public static double[] Seam(Bitmap b, int x, int top, int bottom) { double s = 0, n = 0; int c = 0;
    for (int y = top + 40; y < bottom - 40; y += 6, c++) { s += D(b.GetPixel(x - 1, y), b.GetPixel(x, y)); n += D(b.GetPixel(x - 2, y), b.GetPixel(x - 1, y)) / 2 + D(b.GetPixel(x, y), b.GetPixel(x + 1, y)) / 2; }
    return new[] { s / c, n / c }; }
  static double D(Color x, Color y) { return (Math.Abs(x.R - y.R) + Math.Abs(x.G - y.G) + Math.Abs(x.B - y.B)) / 3.0; }
}
'@
function Wait-Ui($ms) { $t = [Diagnostics.Stopwatch]::StartNew(); while ($t.ElapsedMilliseconds -lt $ms) { [Windows.Forms.Application]::DoEvents(); Start-Sleep -Milliseconds 10 } }
# Движение выключено: иначе между снимками соседних мониторов картина успевает сдвинуться.
function Set-Look($scene) { [IO.File]::WriteAllText("$data\settings.json", (@{ Wallpaper = $true; Language = 'ru'; WallScene = $scene; WallScreens = 2; WallPlateOn = 0; WallMotion = 2 } | ConvertTo-Json))
  $e = $null; if ([Threading.EventWaitHandle]::TryOpenExisting('Local\WindowsBar.Wallpaper.Look', [ref]$e)) { [void]$e.Set(); $e.Dispose() } }
function Set-Places($p) { [IO.File]::WriteAllLines("$data\demo-screens.txt", [string[]]$p) }
$sheet = New-Object Collections.Generic.List[object]
function Test($name, $places) {
  $r = @($places | ForEach-Object { , [int[]]($_ -split ' ') }); $x0 = ($r | ForEach-Object { $_[0] } | Measure-Object -Minimum).Minimum; $y0 = ($r | ForEach-Object { $_[1] } | Measure-Object -Minimum).Minimum
  $w = ($r | ForEach-Object { $_[0] + $_[2] } | Measure-Object -Maximum).Maximum - $x0; $h = ($r | ForEach-Object { $_[1] + $_[3] } | Measure-Object -Maximum).Maximum - $y0
  $b = $hostWindow.Shot($w, $h); $said = @()
  foreach ($a in $r) { foreach ($c in $r) { if ($a[0] + $a[2] -eq $c[0]) { $t = [math]::Max($a[1], $c[1]); $d = [math]::Min($a[1] + $a[3], $c[1] + $c[3]); if ($d - $t -gt 100) { $s = [Host]::Seam($b, $c[0] - $x0, $t - $y0, $d - $y0); $said += '{0:0.0} (рядом {1:0.0})' -f $s[0], $s[1] } } } }
  $right = @($r | Where-Object { $q = $_; $hostWindow.Kids() | Where-Object { $k = $hostWindow.Where($_); $k.X -eq $q[0] - $x0 -and $k.Y -eq $q[1] - $y0 -and $k.Width -eq $q[2] -and $k.Height -eq $q[3] } }).Count
  "$($name): на месте $right из $($r.Count), стыки $($said -join ', ')"; $sheet.Add($b) }

$had = @(Get-CimInstance Win32_Process -Filter "Name='WindowsBar.exe'" | Where-Object CommandLine -match '--wallpaper').Count -gt 0
& $exe --wallpaper-quit | Out-Null; Start-Sleep 1
$hostWindow = New-Object Host 6400, 2000; $old = $env:WINDOWSBAR_DATA; $env:WINDOWSBAR_DATA = $data; $env:WINDOWSBAR_DEMO_WALL = "$([long]$hostWindow.Handle)"
$left = '0 0 1920 1080', '1920 0 1920 1080'; $three = '0 0 1920 1080', '1920 0 1920 1080', '3840 0 1920 1080'
Set-Look 1; Set-Places $left; $wall = Start-Process $exe '--wallpaper --demo' -PassThru
try {
  if ($Rooms) {
    foreach ($s in 11, 10) { Set-Look $s; foreach ($c in @(@('16:9', $left), @('4:3', @('0 0 1600 1200', '1600 0 1920 1200')), @('4:3 СПРАВА', @('-1920 0 1920 1200', '0 0 1600 1200')), @('БОКОМ', @('0 0 1080 1920', '1080 0 1920 1920')))) { Set-Places $c[1]; Wait-Ui 4500; Test "КОМНАТА $s, ГЛАВНЫЙ $($c[0])" $c[1] } }
    } else {
  Wait-Ui 3500; Test 'ГЛАВНЫЙ СЛЕВА' $left
  # Дальше раскладку меняем на ходу, обои встают заново сами.
  foreach ($c in @(@('ГЛАВНЫЙ СПРАВА', @('-1920 0 1920 1080', '0 0 1920 1080')), @('ТРИ, ГЛАВНЫЙ ПОСЕРЕДИНЕ', @('-1920 0 1920 1080', '0 0 1920 1080', '1920 0 1920 1080')),
    @('ТРИ РАЗНЫХ, ОДИН БОКОМ', @('-1080 -300 1080 1920', '0 0 2560 1440', '2560 200 1920 1080')), @('ТРИ, ГЛАВНЫЙ СЛЕВА', $three))) { Set-Places $c[1]; Wait-Ui 4500; Test $c[0] $c[1] }
  $k = $hostWindow.Kids()[0]; $hostWindow.Push($k, 700); Wait-Ui 1500; Test 'ОКНО СДВИНУЛИ, ВЕРНУЛОСЬ' $three
  foreach ($s in 0, 2, 3, 4, 5, 6, 7, 8) { Set-Look $s; Wait-Ui 2300; Test "ТРИ, ФОН $s" $three }
  }
  "ЖИВ: $(-not $wall.HasExited)"
} finally {
  & $exe --wallpaper-quit | Out-Null; [void]$wall.WaitForExit(5000); $env:WINDOWSBAR_DATA = $old; $env:WINDOWSBAR_DEMO_WALL = $null
  if ($had) { Start-Process $User '--wallpaper' }
}
$h = 200; $b = New-Object Drawing.Bitmap 2180, ([math]::Ceiling($sheet.Count / 2) * ($h + 8)); $g = [Drawing.Graphics]::FromImage($b); $g.InterpolationMode = 'HighQualityBicubic'
for ($i = 0; $i -lt $sheet.Count; $i++) { $p = $sheet[$i]; $k = [math]::Min($h / $p.Height, 1080 / $p.Width); $g.DrawImage($p, [int](($i % 2) * 1095), [int]([math]::Floor($i / 2) * ($h + 8)), [int]($p.Width * $k), [int]($p.Height * $k)) }
$b.Save("$shots\places.png"); "ОШИБКИ: $(if (Test-Path "$data\errors.log") { Get-Content "$data\errors.log" -Raw } else { 'нет' })"
