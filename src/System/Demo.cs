using System.Runtime.InteropServices;

namespace WindowsBar.Sys;

/// <summary>Ключ --demo: выдуманные музыка, сеть, лимиты и буфер, чтобы снимать видео и картинки, не показывая своё.</summary>
static class Demo
{
    public static bool On { get; } = Environment.GetCommandLineArgs().Contains("--demo");

    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern nint GetPropW(nint window, string name);
    /// <summary>Окно открыл сценарий съёмки. Чужих окон на видео быть не должно.</summary>
    public static bool IsOurs(nint window) => GetPropW(window, "BarDemo") != 0;

    /// <summary>Окно сценария вместо рабочего стола: значков пользователя на видео быть не должно.</summary>
    public static nint Wall { get; } = nint.TryParse(Environment.GetEnvironmentVariable("WINDOWSBAR_DEMO_WALL"), out var h) ? h : 0;

    /// <summary>Выдуманные мониторы для проверки обоев, пишутся в файл demo-screens.txt: по строке «слева сверху ширина высота». Файла нет - настоящие.</summary>
    public static List<Native.Rect>? Screens
    {
        get
        {
            if (!On || Wall == 0) return null;
            try
            {
                return File.ReadAllLines(Path.Combine(Settings.Folder, "demo-screens.txt")).Select(l => l.Split(' ').Select(int.Parse).ToArray())
                    .Select(n => new Native.Rect { Left = n[0], Top = n[1], Right = n[0] + n[2], Bottom = n[1] + n[3] }).OrderBy(r => r.Left).ThenBy(r => r.Top).ToList();
            }
            catch (Exception e) when (e is IOException or FormatException) { return null; }
        }
    }

    public static string[] Wifi => [T("Дом"), T("Дом 5 ГГц"), T("Кофейня"), T("Гости"), T("Сосед")];
    public static string[] Clips => ["npm run build && npm run preview", "https://github.com/dushesmmm/liquid-taskbar-windows11", T("Встречаемся в 19:00 у входа"), "#7C5CFF"];

    public static List<Notice> Notices { get; } =
    [
        new(3, "Microsoft.WindowsCalculator_8wekyb3d8bbwe!App", "Telegram", T("Аня"), T("Встречаемся в 19:00 у входа"), DateTime.Now.AddMinutes(1)),
        new(2, "Microsoft.Windows.Explorer", "Discord", "design", T("Скинул новые иконки, посмотри, пожалуйста, когда будет время. Там три варианта, мне больше нравится второй, но он темнее остальных"), DateTime.Now.AddMinutes(-24)),
        new(1, "", "Windows", T("Обновления"), T("Стоит последняя версия"), DateTime.Now.AddDays(-1)),
    ];

    public static Forecast Weather => new(21, 22, 3, Sky.Partly, true, new[] { Sky.Partly, Sky.Clear, Sky.Clear, Sky.Rain, Sky.Cloudy }
        .Select((s, i) => new Day(DateTime.Today.AddDays(i), s, 12 + i % 3, 21 + i * 2 % 5)).ToList(), DateTime.UtcNow);

    public static List<(string Name, string Id, bool Current)> Sound(bool microphones) =>
        microphones ? [(T("Микрофон"), "m", true)] : [(T("Колонки"), "a", true), (T("Наушники"), "b", false)];

    public static Limits Limits { get; } = new(new(38, DateTimeOffset.UtcNow.ToUnixTimeSeconds() + 7900), new(21, DateTimeOffset.UtcNow.ToUnixTimeSeconds() + 270_000));
    public static TokenCount Tokens { get; } = new(120_000, 292_000, 0, 0);

    /// <summary>Скорость сети: загрузка волнами до 12 МБ/с, отдача в разы меньше.</summary>
    public static (float Down, float Up) Speed(int second)
    {
        var wave = 0.5 + 0.3 * Math.Sin(second * 0.31) + 0.2 * Math.Sin(second * 0.83 + 1);
        return ((float)(12e6 * wave * wave), (float)(1.6e6 * (0.4 + 0.3 * Math.Sin(second * 0.47))));
    }

    /// <summary>В поиске показываем программы Windows и пару известных всем, а не всё, что стоит на компьютере.</summary>
    public static bool Shows(Pin app) => app.AppId?.StartsWith("Microsoft") == true || app.Name is "Discord" or "Telegram";

    /// <summary>Уровень звука под 113 ударов в минуту.</summary>
    public static float Level
    {
        get
        {
            var beat = Environment.TickCount64 / 1000.0 * 113 / 60;
            var hit = Math.Exp(-5 * (beat % 1)) * ((int)beat % 2 == 0 ? 1 : 0.75);
            return (float)(0.25 + 0.6 * hit + 0.15 * Math.Abs(Math.Sin(beat * 2.7)));
        }
    }
}
