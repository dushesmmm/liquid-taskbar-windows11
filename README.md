<p align="center"><img src="docs/images/icon.png" width="96" alt=""></p>
<h1 align="center">Liquid Taskbar</h1>
<p align="center">A glass bar that replaces the Windows 11 taskbar. It has its own Start, search, music and quick settings.</p>
<p align="center"><a href="https://github.com/dushesmmm/liquid-taskbar-windows11/releases/latest"><b>Download</b></a> · <a href="README.ru.md">Русский</a></p>

<p align="center"><a href="#video"><img src="docs/images/demo.webp" width="800" alt="The bar at work: window previews, search, music, quick settings"></a></p>

## Try it for 15 minutes

Swapping your taskbar for a stranger's program is a leap, so the installer has a **Try for 15 minutes** button.

The bar takes the taskbar's place but does not add itself to startup. After 15 minutes it asks whether to stay. Choose "Delete" and it removes itself along with its settings, and the Windows taskbar comes back. If you decide sooner, right-click the bar: "Quit" brings the taskbar back at once, "Keep the bar" ends the trial.

<p align="center"><img src="docs/images/trial.png" width="420" alt="Dialog: 15 minutes are up. Keep the bar?"></p>

## Video

https://github.com/user-attachments/assets/9dd75c17-cd22-4ac4-8e78-3dcb15a1dda3

## Install

1. Get `LiquidTaskbarSetup.exe` from [releases](https://github.com/dushesmmm/liquid-taskbar-windows11/releases/latest).
2. Windows will most likely show a blue SmartScreen window, because the program has no paid signature. Click "More info", then "Run anyway". If you would rather not take my word for it, build it yourself, see below.
3. Pick the parts you want and a city for the weather.

You don't need admin rights, and .NET 8 is included. The bar installs to `%LOCALAPPDATA%\Programs\LiquidTaskbar`. Remove it in Settings, Installed apps.

<p align="center"><img src="docs/images/setup.png" width="620" alt="Installer with a list of parts"></p>

## What it does

**Apps.** Hover over an icon for live window previews. Hover over a preview and the other windows step aside. Right-click for the app's tasks and recent files. Icons and whole blocks can be dragged around.

**Start and search.** Finds apps, files and Windows settings. Forgives typos (`calcluator`) and knows shortcuts: `ds`, `tg`, `gh`. Does math: `1250*12%`.

**Music.** Cover, scrolling title and bars that follow the sound. It shows Spotify, and when Spotify is silent, a browser or any other player that tells Windows what is playing. Click the bars to pause, click the song to open the player.

**Quick settings.** Wi-Fi and Bluetooth with their own lists, speakers and microphone, brightness for each monitor, color picker, tray icons. The Work button opens your set of sites, folders and apps in one click.

**Instead of the system windows.** Alt+Tab, Win+Tab, Win+V with pinned items on top, volume popup.

**Small things.** Network speed when you hover over Wi-Fi, volume by mouse wheel, five-day weather, calendar, CPU and memory, Claude Code usage. Space on a picture in File Explorer previews it.

**Look.** Dark and light themes, clear or color icons, adjustable height, spacing and glass transparency. The glass can be turned off.

| | |
| :---: | :---: |
| ![Search](docs/images/search.png) | ![Quick settings](docs/images/quick.png) |
| ![Alt+Tab](docs/images/alttab.png) | ![Network speed](docs/images/network.png) |

Right-click the bar and open "Bar settings" to turn any of this on or off.

## Languages

English, Russian and Simplified Chinese. The language follows Windows. You can switch it at the top of the installer, and later in the bar menu. The Chinese text has not been checked by a native speaker yet. Each language is one text file in [src/Languages](src/Languages), so adding yours is a single pull request.

## Where it was tested

Windows 11 Home build 26300, two 1920x1080 monitors at 100% scale, NVIDIA RTX 4060. I have no other computer.

Not tested: scaling above 100%, monitors with different scaling, tablets, AMD and Intel graphics, ARM. If it works or breaks for you, [tell me](https://github.com/dushesmmm/liquid-taskbar-windows11/issues) and I will add it here.

On my computer the bar starts in 0.2 seconds, uses about 35 MB of its own memory and up to 0.3% of the CPU when idle.

Missing: notification center, input language switcher, virtual desktops in Win+Tab. Windows 10 is not supported.

## If something goes wrong

The bar brings the Windows taskbar back when you quit it. If it crashes, a separate guard process does that. As a last resort press Win+R and run:

```
%LOCALAPPDATA%\Programs\LiquidTaskbar\WindowsBar.exe --restore
```

## Your data

- There is no telemetry. The bar itself only contacts open-meteo.com, for the weather and for the city list when you search for a city. With weather off it goes nowhere.
- To handle Alt+Tab, Win and Space the bar hooks the keyboard. It looks only at these shortcuts and records nothing: [SystemKeys.cs](src/Native/SystemKeys.cs).
- Pinned clipboard items are stored on disk, encrypted for your Windows account.
- Claude Code usage is connected by a separate button. It adds a status line to `~/.claude/settings.json` and keeps a copy of the previous file next to it.
- Settings and errors are in `%LOCALAPPDATA%\WindowsBar`.

## Help the project

To improve or fix something, or to translate the bar, send a pull request and say in it what you suggest. Ideas without code are welcome in [issues](https://github.com/dushesmmm/liquid-taskbar-windows11/issues). [CONTRIBUTING.md](CONTRIBUTING.md) explains how to build and test.

## Build it yourself

You need Windows 11 x64 and .NET SDK 8.

```powershell
dotnet build src -c Release
src\bin\Release\net8.0-windows10.0.22621.0\WindowsBar.exe --try   # next to the Windows taskbar
setup\build.ps1                                                   # installer, goes to dist
```

Written in C# with Win32 and Windows.UI.Composition. The bar uses no WPF and no browser engine.

## License

[MIT](LICENSE). Use it, change it, put it in your own product, paid ones too. One condition: keep the license text with the author's name, dushesmmm.

Weather by [Open-Meteo.com](https://open-meteo.com/), CC BY 4.0. Text and images are drawn with [Vortice.Windows](https://github.com/amerkoleci/Vortice.Windows), MIT. The project is not affiliated with Microsoft, Spotify, Apple or Anthropic.
