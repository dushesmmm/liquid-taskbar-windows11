# Собирает установщик: dist\LiquidTaskbarSetup.exe. Бар и .NET 8 лежат внутри. Нужен только .NET SDK 8.
param([string]$Version = '1.0.0')
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
# После обновления бар показывает «Что нового». Без текста о новой версии выпуск не собираем.
if ($PSBoundParameters.ContainsKey('Version')) { Get-ChildItem "$root\src\News\*.txt" | ForEach-Object { if (-not (Select-String -LiteralPath $_.FullName -SimpleMatch "# $Version" -Quiet)) { throw "в $($_.Name) нет новостей версии $Version" } } }
$work = "$root\dist\work"; $app = "$work\app"
if (Test-Path $work) { Remove-Item $work -Recurse -Force }
New-Item -ItemType Directory -Force $work | Out-Null
# Своя папка сборки: иначе файлы с .NET внутри перемешаются с обычной сборкой из src\bin.
dotnet publish "$root\src" -c Release -o $app --artifacts-path "$work\build" -v q -nologo -p:SelfContained=true -p:Version=$Version -p:DebugType=none
if ($LASTEXITCODE) { throw 'бар не собрался' }
Copy-Item "$root\LICENSE" $app

$sdk = (& dotnet --list-sdks | Where-Object { $_ -match '^8\.' } | Select-Object -Last 1) -replace '^(\S+) \[(.+)\]$', '$2\$1'
$net = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
$refs = 'mscorlib', 'System', 'System.Core', 'System.Xaml', 'System.Xml', 'Microsoft.CSharp', 'System.IO.Compression', 'System.IO.Compression.FileSystem', 'System.Web.Extensions' | ForEach-Object { "/r:$net\$_.dll" }
$refs += 'WindowsBase', 'PresentationCore', 'PresentationFramework' | ForEach-Object { "/r:$net\WPF\$_.dll" }
"using System.Reflection; [assembly: AssemblyVersion(`"$Version.0`")] [assembly: AssemblyFileVersion(`"$Version.0`")] [assembly: AssemblyTitle(`"Liquid Taskbar`")] [assembly: AssemblyProduct(`"Liquid Taskbar`")] [assembly: AssemblyCompany(`"dushesmmm`")] [assembly: AssemblyCopyright(`"MIT, dushesmmm`")]" | Set-Content "$work\Info.cs" -Encoding UTF8
$langs = Get-ChildItem "$root\src\Languages\*.txt" | ForEach-Object { "/res:$($_.FullName),lang.$($_.BaseName)" }
function Build($out, $more) {
  & dotnet "$sdk\Roslyn\bincore\csc.dll" /nologo /noconfig /nostdlib /target:winexe /platform:x64 /optimize "/win32icon:$root\src\app.ico" /langversion:latest "/win32manifest:$PSScriptRoot\setup.manifest" "/out:$out" $refs $more $langs "$PSScriptRoot\Setup.cs" "$PSScriptRoot\View.cs" "$PSScriptRoot\Lang.cs" "$work\Info.cs"
  if ($LASTEXITCODE) { throw "не собрался $out" }
}
Build "$app\Uninstall.exe" @()
Add-Type -AssemblyName System.IO.Compression.FileSystem
[IO.Compression.ZipFile]::CreateFromDirectory($app, "$work\app.zip", 'Optimal', $false)
Build "$root\dist\LiquidTaskbarSetup.exe" @("/res:$work\app.zip,app.zip", "/res:$PSScriptRoot\Window.xaml,window.xaml")
$f = Get-Item "$root\dist\LiquidTaskbarSetup.exe"
"готово: $($f.FullName), $([math]::Round($f.Length / 1MB)) МБ, внутри $([math]::Round((Get-ChildItem $app -Recurse | Measure-Object Length -Sum).Sum / 1MB)) МБ"
"SHA256 $((Get-FileHash $f.FullName).Hash)"
