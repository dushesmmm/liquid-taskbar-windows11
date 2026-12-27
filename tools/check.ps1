# Проверка бара: сборка, скриншоты на трёх фонах в двух темах, память и процессор в покое.
# Обои не трогает: подкладывает под бар полоску с нужным фоном. Работает меньше минуты.
#   tools\check.ps1            всё
#   tools\check.ps1 -Quick     только текущий рабочий стол, без замера
param([switch]$Quick, [int]$Seconds = 10)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$exe = "$root\src\bin\Release\net8.0-windows10.0.22621.0\WindowsBar.exe"
$shots = "$root\shots"
New-Item -ItemType Directory -Force $shots | Out-Null
Add-Type -AssemblyName System.Windows.Forms, System.Drawing
Add-Type -ReferencedAssemblies System.Windows.Forms, System.Drawing @'
using System; using System.Drawing; using System.Windows.Forms; using System.Runtime.InteropServices;
public class Strip : Form {
  public string Kind = "white";
  public Strip() { FormBorderStyle = FormBorderStyle.None; StartPosition = FormStartPosition.Manual; ShowInTaskbar = false; }
  protected override bool ShowWithoutActivation { get { return true; } }
  protected override CreateParams CreateParams { get { var c = base.CreateParams; c.ExStyle |= 0x08000088; return c; } }
  protected override void OnPaint(PaintEventArgs e) {
    e.Graphics.Clear(Kind == "white" ? Color.White : Kind == "dark" ? Color.FromArgb(8, 8, 12) : Color.Gold);
    if (Kind != "motley") return;
    var colors = new[] { Brushes.White, Brushes.Crimson, Brushes.Black, Brushes.DeepSkyBlue, Brushes.LimeGreen };
    for (int x = 0, i = 0; x < Width; x += 37, i++) e.Graphics.FillRectangle(colors[i % 5], x, (i % 3) * 20, 30, Height);
  }
}
public static class Native {
  [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr FindWindow(string c, string t);
  [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int hh, uint f);
  [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(Point p);
  [DllImport("user32.dll")] static extern int GetWindowThreadProcessId(IntPtr h, out int pid);
  [DllImport("user32.dll")] static extern int GetWindowRgnBox(IntPtr h, out Box r);
  [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out Box r);
  public struct Box { public int L, T, R, B; }
  // Левый край островков на экране: ширина бара зависит от числа программ.
  public static int LeftOf(Rectangle s) {
    for (IntPtr h = FindWindowEx(IntPtr.Zero, IntPtr.Zero, "WindowsBar.Window", "Бар: мышь"); h != IntPtr.Zero; h = FindWindowEx(IntPtr.Zero, h, "WindowsBar.Window", "Бар: мышь")) {
      Box r, g; GetWindowRect(h, out r); GetWindowRgnBox(h, out g);
      if (r.L == s.Left) return r.L + g.L;
    }
    return -1;
  }
  [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindowEx(IntPtr p, IntPtr a, string c, string t);
  public static int PidAt(int x, int y) { int pid; GetWindowThreadProcessId(WindowFromPoint(new Point(x, y)), out pid); return pid; }
}
'@



$screens = [Windows.Forms.Screen]::AllScreens
$w = 1200; $h = 90

function Stop-Bar { & $exe --quit | Out-Null; if ($script:bar -and -not $script:bar.WaitForExit(3000)) { $script:bar.Kill(); 'ВЫХОД: пришлось убить' } }
function Start-Bar($theme) {
    $script:bar = Start-Process $exe "--try --theme $theme --all-screens" -PassThru
    $until = (Get-Date).AddMilliseconds(1000)
    while ((Get-Date) -lt $until) { [Windows.Forms.Application]::DoEvents(); Start-Sleep -Milliseconds 20 }
    if ($script:bar.HasExited) { "ЗАПУСК: упал, код $($script:bar.ExitCode)"; exit 1 }
}
function Add-Shot($g, $row) {
    for ($i = 0; $i -lt $screens.Count; $i++) {
        $a = $screens[$i].WorkingArea
        $g.CopyFromScreen($a.Left + ($a.Width - $w) / 2, $a.Bottom - $h, $i * $w, $row * $h, [Drawing.Size]::new($w, $h))
    }
}

# Свои настройки: закреплённые программы и тема пользователя не при чём.
$env:WINDOWSBAR_DATA = "$shots\data"
Stop-Bar
if (Get-Process WindowsBar -ErrorAction SilentlyContinue) { Start-Sleep 1 }
dotnet build "$root\src" -c Release -v q -nologo 2>&1 | Select-String 'error|warning' | Sort-Object -Unique | Select-Object -First 10
if ($LASTEXITCODE) { 'СБОРКА: ошибка'; exit 1 }
'СБОРКА: ок'
$cases = if ($Quick) { @(, @('system', 'desktop')) } else {
    foreach ($t in 'dark', 'light') { foreach ($k in 'desktop', 'white', 'dark', 'motley') { , @($t, $k) } } }
$sheet = [Drawing.Bitmap]::new($w * $screens.Count, $h * $cases.Count)
$g = [Drawing.Graphics]::FromImage($sheet)
$row = 0
foreach ($c in $cases) {
    $strips = @()
    if ($c[1] -ne 'desktop') {
        foreach ($s in $screens) {
            $f = [Strip]::new(); $f.Kind = $c[1]; $a = $s.WorkingArea
            $f.Bounds = [Drawing.Rectangle]::new($a.Left + ($a.Width - $w) / 2, $a.Bottom - $h, $w, $h)
            $f.Show(); $strips += $f
        }
    }
    Start-Bar $c[0]
    Add-Shot $g $row
    $row++
    Stop-Bar
    $strips | ForEach-Object { $_.Close() }
}
$sheet.Save("$shots\sheet.png")
"СКРИНШОТЫ: $shots\sheet.png, строки: $(($cases | ForEach-Object { $_ -join '/' }) -join ', '); столбцы: $(($screens | ForEach-Object DeviceName) -join ', ')"
if ($Quick) { exit 0 }

Start-Bar 'system'
# Клик в островок должен попасть в бар, а в зазор между островками - мимо него.
$a = $screens[0].WorkingArea; $y = $a.Bottom - 36
$left = [Native]::LeftOf($screens[0].Bounds)
$own = ([Native]::PidAt($left + 26, $y) -eq $bar.Id), ([Native]::PidAt($left + 49, $y) -eq $bar.Id)
"МЫШЬ: островок ловит = $($own[0]), зазор пропускает = $(-not $own[1])"
if ($screens.Count -gt 1) {
    $full = [Strip]::new(); $full.Kind = 'dark'; $full.Bounds = $screens[1].Bounds; $full.Show()
    $until = (Get-Date).AddMilliseconds(1700)
    while ((Get-Date) -lt $until) { [Windows.Forms.Application]::DoEvents(); Start-Sleep -Milliseconds 20 }
    $b = $screens[1].WorkingArea; $x2 = [Native]::LeftOf($screens[1].Bounds) + 26
    $hid = [Native]::PidAt($x2, $b.Bottom - 36) -ne $bar.Id
    $stays = [Native]::PidAt($left + 26, $y) -eq $bar.Id
    $full.Close(); Start-Sleep -Milliseconds 1500
    "ВЕСЬ ЭКРАН: там спрятался = $hid, на другом остался = $stays, вернулся = $([Native]::PidAt($x2, $b.Bottom - 36) -eq $bar.Id)"
}
# Стекло живое: белая полоска под баром видна, а когда её убрали, исчезает.
function Get-Glass { $b = [Drawing.Bitmap]::new(1, 1); $q = [Drawing.Graphics]::FromImage($b); $q.CopyFromScreen($left + 12, $y, 0, 0, $b.Size); $b.GetPixel(0, 0).GetBrightness() }
function Wait-Ui($ms) { $u = (Get-Date).AddMilliseconds($ms); while ((Get-Date) -lt $u) { [Windows.Forms.Application]::DoEvents(); Start-Sleep -Milliseconds 5 } }
$f = [Strip]::new(); $f.Bounds = [Drawing.Rectangle]::new($a.Left + 100, $a.Top + 200, $w, $h); $f.Show()
$null = Get-Glass; Wait-Ui 300; $before = Get-Glass
# Полоска поверх бара закрыла бы его, поэтому ставим её сразу под ним.
$own = [Native]::FindWindow('WindowsBar.Window', 'Бар'); [void][Native]::SetWindowPos($f.Handle, $own, 0, 0, 0, 0, 0x13); Wait-Ui 200
$f.Location = [Drawing.Point]::new($a.Left + ($a.Width - $w) / 2, $a.Bottom - $h); Wait-Ui 120; $under = Get-Glass
$f.Location = [Drawing.Point]::new($a.Left + 100, $a.Top + 200); Wait-Ui 120; $after = Get-Glass
$f.Close()
'СТЕКЛО: яркость до {0:n2}, над белым {1:n2}, после {2:n2}, живое = {3}' -f $before, $under, $after, ($under -gt 0.9 -and [Math]::Abs($after - $before) -lt 0.15)
Start-Sleep 1
$bar.Refresh(); $cpu = $bar.TotalProcessorTime
Start-Sleep $Seconds
$bar.Refresh()
$load = ($bar.TotalProcessorTime - $cpu).TotalSeconds / $Seconds / [Environment]::ProcessorCount * 100
'ПАМЯТЬ: {0:n0} МБ своей, {1:n0} МБ рабочий набор. ПРОЦЕССОР: {2:n3}%' -f ($bar.PrivateMemorySize64 / 1MB), ($bar.WorkingSet64 / 1MB), $load
Stop-Bar
"ВЫХОД: код $($bar.ExitCode)"
