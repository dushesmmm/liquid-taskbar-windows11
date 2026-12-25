# Замер: сколько бар запускается и сколько ест. -Exe другая сборка, -Starts сколько запусков, -Idle секунд покоя.
# Настройки свои, выдуманные. Около 35 секунд.
param([string]$Exe, [int]$Starts = 6, [int]$Idle = 12, [string]$Name = 'сейчас')
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot; $data = "$root\shots\data-speed"
if (-not $Exe) { $Exe = "$root\src\bin\Release\net8.0-windows10.0.22621.0\WindowsBar.exe" }
New-Item -ItemType Directory -Force $data | Out-Null
'{"AllScreens": true, "ShowWeather": false}' | Set-Content "$data\settings.json" -Encoding UTF8
$env:WINDOWSBAR_DATA = $data
Add-Type @"
using System; using System.Text; using System.Diagnostics; using System.Runtime.InteropServices;
public static class M {
  delegate bool P(IntPtr h, IntPtr l);
  [DllImport("user32.dll")] static extern bool EnumWindows(P p, IntPtr l);
  [DllImport("user32.dll")] static extern int GetWindowThreadProcessId(IntPtr h, out int pid);
  [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
  [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowTextW(IntPtr h, StringBuilder b, int n);
  [DllImport("dwmapi.dll")] static extern int DwmFlush();
  public static int Visible(int pid) { int n = 0; EnumWindows((h, l) => { int p; GetWindowThreadProcessId(h, out p); if (p == pid && IsWindowVisible(h)) { var b = new StringBuilder(99); GetWindowTextW(h, b, 99); if (b.ToString().StartsWith("Бар")) n++; } return true; }, IntPtr.Zero); return n; }
  // Время от запуска процесса до первого видимого окна бара.
  public static double[] Start(string exe, out Process p) {
    var w = Stopwatch.StartNew(); p = Process.Start(new ProcessStartInfo(exe, "--try --theme dark") { UseShellExecute = false });
    while (Visible(p.Id) == 0) { if (p.HasExited || w.ElapsedMilliseconds > 8000) return new double[] { -1, 0 }; System.Threading.Thread.Sleep(1); }
    DwmFlush(); double t = w.Elapsed.TotalMilliseconds; p.Refresh(); return new double[] { t, p.TotalProcessorTime.TotalMilliseconds };
  }
}
"@
function Stop-Bar($p) { & $Exe --quit | Out-Null; if (-not $p.WaitForExit(4000)) { Stop-Process -Id $p.Id -Force; 'завис при выходе' } ; Start-Sleep -Milliseconds 400 }
& $Exe --quit | Out-Null; Start-Sleep 1
$times = @(); $cpu = @()
foreach ($i in 1..$Starts) { $p = $null; $r = [M]::Start($Exe, [ref]$p); $times += $r[0]; $cpu += $r[1]; if ($i -lt $Starts) { Start-Sleep -Milliseconds 700; Stop-Bar $p } }
$sorted = $times | Sort-Object
"[$Name] ЗАПУСК: обычно {0:0} мс (от {1:0} до {2:0}, первый {3:0}), процессора {4:0} мс" -f $sorted[[int][math]::Floor($sorted.Count / 2)], $sorted[0], $sorted[-1], $times[0], (($cpu | Measure-Object -Average).Average)
Start-Sleep 5; $p.Refresh(); $c = $p.TotalProcessorTime; $w = [Diagnostics.Stopwatch]::StartNew(); Start-Sleep $Idle; $p.Refresh()
$load = ($p.TotalProcessorTime - $c).TotalMilliseconds / $w.Elapsed.TotalMilliseconds / [Environment]::ProcessorCount * 100
$own = 0; try { $own = (Get-CimInstance Win32_PerfRawData_PerfProc_Process -Filter "IDProcess=$($p.Id)").WorkingSetPrivate / 1MB } catch {}
$gpu = 0; try { $gpu = (Get-CimInstance Win32_PerfRawData_GPUPerformanceCounters_GPUProcessMemory | Where-Object Name -like "pid_$($p.Id)_*" | Measure-Object DedicatedUsage -Sum).Sum / 1MB } catch {}
"[$Name] ПОКОЙ: процессор {0:0.000}%, память {1:0} МБ своей в ОЗУ, {2:0} МБ с общими библиотеками, {3:0} МБ выделено, видеопамять {4:0} МБ, потоков {5}, дескрипторов {6}" -f $load, $own, ($p.WorkingSet64 / 1MB), ($p.PrivateMemorySize64 / 1MB), $gpu, $p.Threads.Count, $p.HandleCount
Stop-Bar $p
