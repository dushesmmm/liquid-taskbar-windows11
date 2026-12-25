# Проверка трея: свой значок появляется, отдаёт место, получает клики, исчезает. Около 8 секунд. Чужие значки не трогает.
$root = Split-Path $PSScriptRoot; $exe="$root\src\bin\Release\net8.0-windows10.0.22621.0\WindowsBar.exe"
$env:WINDOWSBAR_DATA="$root\shots\data-tray"; mkdir -Force $env:WINDOWSBAR_DATA | Out-Null; del "$env:WINDOWSBAR_DATA\errors.log" -EA SilentlyContinue
'{"ShowWeather": false, "ShowMusic": false}' | Set-Content "$env:WINDOWSBAR_DATA\settings.json" -Encoding UTF8
Add-Type -AssemblyName System.Windows.Forms, System.Drawing
Add-Type 'using System;using System.Runtime.InteropServices;public static class N{public struct B{public int L,T,R,Bo;}
[DllImport("user32.dll",CharSet=CharSet.Unicode)] public static extern IntPtr FindWindow(string c,string t);[DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h,out B r);
[DllImport("user32.dll")] public static extern bool PostMessageW(IntPtr h,uint m,IntPtr w,IntPtr l);
[DllImport("user32.dll")] static extern int GetWindowRgn(IntPtr h,IntPtr r);[DllImport("gdi32.dll")] static extern IntPtr CreateRectRgn(int a,int b,int c,int d);[DllImport("gdi32.dll")] static extern bool PtInRegion(IntPtr r,int x,int y);
public static int Last(IntPtr h){var r=CreateRectRgn(0,0,0,0);GetWindowRgn(h,r);int o=0;for(int x=0;x<4000;x++)if(PtInRegion(r,x,67))o=x;return o;}
[StructLayout(LayoutKind.Sequential)] public struct Id{public int Size;public IntPtr Wnd;public uint Uid;public Guid G;}
[DllImport("shell32.dll")] public static extern int Shell_NotifyIconGetRect(ref Id i,out B r);}'
function Shot($n,$x,$y,$w,$h){ $b=[Drawing.Bitmap]::new($w,$h); [Drawing.Graphics]::FromImage($b).CopyFromScreen($x,$y,0,0,$b.Size); $b.Save("$root\shots\$n.png") }
function At($x,$y){ [IntPtr][int64](($y -shl 16) -bor ($x -band 0xFFFF)) }
$ttb=(Get-Process TranslucentTB -EA SilentlyContinue).Id
& $exe --quit | Out-Null; Start-Sleep -Milliseconds 700
$p=Start-Process $exe '--try --tray --theme dark' -PassThru; Start-Sleep 3
"первым стоит наше окно: $([N]::FindWindow('Shell_TrayWnd',[NullString]::Value) -eq [N]::FindWindow('Shell_TrayWnd','Бар: трей'))"
# свой значок: приходит ли клик
$ni=[Windows.Forms.NotifyIcon]::new(); $ni.Icon=[Drawing.SystemIcons]::Shield; $ni.Text='Проверка трея'; $global:hit=''; $ni.add_MouseClick({ $global:hit += "$($_.Button) " }); $ni.Visible=$true
function Wait-Ui($ms){ $t=[Diagnostics.Stopwatch]::StartNew(); while($t.ElapsedMilliseconds -lt $ms){ [Windows.Forms.Application]::DoEvents(); Start-Sleep -Milliseconds 10 } }
Wait-Ui 500
$m=[N]::FindWindow('WindowsBar.Window','Бар: мышь'); $x=[N]::Last($m)-100
[void][N]::PostMessageW($m,0x201,0,(At $x 67)); [void][N]::PostMessageW($m,0x202,0,(At $x 67)); Wait-Ui 900
$q=[N]::FindWindow('WindowsBar.Window','Бар: быстрые настройки'); $r=New-Object N+B; [void][N]::GetWindowRect($q,[ref]$r)
"панель: $($q -ne 0), $($r.R-$r.L)x$($r.Bo-$r.T)"
$panel=$q; $ar=At (40+14+18) ($r.Bo-$r.T-40-26); [void][N]::PostMessageW($panel,0x202,0,$ar); Wait-Ui 600
Shot 'tray' $r.L $r.T ($r.R-$r.L) ($r.Bo-$r.T)
$q=[N]::FindWindow('WindowsBar.Window','Бар: значки'); [void][N]::GetWindowRect($q,[ref]$r); "значки: $($q -ne 0), $($r.R-$r.L)x$($r.Bo-$r.T)"
$bf=[Reflection.BindingFlags]'NonPublic,Instance'; $id=New-Object N+Id; $id.Size=[Runtime.InteropServices.Marshal]::SizeOf([type][N+Id])
$id.Wnd=$ni.GetType().GetField('window',$bf).GetValue($ni).Handle; $id.Uid=$ni.GetType().GetField('id',$bf).GetValue($ni); $z=New-Object N+B
"место значка: код $([N]::Shell_NotifyIconGetRect([ref]$id,[ref]$z)), в панели = $($z.L -gt $r.L -and $z.R -lt $r.R -and $z.T -gt $r.T -and $z.Bo -lt $r.Bo) окно $($r.L),$($r.T),$($r.R),$($r.Bo) значок $($z.L),$($z.T),$($z.R),$($z.Bo); панель жива = $([N]::FindWindow("WindowsBar.Window","Бар: значки") -eq $q)"
$l=At ([int](($z.L+$z.R)/2)-$r.L) ([int](($z.T+$z.Bo)/2)-$r.T)
[void][N]::PostMessageW($q,0x202,0,$l); Wait-Ui 300; [void][N]::PostMessageW($q,0x205,0,$l); Wait-Ui 300; "клики дошли: $global:hit"
$ni.Text='Новая подпись'; Wait-Ui 200; [void][N]::PostMessageW($q,0x200,0,$l); Wait-Ui 200; Shot 'tray2' $r.L $r.T ($r.R-$r.L) ($r.Bo-$r.T)
$ni.Visible=$false; $ni.Dispose(); Wait-Ui 300; Shot 'tray3' $r.L $r.T ($r.R-$r.L) ($r.Bo-$r.T)
$q=[N]::FindWindow('WindowsBar.Window','Бар: значки'); [void][N]::PostMessageW($q,0x100,0x1B,0); Wait-Ui 300; "Esc: значки закрылись = $([N]::FindWindow('WindowsBar.Window','Бар: значки') -eq 0), панель осталась = $([N]::FindWindow('WindowsBar.Window','Бар: быстрые настройки') -eq $panel)"
& $exe --quit | Out-Null; if($p.WaitForExit(3000)){"вышел: True $($p.ExitCode)"}else{"вышел: ЗАВИС"; Stop-Process -Id $p.Id -Force}; "TranslucentTB жив: $((Get-Process TranslucentTB -EA SilentlyContinue).Id -eq $ttb)"
if(Test-Path "$env:WINDOWSBAR_DATA\errors.log"){ Get-Content "$env:WINDOWSBAR_DATA\errors.log" -TotalCount 10 -Encoding UTF8 }
