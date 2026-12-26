using System.Runtime.InteropServices;

namespace WindowsBar.Sys;

/// <summary>Ключ --demo: выдуманные музыка, сеть, лимиты и буфер, чтобы снимать видео и картинки, не показывая своё.</summary>
static class Demo
{
    public static bool On { get; } = Environment.GetCommandLineArgs().Contains("--demo");

    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern nint GetPropW(nint window, string name);
    /// <summary>Окно открыл сценарий съёмки. Чужих окон на видео быть не должно.</summary>
    public static bool IsOurs(nint window) => GetPropW(window, "BarDemo") != 0;

    public static string[] Wifi => [T("Дом"), T("Дом 5 ГГц"), T("Кофейня"), T("Гости"), T("Сосед")];
    public static string[] Clips => ["npm run build && npm run preview", "https://github.com/dushesmmm/liquid-taskbar-windows11", T("Встречаемся в 19:00 у входа"), "#7C5CFF"];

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

    public const string Title = "Never Gonna Give You Up";
    public static Track Song => new(Title, "Rick Astley", true, Cover(), "Spotify.exe");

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

    // Своя картинка вместо обложки альбома: у той есть правообладатель.
    static byte[] Cover()
    {
        const int n = Player.CoverSize;
        var p = new byte[n * n * 4];
        for (var y = 0; y < n; y++)
            for (var x = 0; x < n; x++)
            {
                var (u, v) = ((x + 0.5) / n - 0.5, (y + 0.5) / n - 0.5);
                var r = Math.Sqrt(u * u + v * v);
                var ring = r < 0.07 ? 0.1 : r < 0.17 ? 1 : r < 0.44 ? 0.12 + 0.05 * Math.Sin(r * 160) : -1;
                var (red, green, blue) = ring < 0 ? (0.95 - 0.3 * v, 0.45 + 0.35 * u, 0.35 - 0.3 * v) : ring > 0.9 ? (0.98, 0.78, 0.3) : (ring, ring, ring + 0.02);
                var i = (y * n + x) * 4;
                (p[i], p[i + 1], p[i + 2], p[i + 3]) = (Byte(blue), Byte(green), Byte(red), 255);
            }
        return p;

        static byte Byte(double v) => (byte)(255 * Math.Clamp(v, 0, 1));
    }
}
