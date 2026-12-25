# Этап 4: бар вместо родной панели. Панель на это время прячется по-настоящему, в конце возвращается всегда. Около 55 секунд.
# Клавиша Win жмётся настоящая и только в своё окно. Свой бар перед проверкой закрой: в системе он один.
$root = Split-Path $PSScriptRoot; $exe = "$root\src\bin\Release\net8.0-windows10.0.22621.0\WindowsBar.exe"
$data = "$root\shots\data-shell"; New-Item -ItemType Directory -Force $data | Out-Null; Remove-Item "$data\*" -Recurse -Force -EA SilentlyContinue
'{"AllScreens": true, "ShowWeather": false, "ShowMusic": false}' | Set-Content "$data\settings.json" -Encoding UTF8
$env:WINDOWSBAR_DATA = $data
Add-Type -AssemblyName System.Windows.Forms, System.Drawing
Add-Type @"
using System; using System.Collections.Generic; using System.Text; using System.Runtime.InteropServices;
public static class S {
  delegate bool P(IntPtr h, IntPtr l); [DllImport("user32.dll")] static extern bool EnumWindows(P p, IntPtr l);
  [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassNameW(IntPtr h, StringBuilder b, int n);
  [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowTextW(IntPtr h, StringBuilder b, int n);
  [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h); [DllImport("user32.dll")] static extern bool ShowWindowAsync(IntPtr h, int c);
  [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
  [DllImport("user32.dll")] public static extern void keybd_event(byte k, byte s, uint f, IntPtr e);
  [DllImport("ntdll.dll")] public static extern int NtSuspendProcess(IntPtr h); [DllImport("ntdll.dll")] public static extern int NtResumeProcess(IntPtr h);
  static List<IntPtr> Bars() { var l = new List<IntPtr>(); EnumWindows((h, x) => { var b = new StringBuilder(99); GetClassNameW(h, b, 99); var s = b.ToString(); if (s == "Shell_TrayWnd" || s == "Shell_SecondaryTrayWnd") l.Add(h); return true; }, IntPtr.Zero); return l; }
  public static int Seen() { int n = 0; foreach (var h in Bars()) if (IsWindowVisible(h)) n++; return n; }
  public static int Count() { return Bars().Count; }
  public static void Show() { foreach (var h in Bars()) ShowWindowAsync(h, 8); }
  public static string Front() { var b = new StringBuilder(99); GetWindowTextW(GetForegroundWindow(), b, 99); return b.ToString(); }
  [DllImport("user32.dll")] static extern bool SystemParametersInfoW(int a, int b, int[] r, int c);
  public static int Floor() { var r = new int[4]; SystemParametersInfoW(48, 0, r, 0); return r[3]; }
  public static void Win() { keybd_event(0x5B, 0, 1, IntPtr.Zero); keybd_event(0x5B, 0, 3, IntPtr.Zero); }
}
"@
function Wait-Ui($ms) { $t = [Diagnostics.Stopwatch]::StartNew(); while ($t.ElapsedMilliseconds -lt $ms) { [Windows.Forms.Application]::DoEvents(); Start-Sleep -Milliseconds 10 } }
function Until($ms, [scriptblock]$ok) { $t = [Diagnostics.Stopwatch]::StartNew(); while ($t.ElapsedMilliseconds -lt $ms) { if (& $ok) { return "True, $($t.ElapsedMilliseconds) мс" }; Wait-Ui 20 }; 'False' }
function Guards { @(Get-CimInstance Win32_Process -Filter "Name='WindowsBarGuard.exe'" | Where-Object CommandLine -like "*--guard-stay $($bar.Id)*") }
function Start-Bar { $script:bar = Start-Process $exe '--theme dark' -PassThru }
$n = [S]::Count()
try {
  Start-Bar; "СПРЯТАЛ: $(Until 6000 { [S]::Seen() -eq 0 }), запись есть = $(Test-Path "$data\taskbar.txt")"
  Wait-Ui 1200; "ДЕРЖИТСЯ: $([S]::Seen() -eq 0). ОБЛАСТЬ: $(([Windows.Forms.Screen]::AllScreens | ForEach-Object { $_.Bounds.Height - $_.WorkingArea.Height }) -join ', ')"
  $g = @(Guards); "СТОРОЖ: один = $($g.Count -eq 1), не ребёнок бара = $($g[0].ParentProcessId -ne $bar.Id), память $([int]((Get-Process -Id $g[0].ProcessId).PrivateMemorySize64 / 1MB)) МБ"
  $s = [Windows.Forms.Screen]::PrimaryScreen.Bounds; $i = [Drawing.Bitmap]::new($s.Width, 160); [Drawing.Graphics]::FromImage($i).CopyFromScreen(0, $s.Bottom - 160, 0, 0, $i.Size); $i.Save("$root\shots\shell.png")
  $f = [Windows.Forms.Form]@{ Text = 'Проверка Win'; Width = 500; Height = 300; StartPosition = 'CenterScreen' }; $f.Show(); $f.Activate(); Wait-Ui 500
  if ([S]::Front() -ne 'Проверка Win') { 'КЛАВИША WIN: не проверено, впереди чужое окно' } else {
    [S]::Win(); $open = Until 1500 { [S]::Front() -eq 'Бар: пуск' }; Wait-Ui 500
    $still = [S]::Front() -eq 'Бар: пуск'; if ($still) { [S]::Win() }; Wait-Ui 700; "КЛАВИША WIN: наш «Пуск» = $open, остался впереди = $still, второй раз закрыл = $([S]::Front() -eq 'Проверка Win')" }
  $f.Close()
  Stop-Process -Id $g[0].ProcessId -Force; $a = Until 3000 { [S]::Seen() -eq $n }; "СТОРОЖА УБИЛИ: панель вернулась = $a, новый сторож и снова спрятал = $(Until 8000 { [S]::Seen() -eq 0 -and @(Guards).Count -eq 1 })"
  [void][S]::NtSuspendProcess($bar.Handle); $a = Until 20000 { [S]::Seen() -eq $n }; [void][S]::NtResumeProcess($bar.Handle); "ЗАВИС: панель вернулась = $a, ожил и спрятал = $(Until 5000 { [S]::Seen() -eq 0 })"
  & $exe --quit | Out-Null; "ВЫХОД: панель вернулась = $(Until 3000 { [S]::Seen() -eq $n }), запись убрана = $(-not (Test-Path "$data\taskbar.txt")), сторож ушёл = $(Until 4000 { @(Guards).Count -eq 0 })"
  Start-Bar; [void](Until 6000 { [S]::Seen() -eq 0 }); taskkill /PID $bar.Id /T /F | Out-Null; "УБИЛИ С ДЕРЕВОМ: панель вернулась = $(Until 5000 { [S]::Seen() -eq $n })"; Wait-Ui 900
  Start-Bar; [void](Until 6000 { [S]::Seen() -eq 0 }); taskkill /IM WindowsBar.exe /F | Out-Null; "УБИЛИ ПО ИМЕНИ: панель вернулась = $(Until 5000 { [S]::Seen() -eq $n })"; Wait-Ui 900
  '{"AllScreens": true, "ShowWeather": false, "ShowMusic": false, "BarHeight": 60, "BarBottom": 8}' | Set-Content "$data\settings.json" -Encoding UTF8
  function Area { [Windows.Forms.Screen]::PrimaryScreen.Bounds.Height - [S]::Floor() }
  Start-Bar; "ВЫСОКИЙ БАР 60 + 2x8: занял 76 = $(Until 6000 { (Area) -eq 76 })"; Stop-Process -Id $bar.Id -Force; "УБИЛИ: снова 48 = $(Until 6000 { (Area) -eq 48 })"; Wait-Ui 900
  Start-Bar; [void](Until 6000 { [S]::Seen() -eq 0 }); Guards | ForEach-Object { Stop-Process -Id $_.ProcessId -Force }; Stop-Process -Id $bar.Id -Force; Wait-Ui 500
  $lost = [S]::Seen(); & $exe --restore | Out-Null; "УБИЛИ ОБОИХ: видно панелей $lost, --restore вернул = $(Until 3000 { [S]::Seen() -eq $n })"
} finally { if ($bar -and -not $bar.HasExited) { & $exe --quit | Out-Null; if (-not $bar.WaitForExit(3000)) { Stop-Process -Id $bar.Id -Force } }; [S]::Show(); Wait-Ui 300; "В КОНЦЕ: панелей видно $([S]::Seen()) из $n" }
if (Test-Path "$data\errors.log") { 'ОШИБКИ:'; Get-Content "$data\errors.log" -TotalCount 12 -Encoding UTF8 }
