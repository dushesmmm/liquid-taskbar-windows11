using System.Reflection;

namespace WindowsBar.Sys;

/// <summary>Одна новость. Icon - знак из Segoe Fluent Icons.</summary>
sealed record NewsLine(string Icon, string Title, string Text);

/// <summary>Что изменилось в версиях. Тексты лежат в News: файл на язык, «# 2.6.0» начинает версию, дальше строки «код значка | заголовок | пояснение». Новые версии сверху.</summary>
static class News
{
    const int Most = 5;

    public static bool Seen => Settings.Current.NewsSeen == Own.ToString();

    /// <summary>Новости всех версий, которые пользователь пропустил.</summary>
    public static List<NewsLine> Unread =>
        Settings.Current.NewsSeen is { } seen && Version.TryParse(seen, out var was) && was < Own ? Read(v => v > was && v <= Own) : [];

    /// <summary>Самая свежая версия, про которую есть что рассказать.</summary>
    public static List<NewsLine> Latest
    {
        get
        {
            Version? first = null;
            return Read(v => v <= Own && v == (first ??= v));
        }
    }

    static Version Own { get; } = new(Updates.Own.ToString(3));

    public static void Read()
    {
        Settings.Current.NewsSeen = Own.ToString();
        Settings.Current.Save();
    }

    /// <summary>Показывать самим: у человека, а не в проверках. Проверка самого окошка просит через WINDOWSBAR_NEWS.</summary>
    public static bool Shows => Program.CanReplace || Environment.GetEnvironmentVariable("WINDOWSBAR_NEWS") != null;

    /// <summary>При запуске. Бар поставили впервые - для человека новое всё, рассказывать нечего. Pins пусты, только пока бар ни разу не открывали.</summary>
    public static void Start()
    {
        var s = Settings.Current;
        // Записи нет, а бар уже работал: версия до 2.6.0, новостей она не показывала.
        if (s.NewsSeen == null) s.NewsSeen = s.Pins == null ? Own.ToString() : "2.5.0";
    }

    static List<NewsLine> Read(Func<Version, bool> wanted)
    {
        var found = new List<NewsLine>();
        using var file = Assembly.GetExecutingAssembly().GetManifestResourceStream("news." + Lang.Code) ?? Assembly.GetExecutingAssembly().GetManifestResourceStream("news.en")!;
        using var text = new StreamReader(file);
        var take = false;
        while (text.ReadLine() is { } line && found.Count < Most)
        {
            if (line.StartsWith("# ")) take = Version.TryParse(line[2..], out var v) && wanted(v);
            else if (take && line.Split(" | ") is [var code, var title, var say]) found.Add(new(((char)Convert.ToInt32(code, 16)).ToString(), title, say));
        }
        return found;
    }
}
