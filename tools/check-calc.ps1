# Проверка калькулятора: открыть с бара, набрать, посчитать, история, светлая тема. Около 15 секунд, буфер обмена не трогает.
# Клавиши шлёт прямо в окно. Картинка: shots\calc.png. Запускать после сборки, свой бар закрыть.
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot; $shots = "$root\shots"; $data = "$shots\data-calc"
$exe = "$root\src\bin\Release\net8.0-windows10.0.22621.0\WindowsBar.exe"
New-Item -ItemType Directory -Force $data | Out-Null
Remove-Item "$data\errors.log", "$data\calc-history.txt" -ErrorAction SilentlyContinue
'{"ShowMusic":false,"ShowWeather":false,"ShowTokens":false,"Pins":[{"Name":"Калькулятор","Launch":"shell:AppsFolder\\Microsoft.WindowsCalculator_8wekyb3d8bbwe!App","AppId":"CheckCalc"}]}' | Set-Content "$data\settings.json" -Encoding UTF8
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
function Wait-Ui($ms) { Start-Sleep -Milliseconds $ms }
function Send($h, $m, $w, $l = 0) { [void][N]::PostMessage($h, $m, [IntPtr][int]$w, [IntPtr][int64]$l) }
function Popup { [N]::FindWindow('WindowsBar.Window', 'Бар: калькулятор') }
function Type-Text($s) { foreach ($c in $s.ToCharArray()) { Send (Popup) 0x102 ([int]$c); Wait-Ui 40 } }
$sheet = [Drawing.Bitmap]::new(380 * 8, 560); $paint = [Drawing.Graphics]::FromImage($sheet); $script:shot = 0
function Save-Shot { $r = New-Object N+Box; [void][N]::GetWindowRect((Popup), [ref]$r); $paint.CopyFromScreen($r.L, $r.T, 380 * $script:shot++, 0, [Drawing.Size]::new([Math]::Min(380, $r.R - $r.L), [Math]::Min(560, $r.B - $r.T))) }
function Open-Calc { $m = [N]::FindWindow('WindowsBar.Window', 'Бар: мышь'); $i = [N]::Islands($m); $x = $i[2] + 24 <# закреплённый стоит первым, дальше чужие открытые программы #>; $at = (67 -shl 16) -bor $x; Send $m 0x201 0 $at; Send $m 0x202 0 $at; Wait-Ui 600 }
$bad = 0
foreach ($theme in 'dark', 'light') {
  & $exe --quit | Out-Null; Start-Sleep 1
  $bar = Start-Process $exe "--try --theme $theme" -PassThru; Wait-Ui 1800
  if ($bar.HasExited) { "ЗАПУСК: упал, код $($bar.ExitCode)"; exit 1 }
  Open-Calc
  if ((Popup) -eq 0) { "$theme`: ОКНО НЕ ОТКРЫЛОСЬ"; $bad++; continue }
  if ($theme -eq 'dark') { Save-Shot }
  Type-Text '1250*12%'; Wait-Ui 300; Save-Shot
  Send (Popup) 0x102 13; Wait-Ui 500; Save-Shot
  if ($theme -eq 'dark') {
    $r = New-Object N+Box; $at = ((40 + 28) -shl 16) -bor (40 + 28); Type-Text 'C'; Send (Popup) 0x100 0x2E; Type-Text '(18+24)*3'; Send (Popup) 0x102 13; Send (Popup) 0x201 0 $at; Send (Popup) 0x202 0 $at; Wait-Ui 500; Save-Shot
    Send (Popup) 0x100 0x1B; Wait-Ui 300
    # Кнопка мышью: 7 стоит вторым рядом слева. В окне есть запас под тень, 40 точек.
    Type-Text '1/0'; Wait-Ui 300; Save-Shot
    Send (Popup) 0x100 0x1B; Wait-Ui 400; if ((Popup) -ne 0) { 'Esc НЕ ЗАКРЫЛ'; $bad++ }
    Open-Calc; $at = ((40 + 112 + 66 + 29) -shl 16) -bor (40 + 18 + 29); Send (Popup) 0x201 0 $at; Send (Popup) 0x202 0 $at; Wait-Ui 60; Type-Text '+123456789*98765432'; Wait-Ui 300; Save-Shot
    "в файле истории: $((Get-Content "$data\calc-history.txt") -join '; ')"
  }
}
& $exe --quit | Out-Null; $sheet.Save("$shots\calc.png")
if (Test-Path "$data\errors.log") { 'ОШИБКИ:'; Get-Content "$data\errors.log" -TotalCount 12 } elseif (!$bad) { 'ошибок нет' }
