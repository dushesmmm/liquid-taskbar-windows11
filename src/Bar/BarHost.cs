using System.Diagnostics;
using WindowsBar.Apps;
using WindowsBar.Graphics;
using WindowsBar.Native;
using WindowsBar.Sys;

namespace WindowsBar.Bar;

/// <summary>Держит по бару на монитор, следит за экранами, темой, временем, окнами, звуком и сетью.</summary>
sealed partial class BarHost : Window
{
    public const string Title = "Бар: ядро";
    public const uint QuitMessage = 0x8001;
    const uint RebuildMessage = 0x8002, CheckMessage = 0x8003, SyncMessage = 0x8004, VolumeMessage = 0x8005, NetworkMessage = 0x8006,
        MusicMessage = 0x8007, WeatherMessage = 0x8008, AppsMessage = 0x8009, ResizeMessage = 0x800A, KeyMessage = 0x800B, TrayMessage = 0x800C, NoticesMessage = 0x800E;
    const nint TickTimer = 1, RebuildTimer = 2, VolumeTimer = 3, BeatTimer = 4, SecondTimer = 5, IconTimer = 6;
    const int BeatMs = 31; // два шага системного таймера, ровно 32 кадра в секунду

    static BarHost? current;
    readonly List<BarWindow> bars = [];
    readonly WinEventProc onWindow;
    readonly List<nint> hooks = [];
    readonly Services services;
    readonly PlayerMeter meter = new();
    bool beating, syncQueued, resizeQueued;
    string shape = "";
    long lastFrame;
    int ticks;

    public BarHost() : base(ExToolWindow | ExNoActivate, Title)
    {
        Peek.Changed += () => bars.ForEach(b => b.SyncBackdrop());
        current = this;
        var hwnd = Hwnd; // звук и сеть зовут из чужих потоков
        services = new(new AppList(),
            new Volume(() => Win32.PostMessageW(hwnd, VolumeMessage, 0, 0)),
            new Network(() => Win32.PostMessageW(hwnd, NetworkMessage, 0, 0)),
            new Load(),
            new Player(() => Win32.PostMessageW(hwnd, MusicMessage, 0, 0)),
            new Tokens(), new ClaudeLimits(),
            new Weather(() => Win32.PostMessageW(hwnd, WeatherMessage, 0, 0)), new Search.Engine(), new Traffic(),
            new Notices(() => Win32.PostMessageW(hwnd, NoticesMessage, 0, 0)));
        services.Search.Refresh(() => Win32.PostMessageW(hwnd, AppsMessage, 0, 0));
        services.Limits.Refresh();
        services.Apps.Changed += () => { PrepareDive(); bars.ForEach(b => b.SyncApps()); PreviewPopup.Refresh(); TaskView.Refresh(); };
        services.Apps.Refresh();
        Icons.Prepare(services.Apps.Entries.Select(e => e.Pin), Theme.Current, Screen.ForBar()[0].Scale * BarWindow.Zoom);
        Rebuild(); Dimmer.Apply();
        SyncTaskbar();
        Win32.SetTimer(Hwnd, TickTimer, 1000, 0); TickClock();
        KeysChanged(); ListenUpdates(); WatchLanguage();
        if (Program.ShowTray) TrayWindow.Start(() => Win32.PostMessageW(hwnd, TrayMessage, 0, 0));
        onWindow = OnWindowEvent;
        // FOREGROUND; CAPTURESTART; MINIMIZE; CREATE..REORDER; LOCATIONCHANGE; CLOAKED, UNCLOAKED
        foreach (var (from, to) in new (uint, uint)[] { (3, 3), (8, 8), (0x16, 0x17), (0x8001, 0x8004), (0x800B, 0x800B), (0x8017, 0x8018) })
            hooks.Add(Win32.SetWinEventHook(from, to, 0, onWindow, 0, 0, 2 /* SKIPOWNPROCESS */));
    }

    public static void RequestRebuild() => Win32.PostMessageW(current!.Hwnd, RebuildMessage, 0, 0);

    /// <summary>Высоту или отступ тянут ползунком. Несколько шагов подряд сливаются в один.</summary>
    public static void Resized() =>
        current!.resizeQueued = current.resizeQueued || Win32.PostMessageW(current.Hwnd, ResizeMessage, 0, 0);

    public static void Retint() => current!.bars.ForEach(b => b.Retint());

    public static void MusicChanged() => current!.bars.ForEach(b => b.UpdateMusic());

    public static void ClockChanged() => current!.TickClock();

    // С секундами просыпаемся ровно на смене секунды, иначе цифры прыгают через одну.
    void TickClock()
    {
        bars.ForEach(b => b.UpdateClock());
        if (Settings.Current.ClockSeconds) Win32.SetTimer(Hwnd, SecondTimer, 1010 - DateTime.Now.Millisecond, 0);
        else Win32.KillTimer(Hwnd, SecondTimer);
    }

    /// <summary>Островки сейчас растут: цикл сообщений должен идти покадрово.</summary>
    public bool Animating => Dive.Running || bars.Exists(b => b.Moving);

    public void Step()
    {
        var now = Stopwatch.GetTimestamp();
        var dt = lastFrame == 0 ? 1 / 144f : (float)Stopwatch.GetElapsedTime(lastFrame, now).TotalSeconds;
        lastFrame = now;
        bars.ForEach(b => b.Step(dt)); Dive.Step(dt);
        if (!Animating) lastFrame = 0;
    }

    // От чего зависит вид бара снаружи: экраны, тема, анимации.
    static string Shape()
    {
        Motion.Refresh(); GlassCost.Look(Screen.ForBar().Select(s => s.Handle));
        static string Of(Rect r) => $"{r.Left},{r.Top},{r.Right},{r.Bottom}";
        return $"{Theme.Current}|{Motion.Enabled}|{GlassCost.Light}|{LanguageItem.Wanted}|" + string.Join('|', Screen.ForBar().Select(s => $"{s.Handle}:{Of(s.Bounds)}:{(Taskbar.Replaced ? "" : Of(s.Work))}:{s.Floor}:{s.Scale}"));
    }

    void Rebuild()
    {
        var open = SettingsPanel.Keep();
        Dive.Stop(); VolumeToast.Drop(); WatchLanguage(); Motion.Refresh();
        bars.ForEach(b => b.Dispose());
        bars.Clear();
        shape = Shape();
        foreach (var s in Screen.ForBar()) bars.Add(new BarWindow(s, services, live: false));
        CheckFullscreen();
        SyncReserve();
        open?.Renew(bars.Find(b => b.Screen.Handle == open.Bar.Screen.Handle) ?? bars[0]);
    }

    // Новый бар встаёт поверх старого, и только потом старый уходит: так ничего не мигает.
    void Resize()
    {
        Dive.Stop(); var old = bars.ToList(); bars.Clear();
        foreach (var s in Screen.ForBar()) bars.Add(new BarWindow(s, services, live: true));
        CheckFullscreen();
        Gfx.Commit();
        Win32.DwmFlush();
        old.ForEach(b => b.Dispose());
        Win32.SetTimer(Hwnd, ReserveTimer, ReserveMs, 0);
    }

    void OnWindowEvent(nint hook, uint ev, nint hwnd, int obj, int child, uint thread, uint time)
    {
        if (ev == 8) { Dive.Pressed(Win32.GetAncestor(hwnd, 2 /* ROOT */)); return; }
        if (ev == 0x800B && obj == -9 /* CURSOR */) { Dive.MouseMoved(); return; }
        if (obj != 0 || child != 0 || hwnd == 0) return; // каретка, элементы внутри окна
        if (ev == 0x8002 && Taskbar.Replaced && Taskbar.Is(hwnd)) SyncTaskbar(); // проводник показал панель снова
        if (ev == 0x16) Dive.Minimized(hwnd);
        if (ev == 3)
        {
            services.Apps.Touch(hwnd); Win32.SetTimer(Hwnd, FrontTimer, 40, 0);
            Win32.PostMessageW(Hwnd, CheckMessage, 0, 0);
        }
        if (Win32.GetAncestor(hwnd, 1) != Win32.GetDesktopWindow() && ev != 0x8001) return;
        if (ev == 0x800B)
        {
            if (!Win32.GetWindowRect(hwnd, out var r)) return;
            Dive.Moved(hwnd, r);
            var stale = false;
            foreach (var b in bars) stale |= b.WindowMoved(hwnd, r);
            Gfx.Commit();
            if (!stale) return;
        }
        if (syncQueued) return;
        syncQueued = Win32.PostMessageW(Hwnd, SyncMessage, 0, 0);
    }

    // Значки «Пуска» читаем заранее и по одному, чтобы он открывался сразу.
    void WarmIcons()
    {
        var theme = Theme.Current;
        var left = bars.Select(b => b.Screen.Scale).Distinct()
            .SelectMany(s => StartPopup.Pins(services).Where(p => Icons.Cached(p, theme, s) == null).Select(p => (Pin: p, Scale: s))).ToList();
        if (left.Count > 0) Icons.Get(left[0].Pin, theme, left[0].Scale);
        if (left.Count > 1) Win32.SetTimer(Hwnd, IconTimer, 30, 0); else Win32.KillTimer(Hwnd, IconTimer);
    }

    // Уровень звука спрашиваем, только пока музыка играет и столбики видно.
    void CheckBeat()
    {
        var want = Motion.Enabled && services.Player.Track is { Playing: true } && bars.Exists(b => b.WantsBeat);
        if (want == beating) return;
        beating = want;
        if (want) Win32.SetTimer(Hwnd, BeatTimer, BeatMs, 0);
        else { Win32.KillTimer(Hwnd, BeatTimer); meter.Drop(); }
    }

    void Tick()
    {
        ticks++;
        SyncTaskbar();
        services.Apps.Refresh();
        services.Traffic.Update();
        NetworkPopup.Refresh();
        if (ticks % 2 == 0)
        {
            services.Volume.Reconnect();
            services.Limits.Refresh();
            bars.ForEach(b => b.UpdateClaude());
            if (Settings.Current.ShowLoad || Settings.Current.ShowGpu)
            {
                services.Load.Update();
                bars.ForEach(b => b.UpdateLoad());
            }
        }
        if (ticks % 60 == 0) { AskUpdates(); bars.ForEach(b => b.UpdateWeather()); } // старые данные убираем
        if (ticks % 10 == 0) services.Network.Refresh(); // об уровне Wi-Fi Windows не сообщает
        bars.ForEach(b => { b.Tick(); b.StayUp(); }); Dive.Expire();
        CheckFullscreen();
    }

    protected override nint? OnMessage(uint msg, nint w, nint l)
    {
        switch (msg)
        {
            case 0x113 when w == TickTimer:
                if (!Whole()) return 0;
                Tick(); CheckDialogs();
                return 0;
            case 0x113 when w == RebuildTimer:
                Win32.KillTimer(Hwnd, RebuildTimer);
                Dimmer.Apply(); if (Shape() != shape) Rebuild(); // Windows шлёт это и по пустякам
                return 0;
            case 0x113 when w == VolumeTimer:
                Win32.KillTimer(Hwnd, VolumeTimer);
                bars.ForEach(b => b.VolumeSettled());
                return 0;
            case 0x113 when w == SecondTimer:
                TickClock();
                return 0;
            case 0x113 when w == BeatTimer:
                var level = meter.Level(services.Player.Track?.FromSpotify == true);
                bars.ForEach(b => b.Beat(level));
                return 0;
            case AppsMessage:
                if (Settings.Current.StartPins == null && services.Search.StartPins is { Count: > 0 } pins)
                {
                    Settings.Current.StartPins = pins;
                    Settings.Current.Save();
                }
                WarmIcons();
                return 0;
            case 0x113 when w == FrontTimer: FrontChanged(); return 0;
            case 0x113 when w == CoverTimer: Win32.KillTimer(Hwnd, CoverTimer); CheckFullscreen(); return 0;
            case 0x113 when w == ReserveTimer: SyncReserve(); return 0;
            case 0x113 when w == GuardTimer: SyncTaskbar(); return 0;
            case LanguageMessage: bars.ForEach(b => b.UpdateLanguage()); return 0;
            case 0x113 when w == IconTimer:
                WarmIcons();
                return 0;
            case KeyMessage:
                if ((KeyCommand)w == KeyCommand.Look) PicturePeek.Toggle();
                else if ((KeyCommand)w == KeyCommand.StopLook) PicturePeek.Close();
                else Switcher.Do((KeyCommand)w, services.Apps);
                return 0;
            case 0x312 when bars.Count > 0: // WM_HOTKEY
                HotKey(w);
                return 0;
            case ResizeMessage:
                resizeQueued = false;
                Resize();
                return 0;
            case SyncMessage:
                syncQueued = false;
                services.Apps.Refresh();
                bars.ForEach(b => b.SyncBackdrop());
                return 0;
            case VolumeMessage:
                bars.ForEach(b => b.VolumeChanged());
                QuickPanel.VolumeChanged();
                Win32.SetTimer(Hwnd, VolumeTimer, 1500, 0);
                return 0;
            case NetworkMessage:
                bars.ForEach(b => b.UpdateNetwork());
                return 0;
            case MusicMessage:
                services.Apps.OtherPlays = services.Player.Track is { FromSpotify: false };
                if (services.Player.Track?.FromSpotify == true && !Demo.On) SpotifyVolume.Ask(services.Apps.Spotify?.Windows.FirstOrDefault() ?? 0);
                bars.ForEach(b => b.UpdateMusic()); MusicPanel.Refresh();
                CheckBeat();
                return 0;
            case WeatherMessage:
                bars.ForEach(b => b.UpdateWeather());
                return 0;
            case CheckMessage:
                CheckFullscreen();
                return 0;
            case RebuildMessage:
                Rebuild();
                return 0;
            case 0x7E or 0x1A or 0x2E0: // DISPLAYCHANGE, SETTINGCHANGE, DPICHANGED идут пачками
                Win32.SetTimer(Hwnd, RebuildTimer, 400, 0);
                return null;
            case UpdateMessage: SettingsPanel.Reread("Система"); return 0;
            case TrayMessage: QuickPanel.TrayChanged(); return 0;
            case NoticesMessage: QuickPanel.NoticesChanged(); NoticesPanel.Refresh(); return 0;
            case QuitMessage:
                Win32.PostQuitMessage(0);
                return 0;
        }
        return null;
    }

    public override void Dispose()
    {
        hooks.ForEach(h => Win32.UnhookWinEvent(h)); Dive.Release();
        Reserve.Clear(); Dimmer.Reset();
        TrayWindow.Stop();
        services.Tokens.Dispose();
        services.Weather.Dispose(); services.Notices.Dispose();
        GlassPopup.CloseCurrent(); GlassPopup.Finish();
        bars.ForEach(b => b.Dispose());
        base.Dispose();
    }
}
