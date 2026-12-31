using WindowsBar.Apps;
using WindowsBar.Graphics;
using WindowsBar.Native;
using WindowsBar.Sys;
using WindowsBar.Wallpaper;

namespace WindowsBar.Bar;

/// <summary>Что лежит в разделах настроек. Сами строки рисует SettingsPanel.</summary>
static class SettingsPages
{
    const string Site = "https://github.com/dushesmmm/liquid-taskbar-windows11", Out = "\uE8A7", Next = "\uE76C";
    static Settings S => Settings.Current;

    public static readonly (string Name, string Glyph, Action<SettingsPanel> Fill)[] All =
    [
        ("Вид", "\uE790", Look),
        ("Размер и место", "\uE90D", Place),
        ("Обои", "\uE91B", Walls),
        ("Текст песни", "\uE8BD", Words),
        ("Блоки", "\uF0E2", Blocks),
        ("Часы", "\uE823", Clock),
        ("Окна", "\uE7C4", Windows),
        ("Клавиши", "\uE765", Keys),
        ("Система", "\uE770", System),
    ];

    static void Look(SettingsPanel p)
    {
        ThemeMode[] modes = [ThemeMode.System, ThemeMode.Dark, ThemeMode.Light];
        p.Choice(T("Тема"), [T("Как в системе"), T("Тёмная"), T("Светлая")], Array.IndexOf(modes, Theme.Mode), i => Rebuild(() => { S.Theme = modes[i]; Theme.Override = null; }));
        p.Toggle(T("Стекло"), T("Без него кнопки лежат прямо на обоях"), () => S.ShowGlass, () => Rebuild(() => S.ShowGlass = !S.ShowGlass));
        p.Toggle(T("Прозрачные значки"), "", () => S.GlassIcons, () => Rebuild(() => S.GlassIcons = !S.GlassIcons));
        p.Toggle(T("Увеличивать значки"), T("Программы растут под мышью"), () => S.GrowIcons, () => Rebuild(() => S.GrowIcons = !S.GrowIcons));
        if (S.GrowIcons) p.Slide(T("Размер под мышью"), "%", Settings.MinGrow, Settings.MaxGrow, S.GrowTo, 5, v => { S.GrowTo = v; BarHost.ShowWave(); });
        p.Slide(T("Прозрачность стекла"), "%", 0, 100, S.GlassClear, 5, v => { S.GlassClear = v; p.Retint(); BarHost.Retint(); });
    }

    static void Place(SettingsPanel p)
    {
        var up = Edge.Upright;
        BarEdge[] edges = [BarEdge.Left, BarEdge.Bottom, BarEdge.Right];
        p.Choice(T("Край экрана"), [T("Левый"), T("Нижний"), T("Правый")], Array.IndexOf(edges, S.BarEdge), i => { S.BarEdge = edges[i]; BarHost.EdgeChanged(); });
        BarPlace[] places = [BarPlace.Left, BarPlace.Center, BarPlace.Right];
        p.Choice(T("Место бара"), up ? [T("Сверху"), T("По центру"), T("Снизу")] : [T("Слева"), T("По центру"), T("Справа")], Array.IndexOf(places, S.BarPlace), i => { S.BarPlace = places[i]; S.Save(); BarHost.PlaceChanged(); p.Refresh(); });
        var height = p.Slide(up ? T("Ширина бара") : T("Высота бара"), " px", Settings.MinHeight, Settings.MaxHeight, S.BarHeight, 1, v => { S.BarHeight = v; BarHost.Resized(); });
        var gap = (Native.Taskbar.Replaced, up) switch { (true, true) => T("Отступ с боков"), (true, false) => T("Отступ сверху и снизу"), (false, true) => T("Отступ от края экрана"), _ => T("Отступ от низа экрана") };
        var bottom = p.Slide(gap, " px", 0, Settings.MaxBottom, S.BarBottom, 1, v => { S.BarBottom = v; BarHost.Resized(); });
        p.Link(T("Вернуть обычный размер"), "", "\uE7A7", () =>
        {
            var usual = new Settings();
            height.Set(usual.BarHeight);
            bottom.Set(usual.BarBottom);
            S.Save();
        });
    }

    /// <summary>Раздел меняет то, что стоит посреди рабочего стола.</summary>
    public static bool ShowsDesktop(int page) => All[page].Name is "Обои" or "Текст песни";

    static void Walls(SettingsPanel p)
    {
        p.Toggle(T("Живые обои"), T("Фон в цветах обложки, часы и музыка"), () => S.Wallpaper, () => { S.Wallpaper = !S.Wallpaper; S.Save(); WallLink.Sync(); });
        WallScene[] scenes = [WallScene.Beosound, WallScene.Vinyl, .. Enum.GetValues<WallScene>().Where(x => !Room.Is(x) && x != WallScene.Auto), WallScene.Auto];
        p.Pick(T("Фон"), "", [T("Шесть дисков"), T("Винил"), T("Шёлк"), T("Жидкий цвет"), T("Горы"), T("Капли"), T("Сияние"), T("Орбита"), T("Рифлёное стекло"), T("Дюны"), T("Эверест"), T("Волны"), T("У каждой песни свой")], Array.IndexOf(scenes, S.WallScene), i => Change(() => S.WallScene = scenes[i]));
        var plate = !Room.Is(S.WallScene);
        if (plate) p.Choice(T("Стекло плашки"), [T("Чистое"), T("Матовое"), T("Толстое"), T("Нет")], (int)S.WallGlass, i => Change(() => S.WallGlass = (WallGlass)i));
        if (plate) p.Choice(T("Плашка"), [T("Обычная"), T("Обложка"), T("Строка"), T("Часы")], (int)S.WallPlate, i => Change(() => S.WallPlate = (WallPlate)i));
        if (plate) p.Choice(T("Под песней"), [T("Столбики"), T("Время"), T("Дорожка"), T("Ничего")], (int)S.WallTrack, i => Change(() => S.WallTrack = (WallTrack)i));
        if (S.WallScene == WallScene.Beosound) p.Toggle(T("Искать обложки"), T("Для следующих дисков. Спросит Deezer и iTunes"), () => S.FindCovers, () => { S.FindCovers = !S.FindCovers; S.Save(); WallLink.Sync(); });
        if (!plate) p.Choice(T("Свет"), [T("По времени"), T("День"), T("Ночь")], (int)S.WallLight, i => Change(() => S.WallLight = (WallLight)i));
        p.Choice(T("Движение"), [T("Плавное"), T("Экономное"), T("Без движения")], (int)S.WallMotion, i => Change(() => S.WallMotion = (WallMotion)i));
        p.Toggle(T("Двигать на паузе"), T("И когда музыки нет"), () => S.WallIdle, () => { S.WallIdle = !S.WallIdle; S.Save(); WallLink.Sync(); });
        if (Screen.All().Count > 1)
        {
            p.Choice(T("Мониторы"), [T("Главный"), T("Все"), T("Одна картина")], (int)S.WallScreens, i => Change(() => S.WallScreens = (WallScreens)i));
            if (plate) p.Choice(T("Часы и песня"), [T("Главный"), T("Второй"), T("Все"), T("Нигде")], (int)S.WallPlateOn, i => Change(() => S.WallPlateOn = (WallPlateOn)i));
        }

        void Change(Action change) => ChangeWall(p, change);
    }

    static void Words(SettingsPanel p)
    {
        p.Toggle(T("Текст песни"), S.WallMotion == WallMotion.Still ? T("Не виден, пока у обоев стоит «Без движения»") : T("На живых обоях. Ищет на lrclib.net"), () => S.WallLyrics, () => ChangeWall(p, () => S.WallLyrics = !S.WallLyrics));
        if (!S.WallLyrics) return;
        if (!S.Wallpaper) p.Toggle(T("Живые обои"), T("Выключены, а текст виден только на них"), () => S.Wallpaper, () => ChangeWall(p, () => S.Wallpaper = true));
        p.Pick(T("Разметка"), "", [T("Две строки"), T("Одна крупная"), T("Столбец")], (int)S.WallLyricLayout, i => ChangeWall(p, () => S.WallLyricLayout = (LyricLayout)i));
        var spots = LyricSpot.Choices;
        // Новое место ставит строки так, как в нём принято; переключатель ниже это меняет.
        if (spots.Length > 1) p.Pick(T("Место на экране"), "", [.. spots.Select(Spot)], Math.Max(0, Array.IndexOf(spots, S.WallLyricWhere)), i => ChangeWall(p, () => (S.WallLyricWhere, S.WallLyricCenter) = (spots[i], null)));
        p.Toggle(T("Выравнивать по центру"), "", () => LyricSpot.Centered, () => ChangeWall(p, () => S.WallLyricCenter = !LyricSpot.Centered));
        p.Choice(T("Размер"), [T("Мелкий"), T("Обычный"), T("Крупный")], (int)S.WallLyricSize, i => ChangeWall(p, () => S.WallLyricSize = (LyricSize)i));
        p.Pick(T("Подсветка"), T("Время слов бывает примерным"), [T("Караоке"), T("По словам"), T("Строка целиком")], (int)S.WallLyricFill, i => ChangeWall(p, () => S.WallLyricFill = (LyricFill)i));
        p.Toggle(T("Стекло текста"), T("Без него буквы ровные, без бликов"), () => S.WallLyricGlass, () => ChangeWall(p, () => S.WallLyricGlass = !S.WallLyricGlass));
        if (S.WallLyricLayout != LyricLayout.One) p.Choice(T("Соседние строки"), [T("Тусклые"), T("Обычные"), T("Яркие")], (int)S.WallLyricRest, i => ChangeWall(p, () => S.WallLyricRest = (LyricRest)i));
    }

    static string Spot(LyricWhere w) => T(w switch
    {
        LyricWhere.TopLeft => "Слева вверху", LyricWhere.Top => "Вверху", LyricWhere.TopRight => "Справа вверху",
        LyricWhere.Left => "Слева", LyricWhere.Right => "Справа",
        LyricWhere.BottomLeft => "Слева внизу", LyricWhere.Bottom => "Внизу", LyricWhere.BottomRight => "Справа внизу",
        _ => "Обычное",
    });

    static void ChangeWall(SettingsPanel p, Action change)
    {
        change();
        S.Save();
        WallLink.Sync();
        p.Refresh();
    }

    static void Blocks(SettingsPanel p)
    {
        p.Toggle(T("Музыка"), T("Обложка, трек и столбики"), () => S.ShowMusic, () => Rebuild(() => S.ShowMusic = !S.ShowMusic));
        p.Toggle(T("Прозрачная обложка"), "", () => S.GlassCover, () => { S.GlassCover = !S.GlassCover; S.Save(); BarHost.MusicChanged(); });
        p.Toggle(T("Искать обложки"), T("Если Spotify не дал: спросит Deezer и iTunes"), () => S.FindCovers, () => { S.FindCovers = !S.FindCovers; S.Save(); WallLink.Sync(); });
        p.Toggle(T("Погода"), "", () => Weather.Enabled, () =>
        {
            if (S.WeatherLatitude == null) { PlacePanel.Open(p.Bar, null); return; } // сначала узнаем, где
            Rebuild(() => S.ShowWeather = !S.ShowWeather);
            if (S.ShowWeather) p.Bar.Services.Weather.Refresh();
        });
        p.Link(T("Город"), S.WeatherPlace ?? T("Не выбран"), Next, () => PlacePanel.Open(p.Bar, null));
        p.Toggle(T("Язык ввода"), T("Слева от времени, если языков больше одного"), () => S.ShowLanguage, BarHost.ToggleLanguage);
        p.Toggle(T("Лимит Claude"), "", () => S.ShowTokens, () => Rebuild(() => S.ShowTokens = !S.ShowTokens));
        p.Toggle(T("Процессор и память"), "", () => S.ShowLoad, () => Rebuild(() => S.ShowLoad = !S.ShowLoad));
        p.Toggle(T("Видеокарта"), "", () => S.ShowGpu, () => Rebuild(() => S.ShowGpu = !S.ShowGpu));
    }

    static void Clock(SettingsPanel p)
    {
        p.Toggle(T("Секунды"), "", () => S.ClockSeconds, () => Change(() => S.ClockSeconds = !S.ClockSeconds));
        p.Toggle(T("День недели"), "", () => S.ClockWeekday, () => Change(() => S.ClockWeekday = !S.ClockWeekday));
        p.Toggle(T("Дата"), "", () => S.ClockDate, () => Change(() => S.ClockDate = !S.ClockDate));
        p.Link(T("Настройки времени"), "", Out, () => Shell.Open("ms-settings:dateandtime"));

        static void Change(Action change) { change(); S.Save(); BarHost.ClockChanged(); }
    }

    static void Windows(SettingsPanel p)
    {
        p.Toggle(T("Окна ныряют в стекло"), T("Сворачиваются в бар и всплывают обратно"), () => S.DiveWindows, () => { S.DiveWindows = !S.DiveWindows; S.Save(); BarHost.DiveChanged(); });
        p.Toggle(T("На всех мониторах"), "", () => Screen.UseAll, () => Rebuild(() => { S.AllScreens = !Screen.UseAll; Screen.Override = null; }));
        p.Toggle(T("Свой калькулятор"), T("Стеклянный, вместо калькулятора Windows"), () => S.OwnCalculator, () => { S.OwnCalculator = !S.OwnCalculator; S.Save(); });
        if (!Program.CanReplace) return;
        p.Toggle(T("Поверх окон"), T("Развёрнутые окна доходят до низа экрана"), () => S.OverWindows, () => { S.OverWindows = !S.OverWindows; S.Save(); BarHost.SpaceChanged(); });
        p.Toggle(T("Родная панель задач"), T("Бар встанет над ней"), () => S.NativeTaskbar, () => { S.NativeTaskbar = !S.NativeTaskbar; S.Save(); BarHost.TaskbarChanged(); });
    }

    static void Keys(SettingsPanel p)
    {
        p.Toggle(T("Alt+Tab через бар"), "", () => S.AltTab, () => Change(() => S.AltTab = !S.AltTab));
        p.Toggle(T("Win+Tab через бар"), "", () => S.WinTab, () => Change(() => S.WinTab = !S.WinTab));
        p.Toggle(T("Win+V через бар"), "", () => S.WinV, () => Change(() => S.WinV = !S.WinV));
        p.Toggle(T("Картинки по пробелу"), T("В проводнике"), () => S.PicturePeek, () => Change(() => S.PicturePeek = !S.PicturePeek));
        if (Program.CanReplace) p.Toggle(T("Win открывает этот «Пуск»"), "", () => S.WinKey, () => Change(() => S.WinKey = !S.WinKey));

        static void Change(Action change) { change(); S.Save(); BarHost.KeysChanged(); }
    }

    static void System(SettingsPanel p)
    {
        p.Toggle(T("Запускать вместе с Windows"), "", () => Autostart.On, () => Autostart.On = !Autostart.On);
        p.Toggle(T("Лёгкое стекло"), T("Почти вдвое меньше нагрузка на видеокарту"), () => GlassCost.Light, () => { Rebuild(() => S.LightGlass = !GlassCost.Light); });
        var all = Lang.All;
        p.Choice(T("Язык"), [.. all.Select(l => l.Name)], all.FindIndex(l => l.Code == Lang.Code), i => Rebuild(() => S.Language = all[i].Code));
        p.Toggle(T("Искать обновления раз в день"), T("Спрашивает GitHub, сам не ставит"), () => S.CheckUpdates, () => { S.CheckUpdates = !S.CheckUpdates; S.Save(); BarHost.AskUpdates(); });
        var (say, press) = Update();
        p.Link(T("Обновления"), say, "\uE72C", press);
        p.Link(T("Что нового"), "", Next, () => NewsDialog.Open(p.Bar.Screen));
        p.Link(T("О программе"), T("Версия {0}", typeof(SettingsPages).Assembly.GetName().Version!.ToString(3)), Out, () => Shell.Open(Site));
    }

    /// <summary>Что сказать об обновлении и что сделает щелчок.</summary>
    public static (string Say, Action Press) Update() => Updates.Now switch
    {
        Updates.Stage.Asking => (T("Проверяю..."), () => { }),
        Updates.Stage.Latest => (T("Стоит последняя версия"), Updates.Check),
        Updates.Stage.Found when Updates.Installed => (T("Есть {0}, нажми - поставлю", Updates.Version), Updates.Install),
        Updates.Stage.Found => (T("Есть {0}, открыть страницу", Updates.Version), () => Shell.Open(Updates.Page)),
        Updates.Stage.Loading => (T("Скачиваю, {0}%", Updates.Percent), () => { }),
        Updates.Stage.Failed => (T("Не получилось, нажми ещё раз"), Updates.Check),
        _ => (T("Проверить сейчас"), Updates.Check),
    };

    static void Rebuild(Action change)
    {
        change();
        S.Save();
        BarHost.RequestRebuild();
    }
}
