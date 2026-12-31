using System.Text.Json;
using WindowsBar.Graphics;

namespace WindowsBar;

/// <summary>Закреплённая программа. Launch - ярлык, exe или shell:AppsFolder\ид.</summary>
sealed record Pin(string Name, string Launch, string? AppId, string? Exe);

/// <summary>Что помним между запусками: %LOCALAPPDATA%\WindowsBar\settings.json.</summary>
sealed class Settings
{
    public List<Pin>? Pins { get; set; }
    /// <summary>Сетка «Пуска», null - самые частые программы.</summary>
    public List<Pin>? StartPins { get; set; }
    /// <summary>false - кнопки лежат прямо на обоях, без островков.</summary>
    public bool ShowGlass { get; set; } = true;
    public const int MinHeight = 40, MaxHeight = 72, MaxBottom = 40;
    /// <summary>Высота бара в точках. Значки и текст растут вместе с ним.</summary>
    public int BarHeight { get; set; } = (int)Metrics.Height;
    /// <summary>44 + 2 снизу + 2 сверху = 48, как у родной панели: высота страницы в браузере остаётся прежней.</summary>
    public int BarBottom { get; set; } = 2;
    /// <summary>Просвет под баром. Вместо родной панели бар стоит посередине своего места: сверху и снизу поровну.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public int BarGap => Native.Taskbar.Replaced ? Math.Max(BarBottom, (NativeHeight - BarHeight) / 2) : BarBottom;
    const int NativeHeight = 48;
    /// <summary>Край экрана, у которого стоит бар. Меняют, потащив его за «Пуск» к другому краю.</summary>
    public Bar.BarEdge BarEdge { get; set; }
    /// <summary>Где бар стоит вдоль своего края: тоже тащат за «Пуск».</summary>
    public Bar.BarPlace BarPlace { get; set; }
    /// <summary>100 - чистое стекло, 0 - почти сплошное.</summary>
    public int GlassClear { get; set; } = 100;
    public bool ShowLoad { get; set; }
    public bool ShowGpu { get; set; }
    /// <summary>Мониторы, которые бар затемняет сам, и сколько процентов стоит. См. Dimmer.</summary>
    public Dictionary<string, int>? Dim { get; set; }
    /// <summary>Порядок блоков слева направо, null - обычный.</summary>
    public List<string>? Blocks { get; set; }
    /// <summary>Значки программ прозрачные, без цвета.</summary>
    public bool GlassIcons { get; set; } = true;
    /// <summary>Значки программ растут под мышью, как в Dock. GrowTo - до какого размера, в процентах: крупнее 200 картинка значка замылится.</summary>
    public bool GrowIcons { get; set; }
    public const int MinGrow = 120, MaxGrow = 200;
    public int GrowTo { get; set; } = 160;
    /// <summary>Меньше слоёв у линзы. null - по видеокарте и частоте монитора, см. GlassCost.</summary>
    public bool? LightGlass { get; set; }
    /// <summary>Островок с музыкой. Пока там Spotify, его значка на баре нет.</summary>
    public bool ShowMusic { get; set; } = true;
    public bool GlassCover { get; set; }
    /// <summary>Искать в Deezer и iTunes обложки, которых не отдал Spotify. Выключено: название песни уходит в сеть.</summary>
    public bool FindCovers { get; set; }
    /// <summary>Микшер Spotify больше не прижат баром, см. SpotifyVolume.TakeOver.</summary>
    public bool SpotifyMixerFreed { get; set; }
    /// <summary>Раз в день спрашивать GitHub о новой версии.</summary>
    public bool CheckUpdates { get; set; }
    public DateTime UpdatesAsked { get; set; }
    /// <summary>Живые обои с часами и музыкой. Рисует их отдельный процесс, см. Wallpaper/.</summary>
    public bool Wallpaper { get; set; }
    public Wallpaper.WallScene WallScene { get; set; }
    public Wallpaper.WallGlass WallGlass { get; set; }
    public Wallpaper.WallPlate WallPlate { get; set; }
    public Wallpaper.WallMotion WallMotion { get; set; }
    public Wallpaper.WallLight WallLight { get; set; }
    /// <summary>Фон движется и на паузе, и когда музыки нет.</summary>
    public bool WallIdle { get; set; } = true;
    public Wallpaper.WallTrack WallTrack { get; set; } = WindowsBar.Wallpaper.WallTrack.Time;
    /// <summary>Текст песни на обоях, с lrclib.net. Выключено: название песни уходит в сеть.</summary>
    public bool WallLyrics { get; set; }
    /// <summary>Буквы текста стеклянные. false - ровные.</summary>
    public bool WallLyricGlass { get; set; } = true;
    public Wallpaper.LyricFill WallLyricFill { get; set; }
    public Wallpaper.LyricLayout WallLyricLayout { get; set; }
    public Wallpaper.LyricWhere WallLyricWhere { get; set; }
    /// <summary>Строки по центру или прижаты к краю. null - как принято у места, см. LyricSpot.Centered.</summary>
    public bool? WallLyricCenter { get; set; }
    public Wallpaper.LyricSize WallLyricSize { get; set; } = WindowsBar.Wallpaper.LyricSize.Normal;
    public Wallpaper.LyricRest WallLyricRest { get; set; } = WindowsBar.Wallpaper.LyricRest.Normal;
    public Wallpaper.WallScreens WallScreens { get; set; }
    public Wallpaper.WallPlateOn WallPlateOn { get; set; }
    public bool ShowTokens { get; set; } = Directory.Exists(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".claude")) || Sys.ClaudeApp.Installed;
    public bool ShowWeather { get; set; } = true;
    /// <summary>Без координат погоды нет и в сеть бар не ходит.</summary>
    public double? WeatherLatitude { get; set; }
    public double? WeatherLongitude { get; set; }
    public string? WeatherPlace { get; set; }
    /// <summary>Клавиши громкости показывают свою плашку вместо системной.</summary>
    public bool VolumeKeys { get; set; } = true;
    /// <summary>Alt+Tab и Win+V открывают свои окна вместо системных.</summary>
    public bool AltTab { get; set; } = true;
    public bool WinV { get; set; } = true;
    public bool WinTab { get; set; } = true;
    /// <summary>Клавиша Win открывает наш «Пуск». Только когда бар стоит вместо родной панели.</summary>
    public bool WinKey { get; set; } = true;
    /// <summary>Оставить родную панель на экране, бар встанет над ней.</summary>
    public bool NativeTaskbar { get; set; }
    /// <summary>Бар лежит поверх окон и места не занимает: развёрнутые окна доходят до низа экрана.</summary>
    public bool OverWindows { get; set; }
    /// <summary>Окна сворачиваются в стекло бара. Проба, пока выключено.</summary>
    public bool DiveWindows { get; set; }
    /// <summary>Вместо калькулятора Windows открывать свой, стеклянный.</summary>
    public bool OwnCalculator { get; set; } = true;
    /// <summary>Пробел на картинке в проводнике показывает её крупно.</summary>
    public bool PicturePeek { get; set; } = true;
    /// <summary>Что открывает кнопка «Работа», разбирает `WorkItem`.</summary>
    public List<string>? Work { get; set; }
    public bool ClockSeconds { get; set; }
    public bool ClockWeekday { get; set; } = true;
    public bool ClockDate { get; set; } = true;
    /// <summary>Язык ввода слева от времени. С одним языком блока нет в любом случае.</summary>
    public bool ShowLanguage { get; set; } = true;
    /// <summary>Версия, новости которой уже показали, см. News.</summary>
    public string? NewsSeen { get; set; }
    public bool AllScreens { get; set; }
    public ThemeMode Theme { get; set; }
    /// <summary>Код языка, null - как в Windows.</summary>
    public string? Language { get; set; }
    /// <summary>Поставили попробовать: когда спросить, оставить ли бар. null - стоит насовсем.</summary>
    public DateTime? TrialEnds { get; set; }
    public bool TrialAutostart { get; set; }
    /// <summary>До пробы настроек не было, поэтому удалить можно и их.</summary>
    public bool TrialForget { get; set; }

    /// <summary>WINDOWSBAR_DATA подменяет папку, чтобы проверка не трогала настоящие настройки.</summary>
    public static readonly string Folder = Environment.GetEnvironmentVariable("WINDOWSBAR_DATA") ?? Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "WindowsBar");
    static readonly string FilePath = Path.Combine(Folder, "settings.json");

    public static Settings Current { get; private set; } = new();

    public static void Load()
    {
        try
        {
            if (File.Exists(FilePath)) Current = JsonSerializer.Deserialize(File.ReadAllText(FilePath), Json.Default.Settings) ?? new();
            Current.BarHeight = Math.Clamp(Current.BarHeight, MinHeight, MaxHeight); // файл могли поправить руками
            Current.BarBottom = Math.Clamp(Current.BarBottom, 0, MaxBottom);
            if (!Enum.IsDefined(Current.BarEdge)) Current.BarEdge = Bar.BarEdge.Bottom;
            Current.GlassClear = Math.Clamp(Current.GlassClear, 0, 100);
            Current.GrowTo = Math.Clamp(Current.GrowTo, MinGrow, MaxGrow);
            // «Слева внизу» было разметкой, стало местом.
            if ((int)Current.WallLyricLayout == 3) (Current.WallLyricLayout, Current.WallLyricWhere) = (WindowsBar.Wallpaper.LyricLayout.Pair, WindowsBar.Wallpaper.LyricWhere.BottomLeft);
        }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException) { Log.Error(e); }
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Folder);
            var temp = FilePath + ".new"; // чтобы сбой посреди записи не съел настройки
            File.WriteAllText(temp, JsonSerializer.Serialize(this, Json.Pretty.Settings));
            File.Move(temp, FilePath, true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Log.Error(e); }
    }
}
