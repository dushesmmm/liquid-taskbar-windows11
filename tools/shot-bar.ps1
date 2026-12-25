# Снимок бара на пустом фоне, увеличенный втрое: смотреть отступы. Настройки свои, 6 секунд.
param([int]$Height = 44, [string]$Theme = 'dark')
$root = Split-Path $PSScriptRoot; $exe = "$root\src\bin\Release\net8.0-windows10.0.22621.0\WindowsBar.exe"; $data = "$root\shots\data-bar"
New-Item -ItemType Directory -Force $data | Out-Null
"{`"WeatherLatitude`": 60, `"WeatherLongitude`": 30, `"BarHeight`": $Height}" | Set-Content "$data\settings.json" -Encoding UTF8
Add-Type -AssemblyName System.Windows.Forms, System.Drawing
$b = [Windows.Forms.Screen]::PrimaryScreen.Bounds; $w = [Windows.Forms.Screen]::PrimaryScreen.WorkingArea
$f = New-Object Windows.Forms.Form -Property @{ FormBorderStyle = 'None'; StartPosition = 'Manual'; Location = "0,$($w.Bottom - 110)"; Size = "$($b.Width),110"; BackColor = '#26415e'; TopMost = $true; ShowInTaskbar = $false }
$f.Show(); $env:WINDOWSBAR_DATA = $data
& $exe --quit | Out-Null
$p = Start-Process $exe "--try --theme $Theme" -PassThru
$t = [Diagnostics.Stopwatch]::StartNew(); while ($t.ElapsedMilliseconds -lt 4000) { [Windows.Forms.Application]::DoEvents(); Start-Sleep -Milliseconds 20 }
$i = [Drawing.Bitmap]::new($b.Width, 110); [Drawing.Graphics]::FromImage($i).CopyFromScreen(0, $w.Bottom - 110, 0, 0, $i.Size); $i.Save("$root\shots\bar-$Height-$Theme.png")
& $exe --quit | Out-Null; [void]$p.WaitForExit(3000); $f.Close(); "ВЫХОД: код $($p.ExitCode)"
