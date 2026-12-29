# Не пропадает ли бар зря: окно во весь экран на миг и надолго, снятое «поверх всех», спрятанное окно. Около 15 секунд, работающий бар закрывает.
$root = Split-Path $PSScriptRoot
$exe="$root\src\bin\Release\net8.0-windows10.0.22621.0\WindowsBar.exe"; $data="$root\shots\data-stay"
New-Item -ItemType Directory -Force $data | Out-Null; Remove-Item "$data\*.log" -EA SilentlyContinue
'{"ShowMusic": false, "ShowWeather": false}' | Set-Content "$data\settings.json" -Encoding UTF8; $env:WINDOWSBAR_DATA=$data
Add-Type -AssemblyName System.Windows.Forms, System.Drawing
Add-Type 'using System;using System.Runtime.InteropServices;public static class V{[DllImport("user32.dll")]static extern bool SetProcessDPIAware();static V(){SetProcessDPIAware();}[DllImport("user32.dll",CharSet=CharSet.Unicode)]public static extern IntPtr FindWindow(string c,string t);[DllImport("user32.dll")]public static extern bool IsWindowVisible(IntPtr h);[DllImport("user32.dll")]public static extern bool ShowWindow(IntPtr h,int c);[DllImport("user32.dll")]public static extern bool SetWindowPos(IntPtr h,IntPtr a,int x,int y,int w,int g,uint f);[DllImport("user32.dll")]public static extern int GetWindowLong(IntPtr h,int i);}'
function W($ms){$t=[Diagnostics.Stopwatch]::StartNew();while($t.ElapsedMilliseconds -lt $ms){[Windows.Forms.Application]::DoEvents();Start-Sleep -Milliseconds 10}}
& $exe --quit|Out-Null; Start-Sleep 1
$bar=Start-Process $exe '--try --theme dark' -PassThru; W 2500
$h=[V]::FindWindow('WindowsBar.Window','Бар'); $m=[V]::FindWindow('WindowsBar.Window','Бар: мышь')
function New-Full { $f=[Windows.Forms.Form]@{Text='Проверка';FormBorderStyle='None';StartPosition='Manual';Bounds=[Windows.Forms.Screen]::PrimaryScreen.Bounds;BackColor='#274060';TopMost=$true}; $f.Show(); $f }
$f=New-Full; $min=$true; $t=[Diagnostics.Stopwatch]::StartNew(); while($t.ElapsedMilliseconds -lt 150){W 10; $min=$min -and [V]::IsWindowVisible($m)}; $f.Close(); W 900; "МИГ: не прятался = $($min -and [V]::IsWindowVisible($m))"
$f=New-Full; W 2500; "НАДОЛГО: спрятан = $(-not [V]::IsWindowVisible($h))"; $f.Close(); W 1600; "ЗАКРЫЛИ: виден = $([V]::IsWindowVisible($h))"
[void][V]::SetWindowPos($h,[IntPtr](-2),0,0,0,0,0x13); W 1500; "СНЯЛИ ПОВЕРХ ВСЕХ: вернул = $(([V]::GetWindowLong($h,-20) -band 8) -ne 0)"
[void][V]::ShowWindow($h,0); W 1500; "СПРЯТАЛИ ОКНО: вернул = $([V]::IsWindowVisible($h))"
& $exe --quit|Out-Null; [void]$bar.WaitForExit(4000)
Get-Content "$data\bar.log" -Encoding UTF8 -EA SilentlyContinue; if(Test-Path "$data\errors.log"){Get-Content "$data\errors.log" -Encoding UTF8 -TotalCount 12}else{'ОШИБОК НЕТ'}