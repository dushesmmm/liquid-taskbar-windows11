# Теряет ли экран кадры из-за бара: своё окно у низа экрана меняется на каждой развёртке, считаем, сколько развёрток Windows пропустила.
# Режимы идут по кругу: без бара, бар, лёгкое стекло, бар с обоями. Бар выдуманный (--try --demo), но настоящий на это время закрывается. Около минуты.
param([int]$Seconds = 4, [int]$Rounds = 2, [string]$Exe)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot; $data = "$root\shots\data-hz"
if (-not $Exe) { $Exe = "$root\src\bin\Release\net8.0-windows10.0.22621.0\WindowsBar.exe" }
New-Item -ItemType Directory -Force $data | Out-Null
$env:WINDOWSBAR_DATA = $data
Add-Type -ReferencedAssemblies System.Windows.Forms, System.Drawing @"
using System; using System.Collections.Generic; using System.Diagnostics; using System.Drawing; using System.Runtime.InteropServices; using System.Windows.Forms;
public static class Hz {
  [DllImport("dwmapi.dll")] static extern int DwmFlush();
  [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr h);
  [DllImport("gdi32.dll")] static extern int GetDeviceCaps(IntPtr dc, int i);
  public static int Rate() { return GetDeviceCaps(GetDC(IntPtr.Zero), 116); }
  // Кадров в секунду, доля пропущенных развёрток, худший промежуток, частота экрана до и после.
  public static double[] Run(int seconds) {
    var b = Screen.PrimaryScreen.Bounds; int before = Rate(), low = before;
    using (var f = new Form { FormBorderStyle = FormBorderStyle.None, StartPosition = FormStartPosition.Manual, ShowInTaskbar = false, Bounds = new Rectangle(b.Left + 100, b.Bottom - 400, b.Width - 200, 400) }) {
      f.Show(); Application.DoEvents(); var g = f.CreateGraphics(); var gaps = new List<double>();
      for (int i = 0; i < 60; i++) { f.Refresh(); DwmFlush(); }
      var all = Stopwatch.StartNew(); double was = 0; int n = 0;
      while (all.Elapsed.TotalSeconds < seconds) {
        n++; g.FillRectangle(n % 2 == 0 ? Brushes.SteelBlue : Brushes.SlateBlue, 0, 200, f.Width, 200); Application.DoEvents(); DwmFlush();
        double t = all.Elapsed.TotalMilliseconds; gaps.Add(t - was); was = t; if (n % 60 == 0) low = Math.Min(low, Rate());
      }
      double step = 1000.0 / before, lost = 0, worst = 0;
      foreach (var x in gaps) { lost += Math.Max(0, Math.Round(x / step) - 1); worst = Math.Max(worst, x); }
      return new double[] { gaps.Count / all.Elapsed.TotalSeconds, 100 * lost / (gaps.Count + lost), worst, before, low };
    }
  }
}
"@
function Stop-Bar { & $Exe --quit | Out-Null; $t = [Diagnostics.Stopwatch]::StartNew(); while ((Get-Process WindowsBar -ErrorAction SilentlyContinue) -and $t.ElapsedMilliseconds -lt 5000) { Start-Sleep -Milliseconds 100 } }
$base = '"ShowWeather": false, "LightGlass": '
$modes = [ordered]@{
  'без бара' = $null
  'бар' = "{$base false}"
  'лёгкое стекло' = "{$base true}"
  'бар и обои' = "{$base false, `"Wallpaper`": true, `"WallScene`": 4, `"WallIdle`": true, `"WallScreens`": 1}"
}
$got = @{}
foreach ($r in 1..$Rounds) { foreach ($m in $modes.Keys) {
  Stop-Bar
  if ($modes[$m]) { $modes[$m] | Set-Content "$data\settings.json" -Encoding UTF8; $p = Start-Process $Exe '--try --theme dark' -PassThru }
  Start-Sleep 2
  if ($modes[$m] -and $p.HasExited) { "${m}: не запустился"; continue }
  $n = [Hz]::Run($Seconds); $got[$m] += , $n
} }
Stop-Bar
foreach ($m in $modes.Keys) { "{0,-14} {1}" -f $m, (($got[$m] | ForEach-Object { "{0:0.0} к/с, пропущено {1:0.0}%, худший {2:0.0} мс, экран {3}-{4} Гц" -f [object[]]$_ }) -join ' | ') }
