# Проверка Alt+Tab, Win+V и пробела в проводнике настоящими нажатиями. Около 17 секунд, в это время лучше не печатать: на пару секунд откроются свои окна.
# Журнал буфера не меняет и содержимое не печатает. Запускать после сборки.
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot; $shots = "$root\shots"; $data = "$shots\data-keys"
$exe = "$root\src\bin\Release\net8.0-windows10.0.22621.0\WindowsBar.exe"
New-Item -ItemType Directory -Force $data | Out-Null
Remove-Item "$data\*.json", "$data\errors.log" -ErrorAction SilentlyContinue
# Погода выдуманного места, чтобы увидеть её в блоке с часами.
'{"WeatherLatitude": 60, "WeatherLongitude": 30, "ShowMusic": false}' | Set-Content "$data\settings.json" -Encoding UTF8
$env:WINDOWSBAR_DATA = $data
Add-Type -AssemblyName System.Windows.Forms, System.Drawing
Add-Type @'
using System; using System.Runtime.InteropServices;
public static class N {
  public struct Box { public int L, T, R, B; }
  [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr FindWindow(string c, string t);
  [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out Box r);
  [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern bool PostMessage(IntPtr h, uint m, IntPtr w, IntPtr l);
  [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
  [DllImport("user32.dll")] static extern int GetWindowRgn(IntPtr h, IntPtr r);
  [DllImport("gdi32.dll")] static extern IntPtr CreateRectRgn(int a, int b, int c, int d);
  [DllImport("gdi32.dll")] static extern bool PtInRegion(IntPtr r, int x, int y);
  [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr o);
  // Островки слева направо: начало, конец, начало, конец...
  public static int[] Islands(IntPtr h) {
    var r = CreateRectRgn(0, 0, 0, 0); GetWindowRgn(h, r); var o = new System.Collections.Generic.List<int>(); bool was = false;
    for (int x = 0; x < 8000; x++) { bool now = PtInRegion(r, x, 67); if (now != was) o.Add(x); was = now; }
    DeleteObject(r); return o.ToArray();
  }
}
'@
function Wait-Ui($ms) { $u = (Get-Date).AddMilliseconds($ms); while ((Get-Date) -lt $u) { [Windows.Forms.Application]::DoEvents(); Start-Sleep -Milliseconds 10 } }
function Post($m, $x, $y, $wp = 0) { [void][N]::PostMessage($mouse, $m, [IntPtr]$wp, [IntPtr][int64](([int]$y -shl 16) -bor ([int]$x -band 0xFFFF))) }
function Save-Shot($n, $h) { $b = [Drawing.Bitmap]::new(1200, $h); $a = [Windows.Forms.Screen]::PrimaryScreen; $g = [Drawing.Graphics]::FromImage($b)
  $g.CopyFromScreen($a.Bounds.Left + 360, $a.WorkingArea.Bottom - $h, 0, 0, $b.Size); $b.Save("$shots\$n.png") }
function Get-Pins { ((Get-Content "$data\settings.json" -Raw -Encoding UTF8 | ConvertFrom-Json).Pins | ForEach-Object Name) -join ', ' }

& $exe --quit | Out-Null; Start-Sleep 1
$bar = Start-Process $exe '--try --theme dark' -PassThru
Wait-Ui 1800
if ($bar.HasExited) { "ЗАПУСК: упал, код $($bar.ExitCode)"; exit 1 }
$cur = [Windows.Forms.Cursor]::Position
if ($cur.Y -gt [Windows.Forms.Screen]::PrimaryScreen.WorkingArea.Bottom - 80 -and $cur.X -ge 0) { 'ВНИМАНИЕ: мышь стоит на баре, результаты могут врать' }
$mouse = [N]::FindWindow('WindowsBar.Window', 'Бар: мышь'); $cy = 67
function Click($x, $down = 0x201) { Post $down $x $cy; Post ($down + 1) $x $cy }
function Popup($n) { [N]::FindWindow('WindowsBar.Window', "Бар: $n") }
function Esc($h) { [void][N]::PostMessage($h, 0x100, [IntPtr]0x1B, [IntPtr]0); Wait-Ui 200 }

function Type-Text($h, $s) { foreach ($c in ([string]$s).ToCharArray()) { [void][N]::PostMessage($h, 0x102, [IntPtr][int]$c, [IntPtr]0) } }
function Clear-Text($h) { [void][N]::PostMessage($h, 0x102, [IntPtr]1, [IntPtr]0); [void][N]::PostMessage($h, 0x102, [IntPtr]8, [IntPtr]0) }
function Save-Start($n) { $b = [Drawing.Bitmap]::new(660, 560); $a = [Windows.Forms.Screen]::PrimaryScreen; $g = [Drawing.Graphics]::FromImage($b)
  $r = New-Object N+Box; [void][N]::GetWindowRect($start, [ref]$r); $g.CopyFromScreen($r.L, $r.T, 0, 0, $b.Size); $b.Save("$shots\start-$n.png") }

function Get-Saved { Get-Content "$data\settings.json" -Raw -Encoding UTF8 | ConvertFrom-Json }
function Drag($h, $row, $from, $to) { $y = 40 + 48 + 62 * $row + 38
  function At($x) { [IntPtr](($y -shl 16) -bor (40 + 18 + $x)) }
  [void][N]::PostMessage($h, 0x201, [IntPtr]1, (At $from)); foreach ($k in 1..10) { [void][N]::PostMessage($h, 0x200, [IntPtr]1, (At ([int]($from + ($to - $from) * $k / 10)))); Wait-Ui 25 }
  [void][N]::PostMessage($h, 0x202, [IntPtr]0, (At $to)); Wait-Ui 300 }
Add-Type 'using System; using System.Runtime.InteropServices; public static class K { [DllImport("user32.dll")] static extern void keybd_event(byte k, byte s, uint f, IntPtr e);
  public static void Down(byte k) { keybd_event(k, 0, 0, IntPtr.Zero); } public static void Up(byte k) { keybd_event(k, 0, 2, IntPtr.Zero); } public static void Tap(byte k) { Down(k); Up(k); } }'
function New-Win($t, $x) { $f = [Windows.Forms.Form]@{ Text = $t; StartPosition = 'Manual'; Left = $x; Top = 200; Width = 500; Height = 300 }
  $x = [Windows.Forms.TextBox]@{ Multiline = $true; Dock = 'Fill' }; $x.add_KeyDown({ if ($_.Control -and $_.KeyCode -eq 'V') { $global:pasted++ } }); $f.Controls.Add($x); $f.Show(); $f.Activate(); Wait-Ui 500; $f }
function Front { [N]::GetForegroundWindow() }
# Нажимаем, только пока впереди своё окно: пользователь может печатать в другом.
function Mine { $f = Front; $f -eq $a.Handle -or $f -eq $b.Handle }
function Need($what) { if (-not (Mine)) { $b.Activate(); Wait-Ui 300 }; if (Mine) { return $true }; Write-Host "${what}: не проверено, впереди чужое окно"; $false }
$global:pasted = 0; $a = New-Win 'Проверка А' 300; $b = New-Win 'Проверка Б' 900
if (Need 'БЫСТРЫЙ ALT+TAB') { $was = Front; [K]::Down(0x12); [K]::Tap(9); Wait-Ui 30; [K]::Up(0x12); Wait-Ui 400
  "БЫСТРЫЙ ALT+TAB: переключил на другое своё окно = $((Mine) -and (Front) -ne $was)" }
if (Need 'ALT+TAB') { $was = Front; [K]::Down(0x12); [K]::Tap(9); Wait-Ui 600; $sw = Popup 'переключатель'
  $shot = [Drawing.Bitmap]::new(1920, 1080); [Drawing.Graphics]::FromImage($shot).CopyFromScreen(0, 0, 0, 0, $shot.Size); $shot.Save("$shots\keys-switcher.png")
  [K]::Up(0x12); Wait-Ui 400; "ALT+TAB: окно показалось = $($sw -ne 0), отпустил Alt - переключил = $((Mine) -and (Front) -ne $was), закрылось = $((Popup 'переключатель') -eq 0)" }
if (Need 'ALT+TAB, ESC') { $was = Front; [K]::Down(0x12); [K]::Tap(9); Wait-Ui 300; [K]::Tap(0x1B); Wait-Ui 100; [K]::Up(0x12); Wait-Ui 300
  "ALT+TAB, ESC: ничего не поменял = $((Front) -eq $was -and (Popup 'переключатель') -eq 0)" }
if (Need 'WIN+TAB') { $was = Front; [K]::Down(0x5B); [K]::Tap(9); [K]::Up(0x5B); Wait-Ui 700; $view = Popup 'все окна'; $front = (Front) -eq $view
  $shot = [Drawing.Bitmap]::new(1920, 1080); [Drawing.Graphics]::FromImage($shot).CopyFromScreen(0, 0, 0, 0, $shot.Size); $shot.Save("$shots\keys-view.png")
  if ($front) { [K]::Tap(0x27); Wait-Ui 100; [K]::Tap(0x0D) }; Wait-Ui 500; $picked = (Mine) -and (Front) -ne $was; $gone = (Popup 'все окна') -eq 0
  $twice = 'не проверено'; if (Mine) { [K]::Down(0x5B); [K]::Tap(9); [K]::Up(0x5B); Wait-Ui 500; if ((Front) -eq (Popup 'все окна')) { [K]::Down(0x5B); [K]::Tap(9); [K]::Up(0x5B); Wait-Ui 400 }; $twice = (Popup 'все окна') -eq 0 }
  "WIN+TAB: открылось = $($view -ne 0), впереди = $front, стрелка и Enter выбрали другое окно = $picked, закрылось = $gone, второе нажатие закрывает = $twice" }
if (Need 'WIN+V') { $was = Front; [K]::Down(0x5B); [K]::Tap(0x56); [K]::Up(0x5B); Wait-Ui 900; $clip = Popup 'Буфер обмена'; $front = (Front) -eq $clip
  "WIN+V: своё окно открылось = $($clip -ne 0), впереди = $front"
  if ($clip -ne 0 -and $front) { [K]::Tap(0x0D); Wait-Ui 900
    "WIN+V: Enter закрыл = $((Popup 'Буфер обмена') -eq 0), фокус вернулся = $((Front) -eq $was), вставка дошла = $($global:pasted -eq 1)" } }
if (Need 'WIN+V, ESC') { [K]::Down(0x5B); [K]::Tap(0x56); [K]::Up(0x5B); Wait-Ui 500; if ((Front) -eq (Popup 'Буфер обмена')) { [K]::Tap(0x1B) }; Wait-Ui 300; "WIN+V, ESC: закрыл = $((Popup 'Буфер обмена') -eq 0)" }
$a.Close(); $b.Close()
$sh = New-Object -ComObject Shell.Application; $was = @($sh.Windows() | ForEach-Object HWND)
Start-Process explorer.exe $shots; Wait-Ui 2200; $w = @($sh.Windows() | Where-Object { $was -notcontains $_.HWND })[0]
$pic = Get-ChildItem "$shots\*.png" | Select-Object -First 1
$w.Document.SelectItem($w.Document.Folder.ParseName($pic.Name), 29); Wait-Ui 300
if ((Front) -ne [IntPtr]$w.HWND) { 'ПРОБЕЛ: не проверено, впереди чужое окно' }
else { [K]::Tap(0x20); Wait-Ui 700; $on = Popup 'картинка'; if ((Front) -eq [IntPtr]$w.HWND) { [K]::Tap(0x1B) }; Wait-Ui 300
  "ПРОБЕЛ: картинка открылась = $($on -ne 0), Esc закрыл = $((Popup 'картинка') -eq 0)" }
$w.Quit()
& $exe --quit | Out-Null; if ($bar.WaitForExit(3000)) { "ВЫХОД: код $($bar.ExitCode)" } else { 'ВЫХОД: завис' }
if (Test-Path "$data\errors.log") { 'ОШИБКИ:'; Get-Content "$data\errors.log" -TotalCount 12 -Encoding UTF8 }
