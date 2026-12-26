# Сколько видеокарты стоит бар: выдуманная музыка играет, бары на всех мониторах. Настоящий бар на это время закрывается.
# -Exe сборки, 'none' - без бара. Можно с настройками и ключами: 'путь|{json}|--ключи', пустой путь - текущая сборка. Гоняем их по кругу, берём медиану: на столе в это время что-то происходит.
# Загрузка приведена к полной частоте карты (NVIDIA), иначе числа не сравнить: в покое карта сбрасывает частоту в десять раз.
param([string[]]$Exe, [int]$Seconds = 6, [int]$Rounds = 2, [string]$Json = '{"AllScreens": true, "ShowWeather": false}', [string]$Keys = '--try --demo --theme dark')
$root = Split-Path $PSScriptRoot; $data = "$root\shots\data-gpu"
$own = "$root\src\bin\Release\net8.0-windows10.0.22621.0\WindowsBar.exe"
if (-not $Exe) { $Exe = 'none', $own }
New-Item -ItemType Directory -Force $data | Out-Null
$env:WINDOWSBAR_DATA = $data
function Stop-Bar {
  & $own --quit | Out-Null
  $t = [Diagnostics.Stopwatch]::StartNew(); while ((Get-Process WindowsBar -ErrorAction SilentlyContinue) -and $t.ElapsedMilliseconds -lt 5000) { Start-Sleep -Milliseconds 100 }
}
function Get-Median($a) { $s = @($a | Sort-Object); if ($s.Count) { $s[[int][math]::Floor($s.Count / 2)] } else { -1 } }
$dwm = (Get-Process dwm).Id; $max = [double](nvidia-smi --query-gpu=clocks.max.gr "--format=csv,noheader,nounits")
$log = "$data\clock.txt"; $found = @{}; $clocks = @{}
foreach ($r in 1..$Rounds) { foreach ($e in $Exe) {
  Stop-Bar
  if ($e -ne 'none') {
    $part = $e -split '\|'; $run = if ($part[0]) { $part[0] } else { $own }
    $(if ($part[1]) { $part[1] } else { $Json }) | Set-Content "$data\settings.json" -Encoding UTF8
    $p = Start-Process $run $(if ($part[2]) { $part[2] } else { $Keys }) -PassThru
  }
  Start-Sleep 2
  if ($e -ne 'none' -and $p.HasExited) { "${e}: не запустился, код $($p.ExitCode)"; continue }
  $smi = Start-Process nvidia-smi '--query-gpu=clocks.gr --format=csv,noheader,nounits -lms 200' -RedirectStandardOutput $log -WindowStyle Hidden -PassThru
  $use = foreach ($g in (Get-Counter "\GPU Engine(pid_${dwm}_*engtype_3D)\Utilization Percentage" -SampleInterval 1 -MaxSamples $Seconds -ErrorAction SilentlyContinue)) { ($g.CounterSamples | Measure-Object CookedValue -Sum).Sum }
  $smi.Kill(); $smi.WaitForExit()
  $c = (Get-Content $log | Where-Object { $_ -match '^\d+' } | ForEach-Object { [double]$_ } | Measure-Object -Average).Average / $max
  $found[$e] += @($use | ForEach-Object { $_ * $c }); $clocks[$e] += @([math]::Round($c * 100))
} }
Stop-Bar
foreach ($e in $Exe) { "{0}`n   dwm на полной частоте: {1:0.00}% (от {2:0.00} до {3:0.00}), частота по кругам {4}%" -f $e, (Get-Median $found[$e]), ($found[$e] | Measure-Object -Minimum).Minimum, ($found[$e] | Measure-Object -Maximum).Maximum, ($clocks[$e] -join ' и ') }