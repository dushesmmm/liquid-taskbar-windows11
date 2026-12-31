# Живые обои на всех мониторах: режимы, где плашка, общая картина без шва, нагрузка. Около 50 секунд.
# Музыка выдуманная, настройки в своей папке. Обои пользователя закрываются и потом запускаются снова. Картинка: shots\wall.png
param([string]$User = "$PSScriptRoot\..\app\WindowsBar.exe")
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot; $shots = "$root\shots"; $data = "$shots\data-wall"
$exe = "$root\src\bin\Release\net8.0-windows10.0.22621.0\WindowsBar.exe"
New-Item -ItemType Directory -Force $data | Out-Null; Remove-Item "$data\errors.log" -ErrorAction SilentlyContinue
Add-Type -AssemblyName System.Drawing
Add-Type -ReferencedAssemblies System.Drawing @'
using System; using System.Collections.Generic; using System.Drawing; using System.Runtime.InteropServices; using System.Threading;
public static class W {
  public struct Box { public int L, T, R, B; }
  delegate bool Each(IntPtr h, IntPtr l);
  [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
  [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindow(string c, string t);
  [DllImport("user32.dll")] static extern bool EnumChildWindows(IntPtr p, Each e, IntPtr l);
  [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowText(IntPtr h, System.Text.StringBuilder s, int n);
  [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out Box r);
  [DllImport("user32.dll")] static extern bool PrintWindow(IntPtr h, IntPtr dc, uint f);
  static W() { SetProcessDPIAware(); }
  // Окна обоев слева направо.
  public static IntPtr[] Find() {
    var o = new List<IntPtr>();
    EnumChildWindows(FindWindow("Progman", null), (h, l) => { var s = new System.Text.StringBuilder(64); GetWindowText(h, s, 64); if (s.ToString() == "WindowsBar.Wallpaper") o.Add(h); return true; }, IntPtr.Zero);
    o.Sort((a, b) => { Box x, y; GetWindowRect(a, out x); GetWindowRect(b, out y); return x.L.CompareTo(y.L); }); return o.ToArray();
  }
  public static Bitmap Shot(IntPtr h) { Box r; GetWindowRect(h, out r); var b = new Bitmap(r.R - r.L, r.B - r.T); using (var g = Graphics.FromImage(b)) { var dc = g.GetHdc(); PrintWindow(h, dc, 2); g.ReleaseHdc(dc); } return b; }
  // Средняя разница соседних столбцов: на стыке двух картинок и рядом с ним внутри одной.
  public static double[] Seam(Bitmap a, Bitmap b) {
    double seam = 0, near = 0; int n = 0;
    for (int y = 100; y < Math.Min(a.Height, b.Height) - 100; y += 4, n++) { seam += Diff(a.GetPixel(a.Width - 1, y), b.GetPixel(0, y)); near += Diff(a.GetPixel(a.Width - 2, y), a.GetPixel(a.Width - 1, y)); }
    return new[] { seam / n, near / n };
  }
  static double Diff(Color x, Color y) { return (Math.Abs(x.R - y.R) + Math.Abs(x.G - y.G) + Math.Abs(x.B - y.B)) / 3.0; }
}
'@
function Set-Look($h) { $all = @{ Wallpaper = $true; Language = 'ru'; WallScene = 0; WallGlass = 0; WallTrack = 1; WallMotion = 0 }; foreach ($k in $h.Keys) { $all[$k] = $h[$k] }
  [IO.File]::WriteAllText("$data\settings.json", ($all | ConvertTo-Json))
  $e = $null; if ([Threading.EventWaitHandle]::TryOpenExisting('Local\WindowsBar.Wallpaper.Look', [ref]$e)) { [void]$e.Set(); $e.Dispose() } }
# Сколько видеокарты занимает процесс, приведено к полной частоте NVIDIA.
function Gpu($id, $n = 4) { $v = foreach ($i in 1..$n) { $s = (Get-Counter "\GPU Engine(pid_$($id)_*engtype_3D)\Utilization Percentage" -ErrorAction SilentlyContinue).CounterSamples; $sum = ($s | Measure-Object CookedValue -Sum).Sum
    $c = (& nvidia-smi --query-gpu=clocks.gr,clocks.max.gr --format=csv,noheader,nounits) -split ','; $sum * [double]$c[0] / [double]$c[1] }; '{0:0.0}%' -f ($v | Measure-Object -Average).Average }
$sheet = New-Object Collections.Generic.List[object]
function Shoot($name) { $p = @([W]::Find() | ForEach-Object { [W]::Shot($_) }); $sheet.Add(@($name, $p)); , $p }

$had = @(Get-CimInstance Win32_Process -Filter "Name='WindowsBar.exe'" | Where-Object CommandLine -match '--wallpaper').Count -gt 0
& $exe --wallpaper-quit | Out-Null; Start-Sleep 2
$old = $env:WINDOWSBAR_DATA; $env:WINDOWSBAR_DATA = $data
Set-Look @{}; $wall = Start-Process $exe '--wallpaper --demo' -PassThru
try {
  Start-Sleep 3; $p = Shoot 'главный'; "ГЛАВНЫЙ: окон $($p.Count), видеокарта $(Gpu $wall.Id 3)"
  Set-Look @{ WallScreens = 1 }; Start-Sleep 4; $p = Shoot 'все'; "ВСЕ: окон $($p.Count), видеокарта $(Gpu $wall.Id 3)"
  Set-Look @{ WallScreens = 1; WallPlateOn = 1 }; Start-Sleep 2; [void](Shoot 'часы на втором')
  Set-Look @{ WallScreens = 1; WallPlateOn = 2 }; Start-Sleep 2; [void](Shoot 'часы на всех')
  Set-Look @{ WallScreens = 1; WallPlateOn = 3 }; Start-Sleep 2; [void](Shoot 'без часов')
  foreach ($k in 0..8 + 12) { Set-Look @{ WallScreens = 2; WallScene = $k; WallPlateOn = 3 }; Start-Sleep -Milliseconds $(if ($k) { 2300 } else { 4000 })
    $p = Shoot "картина $k"; if ($p.Count -gt 1) { $s = [W]::Seam($p[0], $p[1]); "КАРТИНА $($k): стык {0:0.0}, рядом {1:0.0}, видеокарта $(Gpu $wall.Id 1)" -f $s[0], $s[1] } }
  $wall.Refresh(); "ПАМЯТЬ: $([int]($wall.PrivateMemorySize64 / 1MB)) МБ, жив = $(-not $wall.HasExited)"
} finally {
  & $exe --wallpaper-quit | Out-Null; [void]$wall.WaitForExit(5000); $env:WINDOWSBAR_DATA = $old
  if ($had) { Start-Process $User '--wallpaper' }
}
$w = 480; $h = 270; $b = New-Object Drawing.Bitmap (4 * $w + 20), ([math]::Ceiling($sheet.Count / 2) * ($h + 6)); $g = [Drawing.Graphics]::FromImage($b); $g.InterpolationMode = 'HighQualityBicubic'
for ($i = 0; $i -lt $sheet.Count; $i++) { $x = ($i % 2) * (2 * $w + 20); $y = [math]::Floor($i / 2) * ($h + 6); $pics = $sheet[$i][1]; for ($k = 0; $k -lt $pics.Count; $k++) { $g.DrawImage($pics[$k], [int]($x + $k * $w), [int]$y, $w, $h) } }
$b.Save("$shots\wall.png"); "ОШИБКИ: $(if (Test-Path "$data\errors.log") { Get-Content "$data\errors.log" -Raw } else { 'нет' })"
