# Язык ввода на баре и окошко «Что нового»: клик меняет язык в чужом поле, меню, скрыть, показ один раз. Около 25 секунд, картинки shots\tongue-*.png.
# Нужны две раскладки. На это время открывает своё поле ввода и забирает фокус, печатать в это время не надо. Бар пользователя закрывается и потом запускается снова.
param([string]$Lang = 'ru', [string]$Theme = 'dark')
$ErrorActionPreference = 'Stop'; [Console]::OutputEncoding = [Text.Encoding]::UTF8
$root = Split-Path $PSScriptRoot; $shots = "$root\shots"; $data = "$shots\data-tongue"; $exe = "$root\src\bin\Release\net8.0-windows10.0.22621.0\WindowsBar.exe"
New-Item -ItemType Directory -Force $data | Out-Null; Remove-Item "$data\errors.log" -EA SilentlyContinue
[IO.File]::WriteAllText("$data\settings.json", "{`"Language`":`"$Lang`",`"WeatherLatitude`":60,`"WeatherLongitude`":30,`"Pins`":[]}")
Add-Type -AssemblyName System.Windows.Forms, System.Drawing
Add-Type @"
using System; using System.Runtime.InteropServices;
public static class G {
  public struct Box { public int L, T, R, B; }
  [DllImport("user32.dll")] static extern bool SetProcessDPIAware(); static G() { SetProcessDPIAware(); }
  [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr FindWindow(string c, string t);
  [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern bool PostMessage(IntPtr h, uint m, IntPtr w, IntPtr l);
  [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out Box r);
  [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
  [DllImport("user32.dll")] public static extern IntPtr GetKeyboardLayout(uint t);
  [DllImport("user32.dll")] static extern int GetWindowRgn(IntPtr h, IntPtr r);
  [DllImport("gdi32.dll")] static extern IntPtr CreateRectRgn(int a, int b, int c, int d);
  [DllImport("gdi32.dll")] static extern bool PtInRegion(IntPtr r, int x, int y);
  // Края последнего островка: в нём сеть, звук, погода, язык и часы.
  public static int[] Last(IntPtr h) { var r = CreateRectRgn(0, 0, 0, 0); GetWindowRgn(h, r); int end = 0, start = 0; for (int x = 7999; x > 0; x--) { bool n = PtInRegion(r, x, 67); if (n && end == 0) end = x; if (!n && end != 0) { start = x; break; } } return new[] { start, end }; }
}
"@
function Wait-Ui($ms) { $t = [Diagnostics.Stopwatch]::StartNew(); while ($t.ElapsedMilliseconds -lt $ms) { [Windows.Forms.Application]::DoEvents(); Start-Sleep -Milliseconds 10 } }
function Popup($n) { [G]::FindWindow('WindowsBar.Window', "Бар: $n") }
function Post($h, $m, $w, $x = 0, $y = 0) { [void][G]::PostMessage($h, $m, [IntPtr]$w, [IntPtr][int64](([int]$y -shl 16) -bor ([int]$x -band 0xFFFF))) }
function Click($h, $x, $y, $m = 0x201) { Post $h $m 0 $x $y; Wait-Ui 60; Post $h ($m + 1) 0 $x $y; Wait-Ui 700 }
function Shot($n, $x, $y, $w, $h) { $b = [Drawing.Bitmap]::new($w, $h); [Drawing.Graphics]::FromImage($b).CopyFromScreen($x, $y, 0, 0, $b.Size); $b.Save("$shots\tongue-$n.png") }
function Now { '{0:X4}' -f ([G]::GetKeyboardLayout(0).ToInt64() -band 0xFFFF) }
function Say($ok, $what) { "$(if ($ok) { 'ДА ' } else { 'НЕТ' }) $what" }
function Ours { [G]::GetForegroundWindow() -eq $back.Handle }
function Front { foreach ($k in 1..12) { if ($k -gt 1 -and (Ours)) { return }; $back.WindowState = 'Minimized'; $back.WindowState = 'Normal'; $back.Activate(); [void]$box.Focus(); Wait-Ui 400 } }

$had = @(Get-CimInstance Win32_Process -Filter "Name='WindowsBar.exe'" | Where-Object { $_.CommandLine -notmatch '--wallpaper' -and $_.CommandLine -like '*\app\WindowsBar.exe*' }).Count
$start = [Windows.Forms.InputLanguage]::CurrentInputLanguage; $old = $env:WINDOWSBAR_DATA
"раскладок: $([Windows.Forms.InputLanguage]::InstalledInputLanguages.Count)"
& $exe --quit | Out-Null; Start-Sleep 1
$s = [Windows.Forms.Screen]::PrimaryScreen; $W = $s.Bounds.Width; $B = $s.WorkingArea.Bottom
$back = [Windows.Forms.Form]@{ FormBorderStyle = 'None'; StartPosition = 'Manual'; Bounds = [Drawing.Rectangle]::new(300, 200, $W - 600, $B - 200); BackColor = '#2a4a86'; ShowInTaskbar = $false; TopMost = $true }
$box = [Windows.Forms.TextBox]@{ Left = 20; Top = 20; Width = 200 }; $back.Controls.Add($box)
$env:WINDOWSBAR_DATA = $data; $env:WINDOWSBAR_NEWS = 1
$back.Show(); Front
$bar = Start-Process $exe "--try --demo --theme $Theme" -PassThru; Wait-Ui 3500
try {
  $news = Popup 'что нового'; Say ($news -ne 0) 'окошко «Что нового» показалось'
  if ($news -ne 0) {
    $r = New-Object G+Box; [void][G]::GetWindowRect($news, [ref]$r); $w = $r.R - $r.L; $h = $r.B - $r.T; Shot "news-$Lang-$Theme" $r.L $r.T $w $h
    Click $news ($w - 40 - 60) ($h - 40 - 24 - 22); Say ((Popup 'что нового') -eq 0) 'закрылось по «Понятно»'
    Say ((Get-Content "$data\settings.json" -Raw) -match '"NewsSeen": "(?!2\.5\.0)') 'запомнило версию'
  }
  Front; if (-not (Ours)) { 'НЕ ПРОВЕРЕНО: впереди чужое окно, менять в нём язык нельзя'; return }
  $mouse = Popup 'мышь'; $i = [G]::Last($mouse); $at = $i[1] - 78; $wide = $i[1] - $i[0]; $was = Now
  Shot "bar-1-$Theme" ($i[0] - 20) ($B - 60) ($wide + 40) 60
  Click $mouse $at 67; $then = Now; Say ($then -ne $was) "клик сменил язык поля: $was, $then"
  Shot "bar-2-$Theme" ($i[0] - 20) ($B - 60) ($wide + 40) 60
  Front; Click $mouse $at 67 0x204; $m = Popup 'меню'; Say ($m -ne 0) 'меню языка'; Shot "menu-$Lang" ($i[1] - 420) ($B - 420) 460 420
$langs = @([Windows.Forms.InputLanguage]::InstalledInputLanguages | ForEach-Object { '{0:X4}' -f ($_.Handle.ToInt64() -band 0xFFFF) })
  $want = if ($langs[0] -ne $then) { 0 } else { 1 }; foreach ($k in 0..$want) { Post $m 0x100 0x28 }; Post $m 0x100 0x0D; Wait-Ui 900; Say ((Now) -eq $langs[$want]) "меню сменило язык: $then, $(Now)"
  Click $mouse ($i[1] - 28) 67 0x204; Shot "clock-$Lang" ($i[1] - 420) ($B - 420) 460 420; Post (Popup 'меню') 0x100 0x1B; Wait-Ui 400
  Click $mouse $at 67 0x204; $m = Popup 'меню'; foreach ($k in 0..([Windows.Forms.InputLanguage]::InstalledInputLanguages.Count)) { Post $m 0x100 0x28 }; Post $m 0x100 0x0D; Wait-Ui 1800
  $i = [G]::Last((Popup 'мышь')); Say ([Math]::Abs($wide - ($i[1] - $i[0]) - 36) -le 3) "«Скрыть» убрал блок: $wide, $($i[1] - $i[0])" # часы от смены минуты бывают на пару точек уже
  Say (-not $bar.HasExited) 'бар жив'
} finally {
  [Windows.Forms.InputLanguage]::CurrentInputLanguage = $start
  & $exe --quit | Out-Null; if (-not $bar.WaitForExit(4000)) { 'ЗАВИС'; $bar.Kill() }; $back.Close(); $env:WINDOWSBAR_DATA = $old; $env:WINDOWSBAR_NEWS = $null
  if ($had) { Start-Sleep 1; Start-Process "$root\app\WindowsBar.exe" }
}
"ОШИБКИ: $(if (Test-Path "$data\errors.log") { Get-Content "$data\errors.log" -TotalCount 8 } else { 'нет' })"
