# Окна ныряют в стекло: своё цветное окно сворачиваем его кнопкой и кликом по значку, поднимаем кликом, разворачиваем на полпути. Около 20 секунд.
# Настоящий бар на это время закрывается, родная панель видна. Чужие окна не трогает. Кадры в shots\dive-*.png
# -Max - окно развёрнуто на весь экран, -Second - на мониторе слева, -Edge 1 или 2 - бар слева или справа, -Name - приставка к снимкам.
param([string]$Keys = '--try --theme dark', [string]$Json = '{"ShowWeather": false, "ShowMusic": false, "DiveWindows": true, "AllScreens": true, "OverWindows": true}', [switch]$Max, [switch]$Second, [int]$Edge = 0, [string]$Name = 'dive')
$root = Split-Path $PSScriptRoot; $shots = "$root\shots"; $data = "$shots\data-dive"; $exe = "$root\src\bin\Release\net8.0-windows10.0.22621.0\WindowsBar.exe"
New-Item -ItemType Directory -Force $data | Out-Null; Remove-Item "$data\errors.log" -EA SilentlyContinue
if ($Edge) { $Json = $Json -replace '^{', "{`"BarEdge`": $Edge, " }
$Json | Set-Content "$data\settings.json" -Encoding UTF8; $env:WINDOWSBAR_DATA = $data
Add-Type -AssemblyName System.Windows.Forms, System.Drawing
Add-Type -ReferencedAssemblies System.Drawing @'
using System; using System.Collections.Generic; using System.Diagnostics; using System.Drawing; using System.Threading; using System.Runtime.InteropServices;
public static class V {
  [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr FindWindow(string c, string t);
  [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr h, uint m, IntPtr w, IntPtr l);
  [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr h);
  [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
  struct L { public int S; public uint T; } [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref L l);
  public static int Idle() { var l = new L { S = 8 }; GetLastInputInfo(ref l); return (int)((uint)Environment.TickCount - l.T); }
  [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
  [DllImport("user32.dll")] static extern int GetWindowRgn(IntPtr h, IntPtr r);
  [DllImport("gdi32.dll")] static extern IntPtr CreateRectRgn(int a, int b, int c, int d);
  [DllImport("gdi32.dll")] static extern bool PtInRegion(IntPtr r, int x, int y);
  [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr o);
  [DllImport("dwmapi.dll")] public static extern int DwmFlush();
  public static int[] Islands(IntPtr h, bool side) { var r = CreateRectRgn(0, 0, 0, 0); GetWindowRgn(h, r); var o = new List<int>(); bool was = false;
    for (int x = 0; x < 8000; x++) { bool now = (side ? PtInRegion(r, 62, x) : PtInRegion(r, x, 67)); if (now != was) o.Add(x); was = now; } DeleteObject(r); return o.ToArray(); }
  // Снять кадры на ходу и сложить в лист 4 в ряд; в углу - миллисекунды от щелчка.
  public static string Film(Rectangle area, int ms, string file, Action go) {
    var shots = new List<Bitmap>(); var at = new List<long>(); var w = Stopwatch.StartNew(); go();
    while (w.ElapsedMilliseconds < ms) { var b = new Bitmap(area.Width, area.Height); at.Add(w.ElapsedMilliseconds); using (var g = Graphics.FromImage(b)) g.CopyFromScreen(area.X, area.Y, 0, 0, area.Size); shots.Add(b); }
    int n = Math.Min(16, shots.Count), cw = 480, ch = 480 * area.Height / area.Width; using (var o = new Bitmap(cw * 4, ch * ((n + 3) / 4))) { using (var g = Graphics.FromImage(o)) using (var f = new Font("Segoe UI", 14)) for (int i = 0; i < n; i++) {
      int k = i * (shots.Count - 1) / Math.Max(1, n - 1); g.DrawImage(shots[k], i % 4 * cw, i / 4 * ch, cw, ch); g.DrawString(at[k] + " мс", f, Brushes.White, i % 4 * cw + 6, i / 4 * ch + 4); } o.Save(file); }
    foreach (var b in shots) b.Dispose(); return shots.Count + " кадров"; }
}
'@
$form = "$data\form.ps1"
@'
Add-Type -AssemblyName System.Windows.Forms, System.Drawing
$f = [Windows.Forms.Form]@{ Text = 'Проверка погружения'; StartPosition = 'Manual'; Left = 520; Top = 300; Width = 880; Height = 560; BackColor = 'Coral' }; if ($args[1]) { $f.Left -= 1920 }; if ($args[0] -eq 1) { $f.WindowState = 'Maximized' }; $f.Add_Shown({ $f.Activate() })
foreach ($i in 0..5) { $f.Controls.Add([Windows.Forms.Label]@{ Text = "Строка $i"; Left = 40; Top = 30 + 75 * $i; Width = 760; Height = 50; BackColor = @('Navy','Gold','Teal','White','Purple','Lime')[$i]; ForeColor = 'Gray' }) }
[Windows.Forms.Application]::Run($f)
'@ | Set-Content $form -Encoding UTF8
# Пробное окно забирает фокус, поэтому ждём, пока человек не печатает.
$t = [Diagnostics.Stopwatch]::StartNew(); while ([V]::Idle() -lt 6000 -and $t.ElapsedMilliseconds -lt 30000) { Start-Sleep -Milliseconds 200 }
if ([V]::Idle() -lt 6000) { 'Человек за компьютером, проверку не начинаю'; exit 2 }
& $exe --quit | Out-Null
$t = [Diagnostics.Stopwatch]::StartNew(); while ([V]::FindWindow('WindowsBar.Window', 'Бар: мышь') -ne 0 -and $t.ElapsedMilliseconds -lt 5000) { Start-Sleep -Milliseconds 50 }; Start-Sleep -Milliseconds 400
$bar = Start-Process $exe $Keys -PassThru; Start-Sleep -Milliseconds 1300
if ($bar.HasExited) { "ЗАПУСК: упал, код $($bar.ExitCode)"; exit 1 }
# Не -WindowStyle Hidden: Windows спрятала бы и само пробное окно.
$own = [Diagnostics.Process]::Start([Diagnostics.ProcessStartInfo]@{ FileName = 'powershell.exe'; Arguments = "-NoProfile -ExecutionPolicy Bypass -File `"$form`" $([int][bool]$Max) $(if ($Second) { 1 })"; UseShellExecute = $false; CreateNoWindow = $true })
$h = 0; while ($h -eq 0 -and $t.ElapsedMilliseconds -lt 15000) { Start-Sleep -Milliseconds 100; $h = [V]::FindWindow([NullString]::Value, 'Проверка погружения') }; Start-Sleep -Milliseconds 1300
if (-not [V]::IsWindowVisible($h)) { 'Пробное окно не показалось'; $own.Kill(); & $exe --quit | Out-Null; exit 1 }
$mouse = [V]::FindWindow('WindowsBar.Window', 'Бар: мышь'); $i = [V]::Islands($mouse, $Edge -ne 0); $x = $i[3] - 7 - 23 # островки: «Пуск», программы; своя последняя
$pos = [IntPtr][int64]$(if ($Edge) { ($x -shl 16) -bor 62 } else { (67 -shl 16) -bor $x })
$click = [Action]{ [void][V]::PostMessage($mouse, 0x201, [IntPtr]1, $pos); [void][V]::PostMessage($mouse, 0x202, [IntPtr]0, $pos) }
$s = [Windows.Forms.Screen]::PrimaryScreen.Bounds; $area = [Drawing.Rectangle]::new($(if ($Second) { -1560 } else { 360 }), 250, 1200, $s.Height - 250)
if ($Edge) { $area = [Drawing.Rectangle]::new($(if ($Edge -eq 1) { 0 } else { 520 }), 200, 1400, 760) }
$button = [Action]{ [void][V]::PostMessage($h, 0x112, [IntPtr]0xF020, [IntPtr]0) }
"КНОПКА ОКНА: $([V]::Film($area, 1100, "$shots\$Name-1-button.png", $button)), свёрнуто $([V]::IsIconic($h))"
Start-Sleep -Milliseconds 700
"ВВЕРХ: $([V]::Film($area, 1000, "$shots\$Name-2-up.png", $click)), развёрнуто $(-not [V]::IsIconic($h)), впереди $([V]::GetForegroundWindow() -eq $h)"
Start-Sleep -Milliseconds 700
"КЛИК ПО ЗНАЧКУ: $([V]::Film($area, 1100, "$shots\$Name-3-click.png", $click)), свёрнуто $([V]::IsIconic($h))"
Start-Sleep -Milliseconds 700; $click.Invoke(); Start-Sleep 2; $click.Invoke(); Start-Sleep -Milliseconds 250
"РАЗВОРОТ НА ХОДУ: $([V]::Film($area, 1000, "$shots\$Name-4-turn.png", $click)), развёрнуто $(-not [V]::IsIconic($h))"
# Люди щёлкают быстро: бар ещё качается после прошлого полёта.
$click.Invoke(); Start-Sleep -Milliseconds 750
"СРАЗУ ОБРАТНО: $([V]::Film($area, 760, "$shots\$Name-5-fast.png", $click)), развёрнуто $(-not [V]::IsIconic($h))"
$click.Invoke(); Start-Sleep -Milliseconds 500; "СРАЗУ СВЕРНУТЬ: свёрнуто $([V]::IsIconic($h))"
$own.Kill(); Start-Sleep 1
"ПОСЛЕ: бар жив $(-not $bar.HasExited)"
& $exe --quit | Out-Null; if (-not $bar.WaitForExit(4000)) { 'ЗАВИС'; $bar.Kill() }
if (Test-Path "$data\errors.log") { 'ОШИБКИ:'; Get-Content "$data\errors.log" -TotalCount 12 -Encoding UTF8 }
