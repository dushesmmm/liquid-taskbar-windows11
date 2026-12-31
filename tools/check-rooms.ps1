# Обои «Шесть дисков» и «Винил», текст песни на них и на обычном фоне: ночь, день, смена диска, пауза. Около 45 секунд.
# -Scenes - вместо этого слова на каждом обычном фоне, по кадру: shots\room-scene-*.png
# -Words - вид текста: четыре разметки на обычном фоне с плашкой, без плашки и в обеих комнатах, стекло и ровные буквы, три подсветки, размеры и яркость соседних строк, 45 секунд; с -Long - длинные строки крупно: shots\words-*.png
# -Words -Places - те же слова во всех местах экрана и с другим выравниванием: shots\words-place-*.png
# -Edge 1 или 2 - будто бар стоит слева или справа: слова должны его обойти.
# Музыка и слова выдуманные, окно обоев лежит за краем экрана. Это вторая копия со своими именами, обои пользователя работают дальше. Картинки: shots\room-*.png
param([int]$W = 1920, [int]$H = 1080, [switch]$Scenes, [switch]$Words, [switch]$Places, [switch]$Long, [int]$Edge = 0)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot; $shots = "$root\shots"; $data = "$shots\data-rooms"
$exe = "$root\src\bin\Release\net8.0-windows10.0.22621.0\WindowsBar.exe"
New-Item -ItemType Directory -Force $data | Out-Null; Remove-Item "$data\errors.log", "$data\pace.txt" -ErrorAction SilentlyContinue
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
function Set-Look($scene, $lyrics = $true, $more = @{}) { [IO.File]::WriteAllText("$data\settings.json", (@{ Wallpaper = $true; Language = 'ru'; WallScene = $scene; WallLyrics = $lyrics; BarEdge = $Edge } + $more | ConvertTo-Json))
  $e = $null; if ([Threading.EventWaitHandle]::TryOpenExisting("Local\WindowsBar.Wallpaper$twin.Look", [ref]$e)) { [void]$e.Set(); $e.Dispose() } }
function Set-Song($s) { [IO.File]::WriteAllText("$data\demo.txt", $s) }
function Start-Wall($hour) { $env:WINDOWSBAR_HOUR = "$hour"; Start-Process $exe '--wallpaper --demo' -PassThru }
$twin = ".check"; $env:WINDOWSBAR_DEMO_TWIN = $twin
$stage = New-Object Stage $W, $H; $old = $env:WINDOWSBAR_DATA; $env:WINDOWSBAR_DATA = $data; $env:WINDOWSBAR_DEMO_WALL = "$([long]$stage.Handle)"
[IO.File]::WriteAllLines("$data\demo-screens.txt", [string[]]"0 0 $W $H")
try {
  if ($Scenes) {
    Set-Song '0,1'; Set-Look 0; $wall = Start-Wall 22; Wait-Ui 3000
    foreach ($n in 1, 2, 3, 4, 5, 6, 7, 8, 12, 0) { Set-Look $n; Wait-Ui 3500; $stage.Shot($W, $H, "$shots\room-scene-$n.png") }
    return
  }
  if ($Words) {
    function Set-Text($scene, $more, $name) { Set-Look $scene $true $more; Wait-Ui 1100; $stage.Shot($W, $H, "$shots\words-$name.png") }
    Set-Song '0,1'; Set-Look 0; if ($Long) { $env:WINDOWSBAR_DEMO_LONG = 1 }; $wall = Start-Wall 12; Wait-Ui 4000
    $tag = if ($Long) { 'long-' } else { '' }
    foreach ($n in 0..2) { Set-Text 0 @{ WallLyricLayout = $n; WallLyricSize = $(if ($Long) { 2 } else { 1 }) } "$($tag)silk-$n" }
    if (-not $Long -and -not $Places) {
      foreach ($n in 0..2) { Set-Text 0 @{ WallLyricLayout = 2; WallLyricRest = $n } "rest-$n"; Set-Text 0 @{ WallLyricLayout = 2; WallLyricRest = $n; WallLyricGlass = $false } "rest-flat-$n" }
      foreach ($n in 0..2) { Set-Text 0 @{ WallLyricSize = $n } "size-$n"; Set-Text 0 @{ WallLyricSize = $n; WallLyricLayout = 2 } "size-column-$n" }
      foreach ($n in 0..2) { Set-Text 7 @{ WallLyricFill = $n } "fill-$n"; Set-Text 7 @{ WallLyricFill = $n; WallLyricGlass = $false } "fill-flat-$n" }
    }
    if ($Places) { foreach ($n in 1..8) { foreach ($l in 0..2) { Set-Text 0 @{ WallLyricWhere = $n; WallLyricLayout = $l } "place-$n-$l" } }; Set-Text 0 @{ WallLyricWhere = 1; WallLyricCenter = $true } 'place-center'; Set-Text 0 @{ WallLyricCenter = $false } 'place-left'
      Set-Look 11; Wait-Ui 4500; foreach ($n in 6, 8) { Set-Text 11 @{ WallLyricWhere = $n } "place-room-$n" }; return }
    foreach ($room in 11, 10) { Set-Look $room; Wait-Ui 4500; foreach ($n in 0..2) { Set-Text $room @{ WallLyricLayout = $n; WallLyricSize = $(if ($Long) { 2 } else { 1 }) } "$($tag)room$room-$n" } }
    return
  }
  Set-Song '0,1'; Set-Look 11; $wall = Start-Wall 22
  Wait-Ui 7000; $stage.Shot($W, $H, "$shots\room-beo-night.png")
  Set-Song '3,1'; Wait-Ui 1900; $stage.Shot($W, $H, "$shots\room-beo-move.png")
  Wait-Ui 5000; $stage.Shot($W, $H, "$shots\room-beo-moved.png")
  Set-Song '3,0'; Wait-Ui 2500; $stage.Shot($W, $H, "$shots\room-beo-pause.png"); Set-Song '3,1'
  Set-Look 10; Wait-Ui 7000; $stage.Shot($W, $H, "$shots\room-vinyl-night.png")
  Set-Look 0; Wait-Ui 3500; $stage.Shot($W, $H, "$shots\room-silk.png")
  $wall.Refresh(); "ПАМЯТЬ: $([int]($wall.PrivateMemorySize64 / 1MB)) МБ, жив = $(-not $wall.HasExited)"
  $wall.Kill(); [void]$wall.WaitForExit(5000)
  Set-Look 11; $wall = Start-Wall 12; Wait-Ui 6000; $stage.Shot($W, $H, "$shots\room-beo-day.png")
  Set-Look 10; Wait-Ui 5000; $stage.Shot($W, $H, "$shots\room-vinyl-day.png")
  $wall.Kill(); [void]$wall.WaitForExit(5000); $env:WINDOWSBAR_DEMO_BLANK = 1
  Set-Look 11; $wall = Start-Wall 22; Wait-Ui 6000; $stage.Shot($W, $H, "$shots\room-beo-blank.png") # пять разных дисков без единой обложки
} finally {
  if (-not $wall.HasExited) { $wall.Kill() }; $env:WINDOWSBAR_DEMO_TWIN = $null; $env:WINDOWSBAR_DEMO_BLANK = $null; $env:WINDOWSBAR_DEMO_LONG = $null; $env:WINDOWSBAR_DATA = $old; $env:WINDOWSBAR_DEMO_WALL = $null; $env:WINDOWSBAR_HOUR = $null
}
"КАДР (фон, мс, предел):"; if (Test-Path "$data\pace.txt") { Get-Content "$data\pace.txt" | Group-Object { ($_ -split ' ')[0] } | ForEach-Object { $_.Group[-1] } }
"ОШИБКИ: $(if (Test-Path "$data\errors.log") { Get-Content "$data\errors.log" -Raw } else { 'нет' })"
