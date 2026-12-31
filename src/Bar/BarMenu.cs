using WindowsBar.Apps;
using WindowsBar.Graphics;
using WindowsBar.Native;
using WindowsBar.Sys;

namespace WindowsBar.Bar;

/// <summary>Что лежит в меню бара и в меню программы.</summary>
static class BarMenu
{
    const int MaxWindows = 8;

    public static void Show(BarWindow bar, BarItem? from = null) => bar.OpenMenu(
    [
        .. TrialDialog.MinutesLeft is not { } left ? [] : new MenuItem[] { new(T("Оставить бар (проба, ещё {0} мин)", left), TrialDialog.Keep), MenuItem.Line },
        .. Updates.Now == Updates.Stage.Found ? new MenuItem[] { new(T("Обновить до {0}", Updates.Version), SettingsPages.Update().Press), MenuItem.Line } : [],
        new(T("Настройки бара"), () => SettingsPanel.Open(bar)),
        new(T("Диспетчер задач"), TaskManager.Open),
        MenuItem.Line,
        new(T("Выйти"), () => Win32.PostQuitMessage(0)),
    ], from);

    /// <summary>Свои пункты кнопки, последним - настройки всего бара.</summary>
    public static void ShowWith(BarItem item, BarWindow bar, params MenuItem[] own) =>
        bar.OpenMenu([.. own, MenuItem.Line, new(T("Настройки бара"), () => SettingsPanel.Open(bar))], item);

    public static void ShowForClock(BarItem item, BarWindow bar)
    {
        var s = Settings.Current;
        ShowWith(item, bar,
            new(T("Секунды"), () => Clock(() => s.ClockSeconds = !s.ClockSeconds), s.ClockSeconds),
            new(T("День недели"), () => Clock(() => s.ClockWeekday = !s.ClockWeekday), s.ClockWeekday),
            new(T("Дата"), () => Clock(() => s.ClockDate = !s.ClockDate), s.ClockDate),
            new(T("Язык ввода"), BarHost.ToggleLanguage, s.ShowLanguage),
            MenuItem.Line,
            new(T("Настройки времени"), () => Shell.Open("ms-settings:dateandtime")));

        static void Clock(Action change)
        {
            change();
            Settings.Current.Save();
            BarHost.ClockChanged();
        }
    }

    public static void ShowForLanguage(BarItem item, BarWindow bar)
    {
        var target = InputLanguage.Target; // меню сейчас заберёт фокус
        ShowWith(item, bar,
        [
            .. InputLanguage.All.Select(l => new MenuItem(InputLanguage.Name(l), () => InputLanguage.Switch(target, l), l == InputLanguage.Now)),
            MenuItem.Line,
            new(T("Скрыть"), BarHost.ToggleLanguage),
            new(T("Настройки языка"), () => Shell.Open("ms-settings:regionlanguage")),
        ]);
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
