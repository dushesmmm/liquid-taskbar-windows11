# Обои на мониторах другой формы: все фоны на 4:3, 5:4, 21:9, 32:9 и стоящем боком, вместе с плашкой и словами. Около минуты.
# Мониторы выдуманные, окно за краем экрана, обои пользователя работают дальше. Картинки: shots\shape-<форма>.png, крупно shots\shape-<форма>-<фон>.png
# Без ключей запускает все формы, по две сразу. -Shape 4x3 - одну. -Rooms - только «Винил» и «Шесть дисков», 25 секунд.
param([string]$Shape = '', [int]$Layout = 0, [switch]$Rooms, [int]$Hour = 22)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot; $shots = "$root\shots"; $exe = "$root\src\bin\Release\net8.0-windows10.0.22621.0\WindowsBar.exe"
$all = [ordered]@{ '4x3' = 1600, 1200; '5x4' = 1280, 1024; '21x9' = 3440, 1440; '32x9' = 5120, 1440; 'tall' = 1080, 1920; '4x3small' = 1024, 768 }
if (-not $Shape) {
  $left = [Collections.Queue]::new(@($all.Keys)); $run = @()
  while ($left.Count -or $run) { while ($run.Count -lt 2 -and $left.Count) { $run += Start-Process powershell "-NoProfile -ExecutionPolicy Bypass -File `"$PSCommandPath`" -Shape $($left.Dequeue()) -Layout $Layout -Hour $Hour$(if ($Rooms) { ' -Rooms' })" -PassThru -NoNewWindow }; Start-Sleep -Milliseconds 200; $run = @($run | Where-Object { -not $_.HasExited }) }
  return
}
$W, $H = $all[$Shape]; $data = "$shots\data-shape-$Shape"; New-Item -ItemType Directory -Force $data | Out-Null; Remove-Item "$data\errors.log" -EA SilentlyContinue
Add-Type -AssemblyName System.Drawing, System.Windows.Forms
Add-Type -ReferencedAssemblies System.Drawing, System.Windows.Forms @'
using System; using System.Drawing; using System.Drawing.Imaging; using System.Runtime.InteropServices; using System.Windows.Forms;
public class Stage : NativeWindow {
  [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
  [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindowEx(IntPtr p, IntPtr a, string c, string t);
  [DllImport("user32.dll")] static extern bool PrintWindow(IntPtr h, IntPtr dc, uint f);
  static Stage() { SetProcessDPIAware(); }
  public Stage(int w, int h) { CreateHandle(new CreateParams { Style = unchecked((int)0x90000000), ExStyle = 0x08000080, X = 0, Y = -h - 3000, Width = w, Height = h }); }
  public void Shot(int w, int h, string path) { var k = FindWindowEx(Handle, IntPtr.Zero, null, "WindowsBar.Wallpaper");
    using (var b = new Bitmap(w, h, PixelFormat.Format32bppRgb)) { using (var g = Graphics.FromImage(b)) { var dc = g.GetHdc(); PrintWindow(k, dc, 2); g.ReleaseHdc(dc); } b.Save(path); } }
}
'@
function Wait-Ui($ms) { $t = [Diagnostics.Stopwatch]::StartNew(); while ($t.ElapsedMilliseconds -lt $ms) { [Windows.Forms.Application]::DoEvents(); Start-Sleep -Milliseconds 10 } }
function Set-Look($scene) { [IO.File]::WriteAllText("$data\settings.json", (@{ Wallpaper = $true; Language = 'ru'; WallScene = $scene; WallLyrics = $true; WallLyricLayout = $Layout } | ConvertTo-Json))
  $e = $null; if ([Threading.EventWaitHandle]::TryOpenExisting("Local\WindowsBar.Wallpaper$twin.Look", [ref]$e)) { [void]$e.Set(); $e.Dispose() } }
$twin = ".shape$Shape"; $env:WINDOWSBAR_DEMO_TWIN = $twin; $env:WINDOWSBAR_DATA = $data; $env:WINDOWSBAR_HOUR = "$Hour"
$stage = New-Object Stage $W, $H; $env:WINDOWSBAR_DEMO_WALL = "$([long]$stage.Handle)"
[IO.File]::WriteAllLines("$data\demo-screens.txt", [string[]]"0 0 $W $H"); [IO.File]::WriteAllText("$data\demo.txt", '0,1')
$cw = 480; $ch = [int]($cw * $H / $W); $sheet = [Drawing.Bitmap]::new($cw * 4, $ch * 3); $g = [Drawing.Graphics]::FromImage($sheet); $g.InterpolationMode = 'HighQualityBicubic'
Set-Look 11; $wall = Start-Process $exe '--wallpaper --demo' -PassThru; Wait-Ui 5000
try {
  $k = 0
  foreach ($n in $(if ($Rooms) { 11, 10 } else { 11, 10, 0, 1, 2, 3, 4, 5, 6, 7, 8, 12 })) {
    Set-Look $n; Wait-Ui $(if ($n -in 10, 11) { 4500 } else { 1300 }); $f = "$shots\shape-$Shape-$n.png"; $stage.Shot($W, $H, $f)
    $i = [Drawing.Image]::FromFile($f); $g.DrawImage($i, ($k % 4) * $cw, [Math]::Floor($k / 4) * $ch, $cw, $ch); $i.Dispose(); $k++
  }
  $sheet.Save("$shots\shape-$Shape.png")
} finally { if (-not $wall.HasExited) { $wall.Kill() } }
"${Shape}: снято $k, ошибки: $(if (Test-Path "$data\errors.log") { Get-Content "$data\errors.log" -TotalCount 5 -Encoding UTF8 } else { 'нет' })"
