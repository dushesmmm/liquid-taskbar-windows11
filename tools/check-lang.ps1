# Открывает панели бара на нужном языке и собирает их в shots\lang-<язык>.png: смотреть, влезли ли надписи.
# Данные выдуманные (--demo), мышь не трогает. Пример: tools\check-lang.ps1 -Lang en
param([string]$Lang = 'en')
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot; $shots = "$root\shots"; $data = "$shots\data-lang"
$exe = "$root\src\bin\Release\net8.0-windows10.0.22621.0\WindowsBar.exe"
if (Test-Path $data) { Remove-Item $data -Recurse -Force }
New-Item -ItemType Directory -Force $data | Out-Null
[IO.File]::WriteAllText("$data\settings.json", "{`"Language`":`"$Lang`",`"WeatherLatitude`":0,`"WeatherLongitude`":0,`"ShowTokens`":true,`"ShowLoad`":true,`"Pins`":[],`"Work`":[`"https://github.com`",`"C:\\Projects\\site`"]}")
$env:WINDOWSBAR_DATA = $data
Add-Type -AssemblyName System.Drawing, System.Windows.Forms
Add-Type @'
using System; using System.Runtime.InteropServices; using System.Collections.Generic;
public static class L {
  public struct Box { public int L, T, R, B; }
  [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr FindWindow(string c, string t);
  [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out Box r);
  [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern bool PostMessage(IntPtr h, uint m, IntPtr w, IntPtr l);
  [DllImport("user32.dll")] static extern int GetWindowRgn(IntPtr h, IntPtr r);
  [DllImport("gdi32.dll")] static extern IntPtr CreateRectRgn(int a, int b, int c, int d);
  [DllImport("gdi32.dll")] static extern bool PtInRegion(IntPtr r, int x, int y);
  public static int[] Islands(IntPtr h) {
    var r = CreateRectRgn(0, 0, 0, 0); GetWindowRgn(h, r); var o = new List<int>(); bool was = false;
    for (int x = 0; x < 8000; x++) { bool now = PtInRegion(r, x, 67); if (now != was) o.Add(x); was = now; }
    return o.ToArray();
  }
}
'@
$pics = [Collections.Generic.List[Drawing.Bitmap]]::new()
function Popup($n) { [L]::FindWindow('WindowsBar.Window', "Бар: $n") }
function Post($h, $m, $w, $x = 0, $y = 0) { [void][L]::PostMessage($h, $m, [IntPtr]$w, [IntPtr][int64](([int]$y -shl 16) -bor ([int]$x -band 0xFFFF))) }
function Click($h, $x, $y, $m = 0x201) { Post $h $m 0 $x $y; Post $h ($m + 1) 0 $x $y; Start-Sleep -Milliseconds 550 }
function Shot($n, [switch]$Keep) {
  $h = Popup $n; if ($h -eq 0) { "НЕТ ОКНА: $n"; return }
  $r = New-Object L+Box; [void][L]::GetWindowRect($h, [ref]$r)
  $b = [Drawing.Bitmap]::new($r.R - $r.L - 60, $r.B - $r.T - 60); $g = [Drawing.Graphics]::FromImage($b); $g.CopyFromScreen($r.L + 30, $r.T + 30, 0, 0, $b.Size); $pics.Add($b)
  if (-not $Keep) { Post $h 0x100 0x1B; Start-Sleep -Milliseconds 250 }
}
& $exe --quit | Out-Null; Start-Sleep 1
$back = [Windows.Forms.Form]@{ FormBorderStyle = 'None'; StartPosition = 'Manual'; Bounds = [Drawing.Rectangle]::new(200, 100, 1500, 900); BackColor = '#28324a'; ShowInTaskbar = $false; TopMost = $true }
$back.Show(); [Windows.Forms.Application]::DoEvents()
$bar = Start-Process $exe '--try --theme dark --demo' -PassThru; Start-Sleep 3
try {
  $mouse = Popup 'мышь'; $core = Popup 'ядро'; $i = [L]::Islands($mouse); $n = $i.Length; $end = $i[$n - 1]
  $r = New-Object L+Box; [void][L]::GetWindowRect($mouse, [ref]$r)
  $b = [Drawing.Bitmap]::new($end - $i[0] + 20, 60); [Drawing.Graphics]::FromImage($b).CopyFromScreen($r.L + $i[0] - 10, $r.T + 37, 0, 0, $b.Size); $pics.Add($b)
  Click $mouse ($i[0] + 26) 67 0x204; Shot 'меню'
  Click $mouse ($end - 32) 67 0x204; Shot 'меню'
  Click $mouse ($end - 32) 67; Shot 'календарь'
  Click $mouse ($end - 105) 67; Shot 'погода'
  Click $mouse ($end - 105) 67 0x204; Post (Popup 'меню') 0x100 0x28; Post (Popup 'меню') 0x100 0x0D; Start-Sleep -Milliseconds 500; Shot 'Город'
  Click $mouse ($i[$n - 4] + 20) 67; Shot 'меню'
  Click $mouse ($i[2] + 60) 67 0x204; Shot 'меню'
  Click $mouse ($i[$n - 2] + 24) 67; $q = Popup 'быстрые настройки'; Shot 'быстрые настройки' -Keep
  Click $q 201 85; Shot 'Wi-Fi'; Post (Popup 'быстрые настройки') 0x100 0x1B; Start-Sleep -Milliseconds 300
  Click $mouse ($i[$n - 2] + 24) 67; $q = Popup 'быстрые настройки'; Click $q 344 369 0x204; Shot 'Работа'; $q = Popup 'быстрые настройки'; if ($q -ne 0) { Post $q 0x100 0x1B; Start-Sleep -Milliseconds 300 }
  Click $mouse ($i[0] + 26) 67; Shot 'пуск' -Keep; foreach ($c in 'display'.ToCharArray()) { Post (Popup 'пуск') 0x102 ([int]$c) }; Start-Sleep -Milliseconds 700; Shot 'пуск'
  Post $core 0x312 11; Start-Sleep -Milliseconds 900; Shot 'Буфер обмена'
  Click $mouse ($i[0] + 26) 67 0x204; $m = Popup 'меню'; Post $m 0x100 0x28; Post $m 0x100 0x0D; Start-Sleep -Milliseconds 500; foreach ($k in 1..6) { Shot 'настройки' -Keep; Post (Popup 'настройки') 0x100 0x09; Start-Sleep -Milliseconds 300 }; Post (Popup 'настройки') 0x100 0x1B
  "бар жив: $(-not $bar.HasExited)"
}
finally { & $exe --quit; if (-not $bar.WaitForExit(4000)) { $bar.Kill() }; $back.Close() }
# Кладём рядами шириной до 1900.
$x = 0; $y = 0; $tall = 0; $o = [Drawing.Bitmap]::new(1900, 2400); $g = [Drawing.Graphics]::FromImage($o)
foreach ($p in $pics) { if ($x + $p.Width -gt 1900) { $x = 0; $y += $tall + 8; $tall = 0 }; $g.DrawImage($p, $x, $y, $p.Width, $p.Height); $x += $p.Width + 8; $tall = [Math]::Max($tall, $p.Height) }
$o.Clone([Drawing.Rectangle]::new(0, 0, 1900, [Math]::Min(2400, $y + $tall)), $o.PixelFormat).Save("$shots\lang-$Lang.png"); "картинка: shots\lang-$Lang.png"
if (Test-Path "$data\errors.log") { Get-Content "$data\errors.log" -TotalCount 8 }
