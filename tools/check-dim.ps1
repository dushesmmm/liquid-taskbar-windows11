# Видеокарта на баре, восьмая строка в разделе «Блоки» и яркость монитора, который команду не выполняет (второй монитор на 10 секунд темнеет). Около 25 секунд.
$root = Split-Path $PSScriptRoot; $data = "$root\shots\data-dim"
$exe = "$root\src\bin\Release\net8.0-windows10.0.22621.0\WindowsBar.exe"
New-Item -ItemType Directory -Force $data | Out-Null; Remove-Item "$data\errors.log" -ErrorAction SilentlyContinue
'{"WeatherLatitude": 60, "WeatherLongitude": 30, "ShowMusic": false, "ShowWeather": false, "ShowLoad": true, "ShowGpu": true}' | Set-Content "$data\settings.json" -Encoding UTF8
$env:WINDOWSBAR_DATA = $data
Add-Type -AssemblyName System.Windows.Forms, System.Drawing
Add-Type @'
using System; using System.Runtime.InteropServices;
public static class N {
  [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr FindWindow(string c, string t);
  [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern bool PostMessage(IntPtr h, uint m, IntPtr w, IntPtr l);
  [DllImport("user32.dll")] static extern int GetWindowRgn(IntPtr h, IntPtr r);
  [DllImport("gdi32.dll")] static extern IntPtr CreateRectRgn(int a, int b, int c, int d);
  [DllImport("gdi32.dll")] static extern bool PtInRegion(IntPtr r, int x, int y);
  [DllImport("gdi32.dll", CharSet = CharSet.Unicode)] static extern IntPtr CreateDCW(string d, string v, IntPtr o, IntPtr i);
  [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr d);
  [DllImport("gdi32.dll")] static extern bool GetDeviceGammaRamp(IntPtr d, ushort[] r);
  public static int[] Islands(IntPtr h) { var r = CreateRectRgn(0, 0, 0, 0); GetWindowRgn(h, r); var o = new System.Collections.Generic.List<int>(); bool was = false;
    for (int x = 0; x < 8000; x++) { bool now = PtInRegion(r, x, 67); if (now != was) o.Add(x); was = now; } return o.ToArray(); }
  public static int Light(string device) { var d = CreateDCW(device, null, IntPtr.Zero, IntPtr.Zero); var r = new ushort[768]; GetDeviceGammaRamp(d, r); DeleteDC(d); return (int)Math.Round(r[255] / 655.35); }
}
'@
function Wait-Ui($ms) { Start-Sleep -Milliseconds $ms }
function Popup($n) { [N]::FindWindow('WindowsBar.Window', "Бар: $n") }
function Send($h, $m, $x, $y, $w = 0) { [void][N]::PostMessage($h, $m, [IntPtr]$w, [IntPtr](([int]$y -shl 16) -bor [int]$x)) }
function Key($h, $k, $n = 1) { foreach ($i in 1..$n) { [void][N]::PostMessage($h, 0x100, [IntPtr]$k, [IntPtr]0) } }
function Save-Shot($n, $h) { $a = [Windows.Forms.Screen]::PrimaryScreen; $b = [Drawing.Bitmap]::new($a.Bounds.Width, $h); $g = [Drawing.Graphics]::FromImage($b)
  $g.CopyFromScreen($a.Bounds.Left, $a.WorkingArea.Bottom - $h, 0, 0, $b.Size); $b.Save("$root\shots\$n.png") }
function Lights { ([Windows.Forms.Screen]::AllScreens | ForEach-Object { "$($_.DeviceName.Substring(4))=$([N]::Light($_.DeviceName))%" }) -join ' ' }
function Start-Bar { $script:bar = Start-Process $exe '--try --theme dark' -PassThru; Wait-Ui 4500; $script:mouse = Popup 'мышь'; $script:i = [N]::Islands($mouse) }
function Open-Quick { Send $mouse 0x201 ($i[-1] - 69) 67; Send $mouse 0x202 ($i[-1] - 69) 67; Wait-Ui 1500; Popup 'быстрые настройки' }

& $exe --quit | Out-Null; Wait-Ui 900
"ДО: $(Lights)"
Start-Bar; Save-Shot 'load' 90; "ОСТРОВКОВ: $($i.Count / 2)"
# Первый ползунок - самый левый монитор. Поля окна по 40.
$q = Open-Quick; $y = 40 + 14 + 2 * 56 + 8 + 12 + 18
Send $q 0x201 95 $y 1; Send $q 0x200 94 $y 1; Send $q 0x202 94 $y; Wait-Ui 1100; "ПОЛЗУНОК НА ЧЕТВЕРТЬ: $(Lights)"
Send $q 0x201 150 $y 1; Send $q 0x202 150 $y; Wait-Ui 400; "ПОТОМ ЗА СЕРЕДИНУ: $(Lights)"; Save-Shot 'dim-quick' 540
Key $q 0x1B; Wait-Ui 400; $s = Get-Content "$data\settings.json" -Raw -Encoding UTF8 | ConvertFrom-Json; "ЗАПОМНИЛ: $(@($s.Dim.PSObject.Properties | ForEach-Object Value) -join ',')%"
& $exe --quit | Out-Null; $ok = $bar.WaitForExit(3000); Wait-Ui 200; "ВЫХОД: $ok, $(Lights)"
Start-Bar; "ПОСЛЕ ЗАПУСКА: $(Lights)"
Send $mouse 0x204 ($i[0] + 27) 67; Send $mouse 0x205 ($i[0] + 27) 67; Wait-Ui 500; $m = Popup 'меню'; Key $m 0x28; Key $m 0x0D; Wait-Ui 700
$p = Popup 'настройки'; Key $p 0x09 2; Wait-Ui 500; Save-Shot 'load-settings' 800; Key $p 0x26 9; Key $p 0x28 7; Key $p 0x0D; Wait-Ui 900
"СТРОКА ВИДЕОКАРТА: выключила = $(-not (Get-Content "$data\settings.json" -Raw -Encoding UTF8 | ConvertFrom-Json).ShowGpu), настройки остались = $((Popup 'настройки') -ne 0)"
# Бар убили: сторож возвращает яркость.
$guard = Start-Process $exe "--guard-stay $($bar.Id)" -PassThru; Wait-Ui 700; Stop-Process -Id $bar.Id -Force; [void]$guard.WaitForExit(4000); "УБИЛИ БАР, СТОРОЖ ВЕРНУЛ: $(Lights)"
if (Test-Path "$data\errors.log") { 'ОШИБКИ:'; Get-Content "$data\errors.log" -TotalCount 8 -Encoding UTF8 }
