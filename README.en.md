<p align="center"><img src="docs/images/icon.png" width="96" alt=""></p>
<h1 align="center">Liquid Taskbar</h1>
<p align="center">A glass bar that replaces the Windows 11 taskbar, with its own Start, search, music and quick settings.</p>
<p align="center"><a href="https://github.com/dushesmmm/liquid-taskbar-windows11/releases/latest"><b>Download</b></a> · <a href="#video">Video, 2 minutes</a> · <a href="README.md">Русский</a></p>

<p align="center"><a href="#video"><img src="docs/images/demo.webp" width="800" alt="The bar in action"></a></p>

## Try it for 15 minutes

The installer has a **"Попробовать 15 минут"** (Try for 15 minutes) button. The bar takes the taskbar's place but does not start with Windows. After 15 minutes it asks whether to stay. Choose "Удалить" (Delete) and it removes itself with its settings, and the regular taskbar comes back.

**The interface is in Russian only for now.** Translations are welcome, please send a pull request.

## Video

https://github.com/user-attachments/assets/d873a4c9-cd14-40c8-babc-533824358090

## Install

Download `LiquidTaskbarSetup.exe` from [releases](https://github.com/dushesmmm/liquid-taskbar-windows11/releases/latest). The file is not signed, so SmartScreen will warn you: "More info", then "Run anyway". No admin rights needed, .NET 8 is included.

## What it does

- Live window previews, peek, jump lists, drag and drop for icons and blocks
- Start and search for apps, files and Windows settings, with a calculator
- Music from Spotify, a browser or any player that reports to Windows
- Quick settings: Wi-Fi, Bluetooth, audio devices, brightness per monitor, tray
- Its own Alt+Tab, Win+Tab, Win+V and volume popup
- Network speed, weather, calendar, CPU and memory, Claude Code usage
- Dark and light themes, adjustable height and glass transparency

Tested on one machine: Windows 11 build 26300, two 1920x1080 monitors at 100% scale, NVIDIA RTX 4060. Higher scaling, AMD and Intel graphics and ARM are untested.

If the taskbar does not come back, press Win+R and run `%LOCALAPPDATA%\Programs\LiquidTaskbar\WindowsBar.exe --restore`.

No telemetry. The bar only contacts open-meteo.com for weather and city search.

## License

[MIT](LICENSE): use it, change it, ship it, but keep the license text with the author's name, dushesmmm. Weather by [Open-Meteo.com](https://open-meteo.com/), CC BY 4.0.
