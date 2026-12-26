using System.Runtime.InteropServices;

namespace WindowsBar.Native;

/// <summary>Родная панель задач: спрятать и вернуть. Саму её не меняем, только видимость окна, поэтому место внизу (48) остаётся за ней.</summary>
static class Taskbar
{
    const string Main = "Shell_TrayWnd", Other = "Shell_SecondaryTrayWnd";
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern nint FindWindowExW(nint parent, nint after, string cls, string? title);
    [DllImport("user32.dll")] static extern nint MonitorFromWindow(nint h, uint flags);

    static string Record => Path.Combine(Settings.Folder, "taskbar.txt");

    /// <summary>Бар стоит вместо панели, а не рядом. При запуске с --try всегда false.</summary>
    public static bool Replaced { get; set; }

    /// <summary>Мы её спрятали и ещё не вернули.</summary>
    public static bool Hidden => File.Exists(Record);

    // Главная первой: когда она прячется, проводник заново показывает остальные.
    static List<nint> All()
    {
        var list = new List<nint>();
        foreach (var cls in new[] { Main, Other })
            for (var h = FindWindowExW(0, 0, cls, null); h != 0; h = FindWindowExW(0, h, cls, null))
                if (Win32.TitleOf(h) != TrayWindow.Title) list.Add(h); // это наш приёмник трея
        return list;
    }

    /// <summary>Главная панель, 0 - проводник ещё не запустился.</summary>
    public static nint MainWindow => All().Find(h => Win32.ClassOf(h) == Main);

    public static bool Is(nint hwnd) => Win32.ClassOf(hwnd) is Main or Other;

    /// <summary>Проводник уже запустился и показал панель.</summary>
    public static bool Ready => All().Exists(Win32.IsWindowVisible);

    /// <summary>Спрятать там, где стоит бар. Звать можно сколько угодно: проводник иногда показывает её снова.</summary>
    public static void Hide(IEnumerable<nint> monitors)
    {
        var where = monitors.ToHashSet();
        var all = All().ConvertAll(h => (Window: h, Ours: where.Contains(MonitorFromWindow(h, 2)), Seen: Win32.IsWindowVisible(h)));
        if (!Hidden)
        {
            // Сначала запись, потом дело: упадём посередине - сторож и --restore поймут, что возвращать.
            Directory.CreateDirectory(Settings.Folder);
            File.WriteAllLines(Record, all.Select(t => $"{t.Window} видна={t.Seen} {(Win32.GetWindowRect(t.Window, out var r) ? $"{r.Left},{r.Top},{r.Right},{r.Bottom}" : "")}"));
        }
        foreach (var t in all)
            if (t.Ours && t.Seen) Win32.ShowWindowAsync(t.Window, 0);
            else if (!t.Ours && !t.Seen) Win32.ShowWindowAsync(t.Window, 8); // бара на этом мониторе больше нет
    }

    /// <summary>Показать, запись оставить: бар завис, но ещё может ожить.</summary>
    public static void Show()
    {
        foreach (var h in All()) Win32.ShowWindowAsync(h, 8 /* SHOWNA */);
    }

    public static void Restore()
    {
        TaskbarSpace.TakeBack();
        Show();
        try { File.Delete(Record); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Log.Error(e); }
    }
}
