<p align="center"><img src="docs/images/icon.png" width="96" alt=""></p>
<h1 align="center">Liquid Taskbar</h1>
<p align="center">A glass bar that replaces the Windows 11 taskbar. It has its own Start, search, music and live wallpaper.</p>
<p align="center"><a href="https://github.com/dushesmmm/liquid-taskbar-windows11/releases/latest"><b>Download</b></a> · <a href="https://dushesmmm.github.io/liquid-taskbar-windows11/?lang=en"><b>Try it in the browser, nothing to install</b></a> · <a href="README.ru.md">Русский</a> · <a href="README.zh.md">简体中文</a></p>

<p align="center"><img src="docs/images/demo.webp" width="800" alt="The bar at work: window previews, search, music, wallpaper"></p>

## Try it without installing

[Open the bar in your browser](https://dushesmmm.github.io/liquid-taskbar-windows11/?lang=en). It is a desktop with the same bar: open Start, drag windows under the glass, change the wallpaper and settings. "Show me around" explains where everything is. The weather, load and notifications there are made up, and the tray and power buttons only work in the real program.

## Try it for 15 minutes

Swapping your taskbar for a stranger's program is a leap, so the installer has a **Try for 15 minutes** button.

The bar takes the taskbar's place but does not add itself to startup. After 15 minutes it asks whether to stay. Choose "Delete" and it removes itself along with its settings, and the Windows taskbar comes back. If you decide sooner, right-click the bar: "Quit" brings the taskbar back at once, "Keep the bar" ends the trial.

<p align="center"><img src="docs/images/trial.png" width="420" alt="Dialog: 15 minutes are up. Keep the bar?"></p>

## Install

1. Get `LiquidTaskbarSetup.exe` from [releases](https://github.com/dushesmmm/liquid-taskbar-windows11/releases/latest).
2. Windows will most likely show a blue SmartScreen window, because the program has no paid signature. Click "More info", then "Run anyway". If you would rather not take my word for it, build it yourself, see below.
3. Pick the parts you want and a city for the weather.

You don't need admin rights, and .NET 8 is included. The bar can find and install new versions itself: settings, "System", "Updates". Your settings stay. The bar installs to `%LOCALAPPDATA%\Programs\LiquidTaskbar`. Remove it in Settings, Installed apps.

<p align="center"><img src="docs/images/setup.png" width="620" alt="Installer with a list of parts"></p>

## Windows and apps

<p align="center"><img src="docs/images/windows.webp" width="800" alt="Window previews, minimizing into the glass, Alt+Tab"></p>

Hover over an icon for live window previews. Hover over a preview and the other windows step aside. Right-click for the app's tasks and recent files. Icons and whole blocks can be dragged around.

Alt+Tab, Win+Tab and Win+V are its own too, and you can pin clipboard items. Windows can also dive into the glass when you minimize them. Turn that on in the "Windows" section of the settings.

## Start and search

<p align="center"><img src="docs/images/search.webp" width="800" alt="Finding apps and doing math in Start"></p>

Finds apps, files and Windows settings. Forgives typos (`dicsord`) and knows shortcuts: `ds`, `tg`, `gh`. Does math: `1250*12%`.

The calculator is its own too, made of glass. It shows the result as you type and keeps your last 50 calculations. Middle-click opens the Windows one, and you can switch back for good in the "Windows" section of the settings.

## Music

<p align="center"><img src="docs/images/music.webp" width="800" alt="A song on the bar: cover, title, bars"></p>

Cover, scrolling title and bars that follow the sound. While Spotify is open the bar shows it, even when paused. Without Spotify it shows a browser or any other player that tells Windows what is playing. Click the bars to pause, click the song to open the player. Hover over the cover for a small player: seeking, tracks, shuffle, repeat and the volume of that app alone.

## Live wallpaper

<p align="center"><img src="docs/images/wallpaper.webp" width="800" alt="The wallpaper changes color with the song"></p>

The background takes its colors from the album cover and flows into new ones when the song changes. There are eleven backgrounds: silk, liquid color, mountains, drops, aurora, orbit, reeded glass, dunes, Everest and two rooms. In the middle are the clock, the date and the song, with bars or track time under it. The card comes in four layouts. Its glass can be clear, frosted or thick, or you can remove the glass.

<p align="center"><img src="docs/images/rooms.webp" width="800" alt="Vinyl and Six discs"></p>

In "Vinyl" the record plays on a walnut table. When the album changes, it goes back into its sleeve, the sleeve joins the pile and a new one slides in. "Six discs" is a changer on a concrete wall, loaded with the next albums from your Spotify queue: the carriage moves from the first disc to the sixth, then six new ones are loaded. To know what comes next, the bar reads the queue panel in Spotify or, without shuffle, the open playlist. Turn on "Find covers" to see the real covers. The rooms follow the time of day, or you pick day or night.

Lyrics can appear word by word on any background. Turn them on under "Lyrics" in the bar settings, and pick the layout, the place on screen and the highlight there.

At full quality the wallpaper takes 1 to 7% of an RTX 4060, in low power mode about 1-2%. It can also stand still, and then the load is close to zero. Nothing is drawn while a window covers the desktop. The wallpaper is off by default: turn it on in the bar settings, "Wallpaper". With several monitors it can cover all of them, each with its own picture or with one picture that flows from screen to screen, and you choose which one shows the clock and the song. Monitors of the same size showing the same picture are drawn once, so the second one costs almost nothing.

## Quick settings

<p align="center"><img src="docs/images/quick.webp" width="800" alt="Quick settings, volume, weather, calendar"></p>

Wi-Fi and Bluetooth with their own lists, speakers and microphone, brightness for each monitor, color picker, tray icons. The bell next to the tray shows your notifications: click to open the app, swipe sideways to dismiss.

The Work button opens your set of sites, folders and apps in one click. To add one, start typing its name or paste a link, and the bar suggests what it found.

Hover over Wi-Fi to see the network speed, scroll over the volume icon to change it. The bar also has a five-day forecast, a calendar, CPU and memory, and your Claude Code usage. Space on a picture in File Explorer previews it.

## Look

<p align="center"><img src="docs/images/look.webp" width="800" alt="Bar settings: height, transparency, themes"></p>

The bar can stand at the bottom, left or right edge of the screen: drag it by the Start button. Right-click the bar and open "Bar settings". There you will find dark and light themes, clear or color icons, height, spacing and glass transparency. The glass can be turned off. The bar can float over windows and take no screen space. For weak graphics cards there is a lighter glass, and on integrated graphics it turns on by itself.

## Languages

English, Russian and Simplified Chinese. The language follows Windows. You can switch it at the top of the installer, and later in the bar settings, "System". The Chinese text, this README included, has not been checked by a native speaker yet. Each language is one text file in [src/Languages](src/Languages), so adding yours is a single pull request.

## Where it was tested

Windows 11 Home build 26300, two 1920x1080 monitors at 100% scale, NVIDIA RTX 4060. I have no other computer.

Not tested: scaling above 100%, monitors with different scaling, tablets, AMD and Intel graphics, ARM. If it works or breaks for you, [tell me](https://github.com/dushesmmm/liquid-taskbar-windows11/issues) and I will add it here.

On my computer the bar starts in 0.2 seconds, uses about 35 MB of its own memory and up to 0.3% of the CPU when idle.

Missing: buttons and replies inside notifications, input language switcher, virtual desktops in Win+Tab. Windows 10 is not supported.

## If something goes wrong

The bar brings the Windows taskbar back when you quit it. If it crashes, a separate guard process does that. As a last resort press Win+R and run:

```
%LOCALAPPDATA%\Programs\LiquidTaskbar\WindowsBar.exe --restore
```

## Your data

- There is no telemetry. The bar contacts open-meteo.com for the weather and the city list. The rest is up to you:
  - "Find covers" sends the artist, song and album to Deezer and iTunes when Spotify gives no picture. In "Six discs" it also looks up the next songs in your queue. Off by default.
  - "Lyrics" sends the song and the artist to lrclib.net. Off by default.
- "Six discs" reads the next songs from the Spotify window. The list stays in memory.
  - "Updates" asks GitHub about a new version when you click, or once a day if you turn that on. The bar checks the downloaded file against its checksum.
- The live wallpaper listens to the speaker output to move the bars. The sound is processed in memory and never written anywhere.
- Notifications are read from Windows, only to show them in the panel. They are not saved or sent anywhere.
- To handle Alt+Tab, Win and Space the bar hooks the keyboard. It looks only at these shortcuts and records nothing: [SystemKeys.cs](src/Native/SystemKeys.cs).
- Pinned clipboard items are stored on disk, encrypted for your Windows account.
- Claude Code usage is connected by a separate button. It adds a status line to `~/.claude/settings.json` and keeps a copy of the previous file next to it.
- Settings, errors, calculator history and up to 300 covers received from Spotify are in `%LOCALAPPDATA%\WindowsBar`.

## Code signing policy

Releases are not signed yet. The project is applying to SignPath Foundation. Once it is accepted: free code signing provided by [SignPath.io](https://signpath.io/), certificate by [SignPath Foundation](https://signpath.org/).

- Installers are built from this repository by [GitHub Actions](.github/workflows/release.yml), never on a personal computer.
- Committer, reviewer and approver: [dushesmmm](https://github.com/dushesmmm). Every signing request is approved by hand.
- Privacy policy: [Your data](#your-data). To uninstall: Settings, Installed apps.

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

Weather by [Open-Meteo.com](https://open-meteo.com/), CC BY 4.0. Text and images are drawn with [Vortice.Windows](https://github.com/amerkoleci/Vortice.Windows), MIT. Album covers in the clips belong to their owners. The project is not affiliated with Microsoft, Spotify, Apple or Anthropic.
