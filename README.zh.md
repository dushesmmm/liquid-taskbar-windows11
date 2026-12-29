<p align="center"><img src="docs/images/icon.png" width="96" alt=""></p>
<h1 align="center">Liquid Taskbar</h1>
<p align="center">取代 Windows 11 任务栏的玻璃任务栏，自带开始菜单、搜索、音乐和动态壁纸。</p>
<p align="center"><a href="https://github.com/dushesmmm/liquid-taskbar-windows11/releases/latest"><b>下载</b></a> · <a href="https://dushesmmm.github.io/liquid-taskbar-windows11/?lang=zh"><b>无需安装，在线体验</b></a> · <a href="README.md">English</a> · <a href="README.ru.md">Русский</a></p>

<p align="center"><img src="docs/images/demo.webp" width="800" alt="任务栏演示：窗口预览、搜索、音乐、壁纸"></p>

> 中文由机器辅助翻译，尚未经母语者检查。发现错误请[告诉我](https://github.com/dushesmmm/liquid-taskbar-windows11/issues)。

## 无需安装，先体验一下

[在浏览器中打开](https://dushesmmm.github.io/liquid-taskbar-windows11/?lang=zh)。那里有一个带同款任务栏的桌面：可以打开“开始”、把窗口拖到玻璃下面、更换壁纸和设置。页面上的天气、负载和通知都是虚构的，托盘和电源按钮只在真正的程序里有效。

## 试用 15 分钟

把任务栏换成陌生人写的程序，难免让人犹豫，所以安装程序里有一个**“试用 15 分钟”**按钮。

试用时它会取代系统任务栏，但不会加入开机启动。15 分钟后它会问你是否保留。选择“删除”，它会连同设置一起清除，系统任务栏随即恢复。想提前决定，就右键单击任务栏：“退出”会立刻恢复系统任务栏，“保留任务栏”会结束试用。

<p align="center"><img src="docs/images/trial.png" width="420" alt="对话框：15 分钟到了，要保留吗？"></p>

## 安装

1. 从[发布页面](https://github.com/dushesmmm/liquid-taskbar-windows11/releases/latest)下载 `LiquidTaskbarSetup.exe`。
2. Windows 很可能会弹出蓝色的 SmartScreen 窗口，因为程序没有付费签名。点击“更多信息”，再点“仍要运行”。如果不放心，可以自己编译，方法见下文。
3. 勾选需要的功能，并选择天气所在的城市。

不需要管理员权限，已内置 .NET 8。程序安装在 `%LOCALAPPDATA%\Programs\LiquidTaskbar`，可在“设置”的“安装的应用”中卸载。新版本可以在任务栏设置的“系统”里通过“更新”安装，原有设置会保留。

<p align="center"><img src="docs/images/setup.png" width="620" alt="安装程序和功能列表"></p>

## 窗口和程序

<p align="center"><img src="docs/images/windows.webp" width="800" alt="窗口预览、窗口沉入玻璃、Alt+Tab"></p>

鼠标悬停在图标上，会显示实时窗口预览。悬停在预览上，其他窗口会暂时隐藏。右键单击可以打开程序的任务和最近的文件。图标和整个区块都能用鼠标拖动。

Alt+Tab、Win+Tab 和 Win+V 也有自己的界面，剪贴板内容可以固定。窗口最小化时还能沉入玻璃，在设置的“窗口”中开启。

## 开始菜单和搜索

<p align="center"><img src="docs/images/search.webp" width="800" alt="在开始菜单中搜索程序和计算"></p>

可以搜索程序、文件和 Windows 设置。打错字也能找到（`dicsord`），还认识 `ds`、`tg`、`gh` 这样的缩写。也能计算：`1250*12%`。

计算器也是自带的玻璃样式：边输入边显示结果，并保留最近 50 条记录。用鼠标中键点击图标会打开 Windows 计算器，也可以在设置的“窗口”中换回系统计算器。

## 音乐

<p align="center"><img src="docs/images/music.webp" width="800" alt="任务栏上的歌曲：封面、标题和频谱条"></p>

显示封面、滚动标题和随声音跳动的频谱条。只要 Spotify 开着，就显示 Spotify，暂停时也一样。没有 Spotify 时，显示浏览器或其他向 Windows 报告播放内容的播放器。点击频谱条暂停，点击歌曲打开播放器。把鼠标移到封面上会出现小播放器：进度、切歌、随机、循环，以及该程序自己的音量。

## 动态壁纸

<p align="center"><img src="docs/images/wallpaper.webp" width="800" alt="壁纸颜色随歌曲变化"></p>

背景的颜色取自专辑封面，换歌时会平滑过渡。共有十一种背景：丝绸、流动色彩、山峦、水滴、极光、轨道、长虹玻璃、沙丘、珠穆朗玛峰，以及两个房间。中间显示时钟、日期和歌曲，下方是频谱条或播放时间。卡片有四种样式，玻璃可以是清透、磨砂或厚玻璃，也可以完全去掉。

<p align="center"><img src="docs/images/rooms.webp" width="800" alt="黑胶与六碟"></p>

一个房间里，唱片在胡桃木桌上转动；换专辑时，唱片回到封套，封套落到旁边的一叠上，新的封套滑进来。另一个房间是混凝土墙上的六碟播放机，里面是 Spotify 队列中接下来的专辑：从第一张播到第六张，然后换上新的六张。接下来的歌曲读取自 Spotify 的队列面板；未开启随机播放时，也可读取打开的播放列表。开启“查找封面”即可显示真实封面。灯光随时间变化，也可以固定为白天或夜晚。

任何背景上都可以逐词显示歌词，在任务栏设置的“歌词”中开启，并可选择布局、屏幕位置和高亮方式。

在 RTX 4060 上，流畅模式占用显卡 1% 到 7%，省电模式约 1-2%。也可以让画面静止，这时几乎没有负载。桌面被窗口遮住时不会绘制。壁纸默认关闭，可在任务栏设置的“壁纸”中开启。有多台显示器时，壁纸可以铺满所有屏幕：每块屏幕各一幅，或连成一幅横跨屏幕。时钟和歌曲显示在哪块屏幕上由你选择。尺寸相同、画面相同的显示器只绘制一次，所以第二台几乎不增加负载。

## 快速设置

<p align="center"><img src="docs/images/quick.webp" width="800" alt="快速设置、音量、天气、日历"></p>

Wi-Fi 和蓝牙都有自己的列表，还可以选择扬声器和麦克风、调节每台显示器的亮度、取色、查看托盘图标。托盘旁边的铃铛显示通知：点击打开程序，向侧面滑动即可移除。

“工作”按钮可以一键打开你常用的网站、文件夹和程序。添加时输入名称或粘贴链接，任务栏会给出建议。

悬停在 Wi-Fi 上可以看到网速，在音量图标上滚动滚轮可以调节音量。任务栏上还有五天天气、日历、处理器和内存、Claude Code 用量。在文件资源管理器中选中图片按空格，可以放大预览。

## 外观

<p align="center"><img src="docs/images/look.webp" width="800" alt="任务栏设置：高度、透明度、主题"></p>

任务栏可以放在屏幕底部、左侧或右侧：按住“开始”按钮拖动即可。右键单击任务栏，打开“任务栏设置”。可以选择深色或浅色主题、透明或彩色图标，调节高度、间距和玻璃透明度，也可以完全关闭玻璃。任务栏可以浮在窗口上方，不占用屏幕空间。显卡较弱时可以使用轻量玻璃，集成显卡会自动启用。

## 语言

支持简体中文、英语和俄语，默认跟随 Windows。可以在安装程序顶部切换，也可以之后在任务栏设置的“系统”中切换。每种语言是 [src/Languages](src/Languages) 中的一个文本文件，提交一个 pull request 就能添加新语言。

## 测试环境

Windows 11 家庭版 26300，两台 1920x1080 显示器，缩放 100%，NVIDIA RTX 4060。我没有其他电脑。

尚未测试：100% 以上的缩放、不同缩放的多台显示器、平板电脑、AMD 和 Intel 显卡、ARM。无论能用还是出了问题，都请[告诉我](https://github.com/dushesmmm/liquid-taskbar-windows11/issues)，我会补充到这里。

在我的电脑上，任务栏 0.2 秒启动，自身占用约 35 MB 内存，空闲时处理器占用不超过 0.3%。

目前没有：通知中的按钮和回复、输入法切换、Win+Tab 中的虚拟桌面。不支持 Windows 10。

## 如果出了问题

退出时，系统任务栏会恢复。如果程序崩溃，会由单独的守护进程恢复。实在不行，按 Win+R 运行：

```
%LOCALAPPDATA%\Programs\LiquidTaskbar\WindowsBar.exe --restore
```

## 你的数据

- 通知从 Windows 读取，只用于在面板中显示，不会保存或发送。
- 没有遥测。程序会访问 open-meteo.com 获取天气和城市列表。其余联网功能由你决定：
  - “查找封面”：Spotify 没有提供封面时，把歌手、歌曲和专辑发送给 Deezer 和 iTunes。六碟背景还会查找队列中接下来歌曲的封面。默认关闭。
  - 歌词：把歌曲和歌手发送给 lrclib.net。默认关闭。
- 六碟背景从 Spotify 窗口读取接下来的歌曲，列表只保留在内存中。
  - “更新”：点击时向 GitHub 查询新版本，也可以开启每天检查一次。下载的文件会核对校验和。
- 动态壁纸会读取扬声器输出的声音，用来驱动频谱条。声音只在内存中处理，不会保存到任何地方。
- 为了处理 Alt+Tab、Win 和空格键，程序会挂接键盘。它只识别这些按键，不做任何记录：[SystemKeys.cs](src/Native/SystemKeys.cs)。
- 固定的剪贴板内容保存在磁盘上，并用你的 Windows 账户加密。
- Claude Code 用量需要单独点击按钮连接。程序会在 `~/.claude/settings.json` 中添加状态行，并在旁边保留原文件的副本。
- 设置、错误日志、计算器历史和最多 300 张来自 Spotify 的封面保存在 `%LOCALAPPDATA%\WindowsBar`。

## 参与项目

想改进、修复或翻译，请提交 pull request 并说明你的想法。没有代码也可以在 [issues](https://github.com/dushesmmm/liquid-taskbar-windows11/issues) 中提出。编译和测试方法见 [CONTRIBUTING.md](CONTRIBUTING.md)（英文）。

## 自行编译

需要 Windows 11 x64 和 .NET SDK 8。

```powershell
dotnet build src -c Release
src\bin\Release\net8.0-windows10.0.22621.0\WindowsBar.exe --try   # 与系统任务栏并排运行
setup\build.ps1                                                   # 安装程序，输出到 dist
```

使用 C#、Win32 和 Windows.UI.Composition 编写。任务栏本身不使用 WPF，也不使用浏览器引擎。

## 许可证

[MIT](LICENSE)。可以使用、修改、放进自己的产品，包括付费产品。唯一的条件是在副本中保留许可证文本和作者名 dushesmmm。

天气数据来自 [Open-Meteo.com](https://open-meteo.com/)，CC BY 4.0。文字和图像使用 [Vortice.Windows](https://github.com/amerkoleci/Vortice.Windows) 绘制，MIT。演示中的专辑封面归各自权利人所有。本项目与 Microsoft、Spotify、Apple 和 Anthropic 没有关联。
