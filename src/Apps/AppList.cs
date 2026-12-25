using WindowsBar.Native;

namespace WindowsBar.Apps;

/// <summary>Программа на баре: закреплённая, открытая или и то и другое.</summary>
sealed class AppEntry(Pin pin, AppIdentity identity)
{
    public Pin Pin { get; } = pin;
    public AppIdentity Identity { get; } = identity;
    public bool Pinned { get; set; }
    /// <summary>Сверху вниз по порядку окон.</summary>
    public List<nint> Windows { get; set; } = [];
    public bool Active { get; set; }
}

/// <summary>Какие программы показать и в каком порядке. Одна на все мониторы.</summary>
sealed class AppList
{
    readonly Dictionary<nint, AppIdentity> known = [];
    string shape = "";
    nint active;

    public event Action? Changed;

    public List<AppEntry> Entries { get; } = [];

    /// <summary>То, что стоит на баре. Spotify заменяет островок с музыкой, пока там не играет кто-то другой.</summary>
    public IEnumerable<AppEntry> Shown => Entries.Where(e => !(Settings.Current.ShowMusic && !OtherPlays && e.Identity.IsSpotify));
    public bool OtherPlays { get; set; }

    /// <summary>Чья это музыка: у браузеров ид плеера совпадает с ид окна или с именем exe.</summary>
    public AppEntry? Playing(Sys.Track? t) => t is null or { FromSpotify: true } ? Spotify : Entries.Find(e =>
        t.Source.Equals(e.Identity.AppId, StringComparison.OrdinalIgnoreCase)
        || (e.Identity.Exe != null && Path.GetFileNameWithoutExtension(e.Identity.Exe).Equals(Path.GetFileNameWithoutExtension(t.Source), StringComparison.OrdinalIgnoreCase)));
    public AppEntry? Spotify => Entries.Find(e => e.Identity.IsSpotify);

    public AppList()
    {
        var s = Settings.Current;
        if (s.Pins == null)
        {
            s.Pins = PinImport.FromTaskbar();
            s.Save();
        }
        foreach (var p in s.Pins) Entries.Add(new(p, new(p.AppId, p.Exe)) { Pinned = true });
    }

    /// <summary>Сверить список с открытыми окнами. Зовёт Changed, только если есть разница.</summary>
    public void Refresh()
    {
        var windows = TaskWindows();
        foreach (var gone in known.Keys.Except(windows).ToList()) known.Remove(gone);
        foreach (var e in Entries) e.Windows = [];
        foreach (var h in windows)
        {
            if (!known.TryGetValue(h, out var id)) known[h] = id = AppIdentity.Of(h);
            if (id.Unready) { known.Remove(h); continue; }
            var entry = Entries.Find(e => e.Identity.Matches(id));
            if (entry == null) Entries.Add(entry = new(id.ToPin(Win32.TitleOf(h)), id));
            entry.Windows.Add(h);
        }
        Entries.RemoveAll(e => !e.Pinned && e.Windows.Count == 0);
        var front = Win32.GetForegroundWindow();
        if (Win32.ClassOf(front) != Window.ClassName) active = front; // открытое меню бара не в счёт
        foreach (var e in Entries) e.Active = e.Windows.Contains(active);

        var now = string.Join('|', Entries.Select(e => $"{e.Pin.Launch}{e.Pin.AppId}:{e.Windows.Count}:{e.Active}:{e.Pinned}"));
        if (now == shape) return;
        shape = now;
        Changed?.Invoke();
    }

    readonly List<nint> recent = [];

    /// <summary>Окно вышло вперёд.</summary>
    public void Touch(nint h)
    {
        recent.Remove(h);
        recent.Insert(0, h);
        if (recent.Count > 100) recent.RemoveAt(100);
    }

    /// <summary>Окна от недавнего к давнему, первым то, что сейчас впереди.</summary>
    public List<nint> Recent()
    {
        Touch(Win32.GetForegroundWindow());
        return TaskWindows().Select((h, i) => (h, Order: recent.IndexOf(h) is >= 0 and var r ? r : 1000 + i)).OrderBy(x => x.Order).Select(x => x.h).ToList();
    }

    public AppEntry? Of(nint window) => Entries.Find(e => e.Windows.Contains(window));

    static List<nint> TaskWindows()
    {
        var list = new List<nint>();
        Win32.EnumWindows((h, _) =>
        {
            if (!Win32.IsWindowVisible(h) || (Sys.Demo.On && !Sys.Demo.IsOurs(h))) return true;
            var ex = Win32.GetWindowLongPtrW(h, -20);
            var forced = (ex & 0x40000) != 0; // APPWINDOW
            if (!forced && ((ex & 0x80) != 0 || (ex & 0x08000000) != 0 || Win32.GetWindow(h, 4 /* OWNER */) != 0)) return true;
            if (Win32.DwmGetWindowAttribute(h, 14 /* CLOAKED */, out var cloaked, 4) == 0 && cloaked != 0 && !Sys.Demo.On) return true;
            if (Win32.TitleOf(h).Length == 0 || Win32.ClassOf(h) is "Progman" or Window.ClassName) return true;
            list.Add(h);
            return true;
        }, 0);
        return list;
    }

    public void Move(AppEntry entry, int index)
    {
        // Место считаем среди видимых: спрятанный Spotify в счёт не идёт.
        var next = Shown.Where(e => e != entry).Skip(index).FirstOrDefault();
        Entries.Remove(entry);
        Entries.Insert(next == null ? Entries.Count : Entries.IndexOf(next), entry);
        Changed?.Invoke();
    }

    public void TogglePin(AppEntry entry)
    {
        entry.Pinned = !entry.Pinned;
        SavePins();
        Refresh();
    }

    public bool IsPinned(AppIdentity id) => Entries.Exists(e => e.Pinned && e.Identity.Matches(id));

    /// <summary>Закрепить или открепить программу из «Пуска», даже если на баре её нет.</summary>
    public void TogglePin(Pin pin)
    {
        var id = new AppIdentity(pin.AppId, pin.Exe);
        var entry = Entries.Find(e => e.Identity.Matches(id));
        if (entry == null) Entries.Add(entry = new(pin, id));
        TogglePin(entry);
    }

    public void SavePins()
    {
        Settings.Current.Pins = Entries.Where(e => e.Pinned).Select(e => e.Pin).ToList();
        Settings.Current.Save();
    }
}
