# Снимает видео для README: свой фон и окна поверх всего на главном мониторе, около двух минут. Мышь и клавиатуру не трогает.
# Перед съёмкой закрой свой бар: двух сразу не бывает.
# Нужны Python с Pillow и imageio-ffmpeg. Итог: dist\video-<язык>\raw.mp4 и cam.txt, дальше монтирует cut.py.
param([string]$Lang = "ru", [string]$Out = "$(Split-Path (Split-Path $PSScriptRoot))\dist\video-$Lang")
trap { "ОШИБКА: $($_.Exception.GetBaseException())"; break }
$ErrorActionPreference = 'Stop'; New-Item -ItemType Directory -Force $Out | Out-Null
$root = Split-Path (Split-Path $PSScriptRoot); $data = "$Out\data"
$exe = "$root\src\bin\Release\net8.0-windows10.0.22621.0\WindowsBar.exe"
if (Test-Path $data) { Remove-Item $data -Recurse -Force }
New-Item -ItemType Directory -Force $data | Out-Null
# Обложки песен берём из Deezer на время съёмки. Порядок тот же, что в DemoSong.cs.
$n = 0; foreach ($song in 'artist:"Daft Punk" track:"Get Lucky"', 'artist:"Tame Impala" track:"The Less I Know The Better"', 'artist:"Dua Lipa" track:"Levitating"', 'artist:"Gorillaz" track:"On Melancholy Hill"', 'artist:"Kanye West" track:"Heartless"') {
  $found = (Invoke-RestMethod "https://api.deezer.com/search?limit=1&q=$([uri]::EscapeDataString($song))").data[0]
  Invoke-WebRequest $found.album.cover_big -OutFile "$data\cover-$n.jpg" -UseBasicParsing; $n++
}
python "$PSScriptRoot\art.py" $Out $Lang; if ($LASTEXITCODE) { throw 'картинки не нарисовались' }
$ffmpeg = python -c 'import imageio_ffmpeg;print(imageio_ffmpeg.get_ffmpeg_exe())'
$names = @{}; if ($Lang -ne 'ru') { Get-Content "$root\src\Languages\$Lang.txt" -Encoding UTF8 | Where-Object { $_ -match ' = ' } | ForEach-Object { $k, $v = $_ -split ' = ', 2; $names[$k] = $v } }
function Pin($n, $id) { if ($names[$n]) { $n = $names[$n] }; @{ Name = $n; Launch = "shell:AppsFolder\$id"; AppId = $id } }
$apps = @((Pin 'Проводник' 'Microsoft.Windows.Explorer'), (Pin 'Google Chrome' 'Chrome'), (Pin 'Блокнот' 'Microsoft.WindowsNotepad_8wekyb3d8bbwe!App'), (Pin 'Paint' 'Microsoft.Paint_8wekyb3d8bbwe!App'), (Pin 'Калькулятор' 'Microsoft.WindowsCalculator_8wekyb3d8bbwe!App'))
$more = @((Pin 'Камера' 'Microsoft.WindowsCamera_8wekyb3d8bbwe!App'), (Pin 'Ножницы' 'Microsoft.ScreenSketch_8wekyb3d8bbwe!App'), (Pin 'Часы' 'Microsoft.WindowsAlarms_8wekyb3d8bbwe!App'), (Pin 'Терминал' 'Microsoft.WindowsTerminal_8wekyb3d8bbwe!App'), (Pin 'Microsoft Edge' 'MSEdge'))
$apps = @(@{ Name = 'Spotify'; Launch = 'shell:AppsFolder\DemoPlayer'; AppId = 'DemoPlayer'; Exe = 'Spotify.exe' }) + $apps
$json = @{ Pins = $apps; StartPins = $apps[1..9] + $more; WeatherLatitude = 0; WeatherLongitude = 0; WeatherPlace = $(if ($Lang -eq 'ru') { 'Город' } else { 'London' }); Language = $Lang; ShowTokens = $true; DiveWindows = $true; Wallpaper = $true; WallScene = 0; ShowLoad = $true; Work = @('https://github.com', 'https://figma.com', 'C:\Projects\site', "-$((Pin 'Блокнот' '').Name)") } | ConvertTo-Json -Depth 4
[IO.File]::WriteAllText("$data\settings.json", $json)
$env:WINDOWSBAR_DATA = $data
Add-Type -AssemblyName System.Windows.Forms, System.Drawing
Add-Type -Path "$PSScriptRoot\Show.cs" -ReferencedAssemblies System.Windows.Forms, System.Drawing, System.Core
Copy-Item "$Out\photo.png" $data
$bar = $null; $rec = $null
try {
  if ($Lang -ne "ru") { [Show]::Speak("$PSScriptRoot\$Lang.txt") }
  [Show]::Prepare($Out)
  [Show]::Desk($exe, $data)
  $bar = Start-Process $exe '--try --tray --theme dark --demo' -PassThru
  Start-Sleep -Milliseconds 2500; if ($bar.HasExited) { throw "бар не запустился, код $($bar.ExitCode)" }
  [Show]::Meet()
  $i = [Diagnostics.ProcessStartInfo]::new($ffmpeg, "-hide_banner -loglevel error -y -f lavfi -i ddagrab=output_idx=0:framerate=60:draw_mouse=0 -c:v h264_nvenc -preset p5 -cq 16 `"$Out\raw.mp4`"")
  $i.UseShellExecute = $false; $i.RedirectStandardInput = $true; $rec = [Diagnostics.Process]::Start($i)
  Start-Sleep 1; if ($rec.HasExited) { throw 'запись не началась' }
  $t = [Diagnostics.Stopwatch]::StartNew(); [Show]::Play("$Out\cam.txt"); $t.Stop()
  $rec.StandardInput.Write('q'); [void]$rec.WaitForExit(15000)
  # Сцена шла столько секунд до конца записи: по этому числу монтаж находит её начало.
  [IO.File]::WriteAllText("$Out\length.txt", $t.Elapsed.TotalSeconds.ToString([Globalization.CultureInfo]::InvariantCulture))
  "снято, сцена $([int]$t.Elapsed.TotalSeconds) с, бар жив: $(-not $bar.HasExited)"
}
finally {
  if ($rec -and -not $rec.HasExited) { $rec.Kill() }
  [Show]::Finish()
  if ($bar -and -not $bar.HasExited) { & $exe --quit; if (-not $bar.WaitForExit(4000)) { $bar.Kill() } }
  if (Test-Path "$data\errors.log") { Get-Content "$data\errors.log" -TotalCount 12 }
}
