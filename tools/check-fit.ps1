# Подгоняются ли развёрнутые окна под высоту бара. Меняет высоту на ходу стрелками в «Виде бара». Около 15 секунд.
# -Edges - вместо высоты переставляет бар к левому, правому и нижнему краю: место должно перейти следом.
# Родная панель на это время прячется, в конце возвращается. Чужие окна только измеряет.
param([switch]$Edges)
$root = Split-Path $PSScriptRoot; $exe = "$root\src\bin\Release\net8.0-windows10.0.22621.0\WindowsBar.exe"
$data = "$root\shots\data-fit"; New-Item -ItemType Directory -Force $data | Out-Null; Remove-Item "$data\errors.log" -EA SilentlyContinue
'{"AllScreens": true, "ShowWeather": false, "ShowMusic": false}' | Set-Content "$data\settings.json" -Encoding UTF8; $env:WINDOWSBAR_DATA = $data
Add-Type -AssemblyName System.Windows.Forms
Add-Type @"
using System; using System.Text; using System.Collections.Generic; using System.Runtime.InteropServices;
public static class F { public struct B { public int L, T, R, Bo; } [StructLayout(LayoutKind.Sequential)] struct M { public int S; public B A, W; public int F; }
  delegate bool P(IntPtr h, IntPtr l); [DllImport("user32.dll")] static extern bool EnumWindows(P p, IntPtr l); [DllImport("user32.dll")] static extern bool IsZoomed(IntPtr h); [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
  [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h); [DllImport("user32.dll")] static extern int GetWindowThreadProcessId(IntPtr h, out int p);
  [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h, int a, out B r, int s); [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h, int a, out int r, int s);
  [DllImport("user32.dll")] static extern IntPtr MonitorFromWindow(IntPtr h, int f); [DllImport("user32.dll")] static extern bool GetMonitorInfoW(IntPtr m, ref M i);
  [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr FindWindow(string c, string t);
  [DllImport("user32.dll")] public static extern bool PostMessageW(IntPtr h, uint m, IntPtr w, IntPtr l);
  // Программа и просветы развёрнутого окна: слева/справа/снизу.
  public static string Gaps() { var o = new List<string>(); EnumWindows((h, l) => { int c; if (!IsWindowVisible(h) || IsIconic(h) || !IsZoomed(h) || DwmGetWindowAttribute(h, 14, out c, 4) == 0 && c != 0) return true;
      B r; DwmGetWindowAttribute(h, 9, out r, 16); var i = new M(); i.S = Marshal.SizeOf(typeof(M)); GetMonitorInfoW(MonitorFromWindow(h, 2), ref i); int p; GetWindowThreadProcessId(h, out p);
      var n = p == System.Diagnostics.Process.GetCurrentProcess().Id ? "СВОЁ" : System.Diagnostics.Process.GetProcessById(p).ProcessName; o.Add(n + (i.A.L < 0 ? "(2)" : "(1)") + "=" + (r.L - i.A.L) + "/" + (i.A.R - r.R) + "/" + (i.A.Bo - r.Bo)); return true; }, IntPtr.Zero); return string.Join(", ", o.ToArray()); }
}
"@
function Wait-Ui($ms) { $t = [Diagnostics.Stopwatch]::StartNew(); while ($t.ElapsedMilliseconds -lt $ms) { [Windows.Forms.Application]::DoEvents(); Start-Sleep -Milliseconds 10 } }
function Now { $s = Get-Content "$data\settings.json" -Raw -Encoding UTF8 | ConvertFrom-Json; "[бар $($s.BarHeight)+$($s.BarBottom), области: $(([Windows.Forms.Screen]::AllScreens | ForEach-Object { "$($_.Bounds.Height - $_.WorkingArea.Height)+$($_.Bounds.Width - $_.WorkingArea.Width)" }) -join ',')]" }
function Popup($n) { [F]::FindWindow('WindowsBar.Window', "Бар: $n") }
function Key($h, $k, $n = 1) { foreach ($i in 1..$n) { [void][F]::PostMessageW($h, 0x100, [IntPtr]$k, 0) } }
& $exe --quit | Out-Null; Start-Sleep -Milliseconds 700
$forms = foreach ($s in [Windows.Forms.Screen]::AllScreens) { $f = [Windows.Forms.Form]@{ Text = 'Проверка места'; StartPosition = 'Manual'; Left = $s.Bounds.Left + 100; Top = 100; ShowInTaskbar = $true }; $f.Show(); $f.WindowState = 'Maximized'; $f }
try {
  $bar = Start-Process $exe '--theme dark' -PassThru; Wait-Ui 3000; "44 + 2x2, ждём 48: $([F]::Gaps()) $(Now)"
  $m = Popup 'мышь'; foreach ($x in 300..1100) { if ($x % 20) { continue }; [void][F]::PostMessageW($m, 0x204, 0, [IntPtr]((67 -shl 16) -bor $x)); [void][F]::PostMessageW($m, 0x205, 0, [IntPtr]((67 -shl 16) -bor $x)); Wait-Ui 120; if ((Popup 'меню') -ne 0) { break } }
  Key (Popup 'меню') 0x28; Key (Popup 'меню') 0x0D; Wait-Ui 500; $v = Popup 'настройки'; Key $v 0x09; Key $v 0x26 8; if (-not $Edges) { Key $v 0x28 2 }
  if ($v -eq 0) { 'НАСТРОЙКИ: не открылся, менять на ходу не проверено' } elseif ($Edges) {
    foreach ($t in @(@(0x25, 1, 'слева'), @(0x27, 2, 'справа'), @(0x25, 1, 'внизу'))) { Key (Popup 'настройки') $t[0]; if ($t[1] -eq 2) { Wait-Ui 1800; Key (Popup 'настройки') $t[0] }; Wait-Ui 1700; "$($t[2]): $([F]::Gaps()) $(Now)" } } else {
    Key $v 0x27 16; Wait-Ui 1300; "на ходу 60 + 2x2, ждём 64: $([F]::Gaps()) $(Now)"
    $v = Popup 'настройки'; Key $v 0x28; Key $v 0x27 8; Wait-Ui 1300; "на ходу 60 + 2x10, ждём 80: $([F]::Gaps()) $(Now)"
    $v = Popup 'настройки'; Key $v 0x25 8; Key $v 0x26; Key $v 0x25 16; Wait-Ui 1300; "обратно 44, ждём 48: $([F]::Gaps()) $(Now)" }
} finally { & $exe --quit | Out-Null; if (-not $bar.WaitForExit(3000)) { 'ВЫХОД: ЗАВИС'; Stop-Process -Id $bar.Id -Force }; Wait-Ui 700; "вышел, ждём 48: $([F]::Gaps()) $(Now)"; $forms | ForEach-Object { $_.Close() } }
if (Test-Path "$data\errors.log") { 'ОШИБКИ:'; Get-Content "$data\errors.log" -TotalCount 8 -Encoding UTF8 }
