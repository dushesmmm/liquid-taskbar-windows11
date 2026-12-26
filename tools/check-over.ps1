# Режим «Поверх окон»: развёрнутые окна доходят до низа, бар виден, после выхода и после убийства бара всё как было. Около 20 секунд.
# Родная панель на это время прячется. Чужие окна не трогает, но развёрнутые вырастут и вернутся.
$root = Split-Path $PSScriptRoot; $exe = "$root\src\bin\Release\net8.0-windows10.0.22621.0\WindowsBar.exe"
$data = "$root\shots\data-over"; New-Item -ItemType Directory -Force $data | Out-Null; Remove-Item "$data\errors.log" -EA SilentlyContinue
'{"AllScreens": true, "ShowWeather": false, "ShowMusic": false, "OverWindows": true}' | Set-Content "$data\settings.json" -Encoding UTF8; $env:WINDOWSBAR_DATA = $data
Add-Type -AssemblyName System.Windows.Forms, System.Drawing
Add-Type @"
using System; using System.Runtime.InteropServices;
public static class O { [StructLayout(LayoutKind.Sequential)] struct A { public int S; public IntPtr H; public uint C; public int E, L, T, R, B; public IntPtr P; }
  [DllImport("shell32.dll")] static extern IntPtr SHAppBarMessage(uint m, ref A a);
  public static int State() { var a = new A(); a.S = Marshal.SizeOf(typeof(A)); return (int)SHAppBarMessage(4, ref a); }
  [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr FindWindow(string c, string t);
  [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h); }
"@
function Wait-Ui($ms) { $t = [Diagnostics.Stopwatch]::StartNew(); while ($t.ElapsedMilliseconds -lt $ms) { [Windows.Forms.Application]::DoEvents(); Start-Sleep -Milliseconds 10 } }
function Now { "занято снизу $(([Windows.Forms.Screen]::AllScreens | ForEach-Object { $_.Bounds.Bottom - $_.WorkingArea.Bottom }) -join ' и '), окно до низа не доходит на $($form.RectangleToScreen($form.ClientRectangle).Bottom | ForEach-Object { [Windows.Forms.Screen]::PrimaryScreen.Bounds.Bottom - $_ })" }
& $exe --quit | Out-Null; Start-Sleep 1
$was = [O]::State(); "ДО: автоскрытие $($was -band 1)"
$form = [Windows.Forms.Form]@{ Text = 'Проверка места'; StartPosition = 'Manual'; Left = 100; Top = 100; BackColor = 'SteelBlue' }; $form.Show(); $form.WindowState = 'Maximized'
foreach ($how in 'выход', 'убит') {
  $bar = Start-Process $exe '--theme dark' -PassThru; Wait-Ui 3000
  $s = [Windows.Forms.Screen]::PrimaryScreen.Bounds; $i = [Drawing.Bitmap]::new(1200, 90); [Drawing.Graphics]::FromImage($i).CopyFromScreen($s.X + 360, $s.Bottom - 90, 0, 0, $i.Size); $i.Save("$root\shots\over.png")
  "РЕЖИМ ВКЛЮЧЁН: $(Now), автоскрытие $([O]::State() -band 1), родная панель видна $([O]::IsWindowVisible([O]::FindWindow('Shell_TrayWnd', $null)))"
  if ($how -eq 'выход') { & $exe --quit | Out-Null; if (-not $bar.WaitForExit(3000)) { 'ЗАВИС'; $bar.Kill() }; Wait-Ui 1200 } else { $bar.Kill(); Wait-Ui 4500 }
  "ПОСЛЕ ($how): $(Now), автоскрытие как было $([O]::State() -eq $was), записи убраны $(-not (Test-Path "$data\taskbar*.txt"))"
}
$form.Close()
if (Test-Path "$data\errors.log") { 'ОШИБКИ:'; Get-Content "$data\errors.log" -TotalCount 8 -Encoding UTF8 }