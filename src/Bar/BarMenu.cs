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
            .. TrialDialog.MinutesLeft is not { } left ? [] : new MenuItem[] { new(T("Оставить бар (проба, ещё {0} мин)", left), TrialDialog.Keep), MenuItem.Line },
            Mode(ThemeMode.System, T("Тема как в системе")),
            Mode(ThemeMode.Dark, T("Тёмная")),
            Mode(ThemeMode.Light, T("Светлая")),
            MenuItem.Line,
            new(T("Размер и прозрачность"), () => LookPopup.Open(bar, from)),
            new(T("Стекло"), () => Change(() => s.ShowGlass = !s.ShowGlass), s.ShowGlass),
            new(T("Прозрачные значки"), () => Change(() => s.GlassIcons = !s.GlassIcons), s.GlassIcons),
            new(T("Музыка"), () => Change(() => s.ShowMusic = !s.ShowMusic), s.ShowMusic),
            new(T("Погода"), () =>
            {
                if (s.WeatherLatitude == null) { PlacePanel.Open(bar, from); return; } // сначала узнаем, где
                Change(() => s.ShowWeather = !s.ShowWeather);
                if (s.ShowWeather) bar.Services.Weather.Refresh();
            }, Weather.Enabled),
            new(T("Лимит Claude"), () => Change(() => s.ShowTokens = !s.ShowTokens), s.ShowTokens),
            new(T("Процессор и память"), () => Change(() => s.ShowLoad = !s.ShowLoad), s.ShowLoad),
            new(T("На всех мониторах"), () => Change(() => { s.AllScreens = !Screen.UseAll; Screen.Override = null; }), Screen.UseAll),
            MenuItem.Line,
            new(T("Alt+Tab через бар"), () => Keys(() => s.AltTab = !s.AltTab), s.AltTab),
            new(T("Win+Tab через бар"), () => Keys(() => s.WinTab = !s.WinTab), s.WinTab),
            new(T("Win+V через бар"), () => Keys(() => s.WinV = !s.WinV), s.WinV),
            new(T("Картинки по пробелу"), () => Keys(() => s.PicturePeek = !s.PicturePeek), s.PicturePeek),
            MenuItem.Line,
            .. !Program.CanReplace ? [] : new MenuItem[]
            {
                new(T("Родная панель задач"), () => { s.NativeTaskbar = !s.NativeTaskbar; s.Save(); BarHost.TaskbarChanged(); }, s.NativeTaskbar),
                new(T("Win открывает этот «Пуск»"), () => Keys(() => s.WinKey = !s.WinKey), s.WinKey),
            },
            new(T("Запускать вместе с Windows"), () => Autostart.On = !Autostart.On, Autostart.On),
            new(T("Язык"), () => Languages(bar, from)),
            MenuItem.Line,
            new(T("О программе"), () => Shell.Open("https://github.com/dushesmmm/liquid-taskbar-windows11")),
            new(T("Выйти"), () => Win32.PostQuitMessage(0)),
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

    static void Languages(BarWindow bar, BarItem? from) => bar.OpenMenu(Lang.All.Select(l =>
        new MenuItem(l.Name, () => Change(() => Settings.Current.Language = l.Code), Lang.Code == l.Code)).ToList(), from);

    /// <summary>Свои пункты кнопки, последним - настройки всего бара.</summary>
    public static void ShowWith(BarItem item, BarWindow bar, params MenuItem[] own) =>
        bar.OpenMenu([.. own, MenuItem.Line, new(T("Настройки бара"), () => Show(bar, item))], item);

    public static void ShowForClock(BarItem item, BarWindow bar)
    {
        var s = Settings.Current;
        ShowWith(item, bar,
            new(T("Секунды"), () => Clock(() => s.ClockSeconds = !s.ClockSeconds), s.ClockSeconds),
            new(T("День недели"), () => Clock(() => s.ClockWeekday = !s.ClockWeekday), s.ClockWeekday),
            new(T("Дата"), () => Clock(() => s.ClockDate = !s.ClockDate), s.ClockDate),
            MenuItem.Line,
            new(T("Настройки времени"), () => Shell.Open("ms-settings:dateandtime")));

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
            items.Add(new(t.Playing ? T("Пауза") : T("Играть"), player.Toggle));
            items.Add(new(T("Следующий трек"), player.Next));
            items.Add(new(T("Предыдущий трек"), player.Previous));
            items.Add(MenuItem.Line);
        }
        var s = Settings.Current;
        items.Add(new(T("Прозрачная обложка"), () => { s.GlassCover = !s.GlassCover; s.Save(); BarHost.MusicChanged(); }, s.GlassCover));
        items.Add(MenuItem.Line);
        if (bar.Services.Apps.Playing(player.Track) is { } e) AddApp(items, e, bar, pin: false);
        else if (player.Track is null or { FromSpotify: true }) items.Add(new(T("Открыть Spotify"), () => Shell.Open("spotify:")));
        bar.OpenMenu(items, item);
    }

    static void AddApp(List<MenuItem> items, AppEntry e, BarWindow bar, bool pin = true)
    {
        items.Add(new(e.Pin.Name, () => AppActions.Launch(e)));
        if (!e.Identity.IsPackaged && !e.Identity.IsExplorer) items.Add(new(T("От администратора"), () => AppActions.LaunchAsAdmin(e)));
        if (pin) items.Add(new(e.Pinned ? T("Открепить") : T("Закрепить"), () => bar.Services.Apps.TogglePin(e)));
        if (e.Windows.Count > 0) items.Add(new(e.Windows.Count > 1 ? T("Закрыть все окна") : T("Закрыть"), () => AppActions.Close(e)));
    }
}
