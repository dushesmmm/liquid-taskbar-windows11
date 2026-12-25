using WindowsBar.Apps;
using WindowsBar.Graphics;
using WindowsBar.Native;
using WindowsBar.Sys;

namespace WindowsBar.Bar;

/// <summary>Что лежит в меню бара и в меню программы.</summary>
static class BarMenu
{
    const int MaxWindows = 8;

    public static void Show(BarWindow bar, BarItem? from = null)
    {
        var s = Settings.Current;
        bar.OpenMenu(
        [
            .. TrialDialog.MinutesLeft is not { } left ? [] : new MenuItem[] { new($"Оставить бар (проба, ещё {left} мин)", TrialDialog.Keep), MenuItem.Line },
            Mode(ThemeMode.System, "Тема как в системе"),
            Mode(ThemeMode.Dark, "Тёмная"),
            Mode(ThemeMode.Light, "Светлая"),
            MenuItem.Line,
            new("Размер и прозрачность", () => LookPopup.Open(bar, from)),
            new("Стекло", () => Change(() => s.ShowGlass = !s.ShowGlass), s.ShowGlass),
            new("Прозрачные значки", () => Change(() => s.GlassIcons = !s.GlassIcons), s.GlassIcons),
            new("Музыка", () => Change(() => s.ShowMusic = !s.ShowMusic), s.ShowMusic),
            new("Погода", () =>
            {
                if (s.WeatherLatitude == null) { PlacePanel.Open(bar, from); return; } // сначала узнаем, где
                Change(() => s.ShowWeather = !s.ShowWeather);
                if (s.ShowWeather) bar.Services.Weather.Refresh();
            }, Weather.Enabled),
            new("Лимит Claude", () => Change(() => s.ShowTokens = !s.ShowTokens), s.ShowTokens),
            new("Процессор и память", () => Change(() => s.ShowLoad = !s.ShowLoad), s.ShowLoad),
            new("На всех мониторах", () => Change(() => { s.AllScreens = !Screen.UseAll; Screen.Override = null; }), Screen.UseAll),
            MenuItem.Line,
            new("Alt+Tab через бар", () => Keys(() => s.AltTab = !s.AltTab), s.AltTab),
            new("Win+Tab через бар", () => Keys(() => s.WinTab = !s.WinTab), s.WinTab),
            new("Win+V через бар", () => Keys(() => s.WinV = !s.WinV), s.WinV),
            new("Картинки по пробелу", () => Keys(() => s.PicturePeek = !s.PicturePeek), s.PicturePeek),
            MenuItem.Line,
            .. !Program.CanReplace ? [] : new MenuItem[]
            {
                new("Родная панель задач", () => { s.NativeTaskbar = !s.NativeTaskbar; s.Save(); BarHost.TaskbarChanged(); }, s.NativeTaskbar),
                new("Win открывает этот «Пуск»", () => Keys(() => s.WinKey = !s.WinKey), s.WinKey),
            },
            new("Запускать вместе с Windows", () => Autostart.On = !Autostart.On, Autostart.On),
            MenuItem.Line,
            new("О программе", () => Shell.Open("https://github.com/dushesmmm/liquid-taskbar-windows11")),
            new("Выйти", () => Win32.PostQuitMessage(0)),
        ], from);

        static void Keys(Action change)
        {
            change();
            Settings.Current.Save();
            BarHost.KeysChanged();
        }

        MenuItem Mode(ThemeMode mode, string text) =>
            new(text, () => Change(() => { s.Theme = mode; Theme.Override = null; }), Theme.Mode == mode);
    }

    /// <summary>Свои пункты кнопки, последним - настройки всего бара.</summary>
    public static void ShowWith(BarItem item, BarWindow bar, params MenuItem[] own) =>
        bar.OpenMenu([.. own, MenuItem.Line, new("Настройки бара", () => Show(bar, item))], item);

    public static void ShowForClock(BarItem item, BarWindow bar)
    {
        var s = Settings.Current;
        ShowWith(item, bar,
            new("Секунды", () => Clock(() => s.ClockSeconds = !s.ClockSeconds), s.ClockSeconds),
            new("День недели", () => Clock(() => s.ClockWeekday = !s.ClockWeekday), s.ClockWeekday),
            new("Дата", () => Clock(() => s.ClockDate = !s.ClockDate), s.ClockDate),
            MenuItem.Line,
            new("Настройки времени", () => Shell.Open("ms-settings:dateandtime")));

        static void Clock(Action change)
        {
            change();
            Settings.Current.Save();
            BarHost.ClockChanged();
        }
    }

    static void Change(Action change)
    {
        change();
        Settings.Current.Save();
        BarHost.RequestRebuild();
    }

    /// <summary>Несколько окон, а живых картинок нет: выбираем по названию.</summary>
    public static void ShowWindows(AppItem item, BarWindow bar) => bar.OpenMenu(Windows(item.Entry), item);

    static List<MenuItem> Windows(AppEntry e) => e.Windows.Take(MaxWindows)
        .OrderBy(h => h) // порядок окон не должен прыгать от клика к клику
        .Select(h => new MenuItem(Win32.TitleOf(h), () => AppActions.Activate(h), e.Active && h == e.Windows[0])).ToList();

    public static void ShowFor(AppItem item, BarWindow bar)
    {
        var e = item.Entry;
        var items = new List<MenuItem>();
        foreach (var g in JumpList.For(e.Identity))
        {
            if (g.Title != null) items.Add(new(g.Title));
            foreach (var j in g.Entries) items.Add(new(j.Title, () => Shell.Open(j.File, args: j.Args, dir: j.Dir)));
            items.Add(MenuItem.Line);
        }
        AddApp(items, e, bar);
        bar.OpenMenu(items, item);
    }

    public static void ShowForMusic(BarItem item, BarWindow bar)
    {
        var items = new List<MenuItem>();
        var player = bar.Services.Player;
        if (player.Track is { } t)
        {
            items.Add(new(t.Playing ? "Пауза" : "Играть", player.Toggle));
            items.Add(new("Следующий трек", player.Next));
            items.Add(new("Предыдущий трек", player.Previous));
            items.Add(MenuItem.Line);
        }
        var s = Settings.Current;
        items.Add(new("Прозрачная обложка", () => { s.GlassCover = !s.GlassCover; s.Save(); BarHost.MusicChanged(); }, s.GlassCover));
        items.Add(MenuItem.Line);
        if (bar.Services.Apps.Playing(player.Track) is { } e) AddApp(items, e, bar, pin: false);
        else if (player.Track is null or { FromSpotify: true }) items.Add(new("Открыть Spotify", () => Shell.Open("spotify:")));
        bar.OpenMenu(items, item);
    }

    static void AddApp(List<MenuItem> items, AppEntry e, BarWindow bar, bool pin = true)
    {
        items.Add(new(e.Pin.Name, () => AppActions.Launch(e)));
        if (!e.Identity.IsPackaged && !e.Identity.IsExplorer) items.Add(new("От администратора", () => AppActions.LaunchAsAdmin(e)));
        if (pin) items.Add(new(e.Pinned ? "Открепить" : "Закрепить", () => bar.Services.Apps.TogglePin(e)));
        if (e.Windows.Count > 0) items.Add(new(e.Windows.Count > 1 ? "Закрыть все окна" : "Закрыть", () => AppActions.Close(e)));
    }
}
