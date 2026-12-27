using System.Numerics;
using WindowsBar.Apps;
using WindowsBar.Graphics;
using WindowsBar.Native;
using WindowsBar.Sys;

namespace WindowsBar.Bar;

/// <summary>То, что показывает бар. Одно на все мониторы.</summary>
sealed record Services(AppList Apps, Volume Volume, Network Network, Load Load, Player Player, Tokens Tokens, ClaudeLimits Limits, Weather Weather, Search.Engine Search, Traffic Traffic, Notices Notices);

/// <summary>Картинка бара на одном мониторе. Клики пропускает насквозь, мышь ловит InputWindow.</summary>
sealed partial class BarWindow : GlassWindow
{
    const nint HideTimer = 1, HoverTimer = 2;
    const int HoverMs = 350;

    readonly Services services;
    readonly Rect bounds;
    readonly InputWindow input;
    readonly List<IslandGroup> groups = [];
    readonly IslandGroup appGroup;
    readonly Dictionary<AppEntry, AppItem> appItems = [];
    readonly Theme theme = Theme.Current;
    readonly ClockItem clock;
    readonly NetworkItem network;
    readonly VolumeItem volume;
    readonly List<LoadItem> loads = [];
    readonly ClaudeItem? claude;
    readonly WeatherItem? weather;
    readonly TrackItem? track;
    readonly VisualizerItem? visualizer;
    BarItem? hovered;
    bool hidden = true;

    public Screen Screen { get; }
    public PointerState Pointer { get; }
    public bool Moving => groups.Exists(g => g.Moving);

    /// <param name="live">Высоту меняют прямо сейчас: появляемся без анимации.</param>
    public BarWindow(Screen screen, Services services, bool live)
        : base(ExNoActivate | ExLayered | ExTransparent, "Бар", BoundsOn(screen), ScaleOn(screen), lens: Settings.Current.ShowGlass)
    {
        (Screen, this.services, bounds) = (screen, services, BoundsOn(screen));
        Pointer = new(this);

        // Обычный порядок. Свой пользователь собирает мышью, «Пуск» всегда первый.
        Add("start", new StartItem(theme));
        var show = Settings.Current;
        if (HasMusic)
        {
            track = new(services, theme, Scale);
            visualizer = new(services.Player, theme);
            Add("music", track, visualizer);
        }
        appGroup = Add("apps");
        if (show.ShowLoad) loads.AddRange([new("\uE950", () => services.Load.Cpu, theme, Scale), new("\uEEA0", () => services.Load.Memory, theme, Scale)]);
        if (show.ShowGpu) loads.Add(new("\uF211", () => services.Load.Gpu, theme, Scale));
        UpdateLoad();
        if (loads.Count > 0) Add("load", [.. loads]);
        if (show.ShowTokens)
        {
            claude = new(services, theme, Scale);
            Add("claude", claude);
        }
        network = new(services.Network, theme, Scale);
        volume = new(services.Volume, theme, Scale);
        clock = new(theme, Scale);
        if (Weather.Enabled) weather = new(services.Weather, theme, Scale);
        Add("status", weather == null ? [network, volume, clock] : [network, volume, weather, clock]);
        SortBlocks();

        input = new InputWindow(Pointer);
        input.Place(bounds);
        SyncApps(animate: false);

        Group.Opacity = 0;
        Group.Offset = Lowered;
        SetHidden(false);
        if (!live) return;
        Group.StopAnimation("Opacity");
        Group.StopAnimation("Offset");
        Group.Opacity = 1;
        Group.Offset = Vector3.Zero;
    }

    IslandGroup Add(string name, params BarItem[] items)
    {
        var island = new Island(Metrics.Height, theme.Body, theme, Scale, Backdrop, bare: !Settings.Current.ShowGlass, Metrics.BarRadius);
        foreach (var i in items) island.Content.Children.InsertAtTop(i.Root);
        Group.Children.InsertAtTop(island.Root);
        Group.Children.InsertAtBottom(island.Shadow);
        var g = new IslandGroup(name, island, [.. items], Scale);
        groups.Add(g);
        return g;
    }

    static Vector3 Lowered => new(0, Metrics.ShadowRoom, 0);

    public static float Zoom => Settings.Current.BarHeight / Metrics.Height;
    static float ScaleOn(Screen s) => s.Scale * Zoom;

    // Окно во всю ширину: островки растут внутри, само окно не двигается.
    static Rect BoundsOn(Screen s)
    {
        var h = (int)MathF.Round((Metrics.Height + 2 * Metrics.ShadowRoom) * ScaleOn(s));
        var bottom = s.Floor + (int)MathF.Round(Metrics.ShadowRoom * ScaleOn(s) - Settings.Current.BarGap * s.Scale);
        return new() { Left = s.Bounds.Left, Top = bottom - h, Right = s.Bounds.Right, Bottom = bottom };
    }

    /// <summary>Привести кнопки программ к списку: порядок, метки, новые и закрытые.</summary>
    public void SyncApps(bool animate = true)
    {
        // Программы стоят по центру, поэтому место считаем по более широкой стороне.
        var middle = groups.IndexOf(appGroup);
        float Side(IEnumerable<IslandGroup> side) => side.Sum(g => g.Items.Sum(i => i.Width) + 2 * Metrics.Pad + Metrics.Gap);
        var others = 2 * MathF.Max(Side(groups.Take(middle)), Side(groups.Skip(middle + 1)));
        var fits = Math.Max(1, (int)((bounds.Width / Scale - others - 6 * Metrics.Pad) / Metrics.AppSlot));
        var shown = services.Apps.Shown.Take(fits).ToList();

        foreach (var gone in appItems.Keys.Except(shown).ToList())
        {
            Pointer.Forget(appItems[gone]);
            appGroup.Island.Content.Children.Remove(appItems[gone].Root);
            appItems.Remove(gone);
        }
        appGroup.Items.Clear();
        foreach (var e in shown)
        {
            if (!appItems.TryGetValue(e, out var item))
            {
                appItems[e] = item = new(e, theme, Scale);
                appGroup.Island.Content.Children.InsertAtTop(item.Root);
                if (animate) { item.Root.Opacity = 0; Motion.Fade(item.Root, 1, 220); }
            }
            item.Update();
            appGroup.Items.Add(item);
        }
        Layout();
    }

    void Layout()
    {
        foreach (var g in groups) g.Layout(Pointer.Dragged);
        PlaceGroups();
        var (left, width) = Span(g => g.TargetWidth);
        var x = left;
        input.SetShape(groups.Select(g =>
        {
            var r = (x * Scale, Metrics.ShadowRoom * Scale, g.TargetWidth * Scale, Metrics.Height * Scale);
            x += g.TargetWidth + Metrics.Gap;
            return r;
        }).ToList(), Metrics.BarRadius * Scale);
        SyncBackdrop();
    }

    /// <summary>Один кадр роста островков.</summary>
    public void Step(float dt)
    {
        if (!Moving) return;
        groups.ForEach(g => g.Step(dt));
        PlaceGroups();
    }

    public BarItem? Hit(Vector2 px) => groups.Select(g => g.Hit(px / Scale)).FirstOrDefault(i => i != null);

    public bool IsOverItem(int x, int y) => !hidden && Hit(new(x - bounds.Left, y - bounds.Top)) != null;

    public float ToPoints(float px) => px / Scale;

    public Anchor AnchorOf(BarItem? item)
    {
        var center = item != null && groups.Find(g => g.Items.Contains(item)) is { } g
            ? (g.X + item.X + item.Width / 2) * Scale : bounds.Width / 2f;
        return new(Screen, bounds.Left + center, bounds.Top + (Metrics.ShadowRoom - Metrics.Gap) * Scale, item, Zoom);
    }

    public void OpenMenu(List<MenuItem> items, BarItem? from) => GlassMenu.Open(items, AnchorOf(from));

    public Services Services => services;

    public void UpdateClock()
    {
        var before = clock.Width;
        clock.Update();
        if (clock.Width != before) Layout();
    }

    public void Tick()
    {
        UpdateClock();
        SyncBackdrop();
    }

    public void Retint() => groups.ForEach(g => g.Island.Tint(Theme.Current.Body));

    public void UpdateLoad() => loads.ForEach(l => l.Update());
    public void UpdateWeather()
    {
        if (weather == null) return;
        weather.Update();
        Layout(); // ширина зависит от числа
    }
    public void UpdateClaude() => claude?.Update();

    public void UpdateMusic()
    {
        if (HasMusic != (track != null)) { BarHost.RequestRebuild(); return; }
        if (track == null) return;
        track.Update();
        visualizer!.Update();
        SyncApps(); // ширина островка другая, программ может влезть больше или меньше
    }

    // Без Spotify на компьютере островок появляется, только когда что-то играет.
    bool HasMusic => Settings.Current.ShowMusic && (services.Player.Track != null || services.Apps.Spotify != null || File.Exists(TrackItem.SpotifyExe));

    /// <summary>Есть ли смысл слушать уровень звука.</summary>
    public bool WantsBeat => !hidden && visualizer != null;
    public void Beat(float level)
    {
        visualizer?.Beat(level);
        track?.Step();
    }

    public void UpdateNetwork() => network.Update();
    public void VolumeChanged() => volume.Changed();
    public void VolumeSettled() => volume.Settle();

    public void SyncBackdrop()
    {
        if (!hidden) Backdrop?.Sync();
    }

    /// <summary>Окно сдвинулось. true - надо заново собрать, что лежит под баром.</summary>
    public bool WindowMoved(nint hwnd, Rect r) =>
        !hidden && Backdrop != null && !Backdrop.Follow(hwnd, r) && (Backdrop.Has(hwnd) || Backdrop.Overlaps(r));

    /// <summary>Прячем на время полноэкранной игры или видео. Можно передумать на полпути.</summary>
    public void SetHidden(bool hide)
    {
        if (hidden == hide) return;
        hidden = hide;
        if (hide)
        {
            GlassPopup.CloseCurrent();
            input.Hide();
            Motion.Offset(Group, Lowered);
            Motion.Fade(Group, 0);
            Win32.SetTimer(Hwnd, HideTimer, 300, 0);
        }
        else
        {
            Win32.KillTimer(Hwnd, HideTimer);
            Show();
            SyncBackdrop();
            input.Show();
            Motion.Offset(Group, Vector3.Zero);
            Motion.Fade(Group, 1, 180);
        }
    }

    protected override nint? OnMessage(uint msg, nint w, nint l)
    {
        if (msg != 0x113 /* WM_TIMER */) return null;
        Win32.KillTimer(Hwnd, w);
        if (w == HideTimer && hidden) Hide();
        if (w == HoverTimer) Preview();
        return 0;
    }

    /// <summary>Навели: через миг покажем окна программы или скорость сети. Если превью уже открыто - сразу.</summary>
    public void HoverChanged(BarItem? item)
    {
        StopHover();
        hovered = item;
        if (hovered is not { HasPreview: true }) return;
        if (GlassPopup.CurrentHovering) Preview();
        else Win32.SetTimer(Hwnd, HoverTimer, HoverMs, 0);
    }

    public void StopHover() => Win32.KillTimer(Hwnd, HoverTimer);

    void Preview()
    {
        if (hidden || hovered is not { HasPreview: true } item) return;
        if (GlassPopup.CurrentOwner == null || GlassPopup.CurrentHovering) item.Preview(this);
    }

    public override void Dispose()
    {
        input.Dispose();
        base.Dispose();
    }
}
