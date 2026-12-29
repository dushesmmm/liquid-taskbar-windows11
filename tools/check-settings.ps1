# Окно настроек: все разделы, ползунки, переключатели, смена темы и языка на ходу, клавиши. Около 20 секунд.
# Настройки в своей папке, мышь и автозапуск пользователя не трогает. Картинка: shots\settings.png
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot; $shots = "$root\shots"; $data = "$shots\data-settings"
$exe = "$root\src\bin\Release\net8.0-windows10.0.22621.0\WindowsBar.exe"
New-Item -ItemType Directory -Force $data | Out-Null
Remove-Item "$data\*.json", "$data\errors.log" -ErrorAction SilentlyContinue
'{"WeatherLatitude": 60, "WeatherLongitude": 30, "WeatherPlace": "Проба", "Language": "ru"}' | Set-Content "$data\settings.json" -Encoding UTF8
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
function Popup($n) { [N]::FindWindow('WindowsBar.Window', "Бар: $n") }
function Panel { Popup 'настройки' }
function Send($h, $m, $w, $x = 0, $y = 0) { [void][N]::PostMessage($h, $m, [IntPtr]$w, [IntPtr][int64](([int]$y -shl 16) -bor ([int]$x -band 0xFFFF))) }
function Key($k, $n = 1) { foreach ($i in 1..$n) { Send (Panel) 0x100 $k }; Wait-Ui 150 }
function Tap($x, $y) { $h = Panel; Send $h 0x201 1 ($x + 40) ($y + 40); Send $h 0x202 0 ($x + 40) ($y + 40); Wait-Ui 700 }
function Row($n, $x = 300) { Tap $x (58 + 48 * $n + 24) }
function Page($n) { Tap 60 (58 + 40 * $n + 20) }
function Drag($row, $from, $to) { $h = Panel; $y = 40 + 58 + 48 * $row + 24; $x0 = 40 + 394
  Send $h 0x201 1 ($x0 + $from) $y; foreach ($k in 1..10) { Send $h 0x200 1 ($x0 + $from + ($to - $from) * $k / 10) $y; Wait-Ui 25 }; Send $h 0x202 0 ($x0 + $to) $y; Wait-Ui 300 }
function Saved { Get-Content "$data\settings.json" -Raw -Encoding UTF8 | ConvertFrom-Json }
$pics = [Collections.Generic.List[Drawing.Bitmap]]::new()
function Shot { $r = New-Object N+Box; [void][N]::GetWindowRect((Panel), [ref]$r); $b = [Drawing.Bitmap]::new($r.R - $r.L - 40, $r.B - $r.T - 40); [Drawing.Graphics]::FromImage($b).CopyFromScreen($r.L + 20, $r.T + 20, 0, 0, $b.Size); $pics.Add($b) }

& $exe --quit | Out-Null; Start-Sleep 1
$bar = Start-Process $exe '--try --theme dark' -PassThru
try {
  Wait-Ui 2000; $m = Popup 'мышь'; $i = [N]::Islands($m)
  Send $m 0x204 0 ($i[0] + 27) 67; Send $m 0x205 0 ($i[0] + 27) 67; Wait-Ui 400; $menu = Popup 'меню'; Send $menu 0x100 0x28; Send $menu 0x100 0x0D; Wait-Ui 600
  "ОКНО: открылось = $((Panel) -ne 0)"; Shot
  Drag 4 180 60; "ПРОЗРАЧНОСТЬ: $((Saved).GlassClear)%"; Drag 4 60 200
  Page 1; Drag 2 95 180; $a = (Saved).BarHeight; Drag 2 180 10; Drag 3 70 0; $b = Saved; "ВЫСОТА: $a, потом $($b.BarHeight). ОТСТУП: $($b.BarBottom)"; Shot
  Row 0 600; $a = (Saved).BarEdge; Shot; Row 1 600; $b = Saved; Row 4; "КРАЙ: $a (1 слева, 2 справа), место $($b.BarPlace). СБРОС: $((Saved).BarHeight), $((Saved).BarBottom)"
  Key 0x26 8; Key 0x25; Wait-Ui 700; "КРАЙ СТРЕЛКОЙ: $((Saved).BarEdge)"; Page 0
  $old = Panel; Row 1; "СТЕКЛО ВЫКЛ: $(-not (Saved).ShowGlass), окно осталось = $((Panel) -ne 0), новое = $((Panel) -ne $old)"; Row 1; "СТЕКЛО ВКЛ: $((Saved).ShowGlass)"
  Row 0 610; "СВЕТЛАЯ ТЕМА: $((Saved).Theme)"; Shot; Key 0x26 8; Key 0x25; "СТРЕЛКА ВЛЕВО, тёмная: $((Saved).Theme)"; Wait-Ui 500
  $r = New-Object N+Box; $way = @(); Send (Panel) 0x201 1 100 198; Send (Panel) 0x202 0 100 198
  foreach ($k in 1..14) { [void][N]::GetWindowRect((Panel), [ref]$r); $way += "$($r.L),$($r.T)"; Wait-Ui 40 }; "ОТЪЕЗД: $($way -join ' ')"
  Row 1 600; $a = (Saved).WallScene; Row 1 400; Row 2 500; Row 3 480; Row 4 600; Row 5 600; $b = Saved; "ДВИЖЕНИЕ: $($b.WallMotion)"; "ОБОИ: фон $a, назад $($b.WallScene), стекло $($b.WallGlass), плашка $($b.WallPlate), под песней $($b.WallTrack), включены = $($b.Wallpaper)"; Shot
  Row 7 600; Row 8 480; $b = Saved; "МОНИТОРЫ: обои $($b.WallScreens), часы $($b.WallPlateOn)"; Shot
  Page 3; Row 0; Row 1 600; Row 2 600; Row 3; Row 4 600; Row 5 600; Row 6; Row 7 600; $b = Saved; "ТЕКСТ: включён = $($b.WallLyrics), разметка $($b.WallLyricLayout), место $($b.WallLyricWhere), по центру $($b.WallLyricCenter), размер $($b.WallLyricSize), подсветка $($b.WallLyricFill), стекло $($b.WallLyricGlass), соседние $($b.WallLyricRest)"; Shot; Row 0
  Page 4; [void][N]::GetWindowRect((Panel), [ref]$r); "ВЕРНУЛОСЬ: $($r.L),$($r.T)"
  Page 4; Shot; Row 6; "НАГРУЗКА: $((Saved).ShowLoad), раздел остался"; Shot; Row 6
  Page 5; Row 0; "СЕКУНДЫ: $((Saved).ClockSeconds)"; Shot
  Page 6; Row 0; "ПОГРУЖЕНИЕ: $((Saved).DiveWindows)"; Shot; Row 0
  Key 0x09; Shot; Key 0x09; Shot
  Row 1; $a = (Saved).LightGlass; Shot; Row 1; "ЛЁГКОЕ СТЕКЛО: $a, потом $((Saved).LightGlass)"
  Key 0x26 8; Key 0x28 2; Key 0x27; Wait-Ui 600; "ЯЗЫК СТРЕЛКОЙ: $((Saved).Language)"; Shot
  Page 4; Row 4; "ГОРОД: открылся = $((Popup 'Город') -ne 0), настройки закрылись = $((Panel) -eq 0)"
  $p = Popup 'Город'; Send $p 0x100 0x1B; Wait-Ui 300
  "БАР ЖИВ: $(-not $bar.HasExited)"
} finally { & $exe --quit | Out-Null; if (-not $bar.WaitForExit(4000)) { 'ВЫХОД: ЗАВИС'; $bar.Kill() } }
$w = $pics[0].Width; $h = $pics[0].Height; $o = [Drawing.Bitmap]::new($w * 3, $h * [Math]::Ceiling($pics.Count / 3)); $g = [Drawing.Graphics]::FromImage($o)
for ($k = 0; $k -lt $pics.Count; $k++) { $g.DrawImage($pics[$k], ($k % 3) * $w, [Math]::Floor($k / 3) * $h, $w, $h) }; $o.Save("$shots\settings.png")
if (Test-Path "$data\errors.log") { 'ОШИБКИ:'; Get-Content "$data\errors.log" -TotalCount 15 -Encoding UTF8 }
