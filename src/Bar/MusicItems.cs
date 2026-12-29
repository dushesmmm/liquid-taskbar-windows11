using Vortice.DirectWrite;
using Windows.UI.Composition;
using WindowsBar.Apps;
using WindowsBar.Graphics;
using WindowsBar.Native;
using WindowsBar.Sys;

namespace WindowsBar.Bar;

/// <summary>Обложка, трек и исполнитель. Клик открывает и сворачивает того, кто играет.</summary>
sealed class TrackItem : BarItem
{
    const float Cover = 30, Text = 44, TextWidth = 84; // около десяти букв
    readonly Services services;
    readonly SpriteVisual cover;
    readonly Marquee title;
    readonly TextVisual artist;
    readonly CompositionBrush icon;
    readonly TextVisual note; // играет кто-то без обложки и без своего значка
    readonly Theme theme;
    byte[]? shown;
    bool shownGlass;
    readonly float scale;

    protected override float Grow => 1.03f;

    public TrackItem(Services services, Theme theme, float scale)
    {
        (this.services, this.theme) = (services, theme);
        cover = Gfx.Compositor.CreateSpriteVisual();
        cover.Size = new(Cover);
        title = new(13, FontWeight.SemiBold, theme.Text, scale, TextWidth);
        artist = new(11, FontWeight.Normal, theme.TextDim, scale);
        icon = Icons.Get(services.Apps.Spotify?.Pin ?? new("Spotify", "spotify:", null, SpotifyExe), theme, scale);
        note = new(18, FontWeight.Normal, theme.Text, scale, icon: true);
        note.Set("\uE8D6");
        note.Place(Edge.Upright ? (Metrics.Height - note.Size.X) / 2 : 5 + (Cover - note.Size.X) / 2, ((Edge.Upright ? Metrics.Slot : Metrics.Height) - note.Size.Y) / 2);
        this.scale = scale;
        foreach (var v in new Visual[] { cover, note.Root, title.Root, artist.Root }) Face.Children.InsertAtTop(v);
        Update();
    }

    public static string SpotifyExe => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), @"Spotify\Spotify.exe");

    public void Update()
    {
        var t = services.Player.Track;
        title.Root.IsVisible = artist.Root.IsVisible = t != null && !Edge.Upright; // сбоку на название нет места, оно в панели по наведению
        if (t?.Cover is { } pixels)
        {
            const int size = Player.CoverSize;
            var glass = Settings.Current.GlassCover;
            if (pixels != shown || glass != shownGlass)
                cover.Brush = Gfx.Compositor.CreateSurfaceBrush(Gfx.FromPixels(glass ? GlassIcon.Photo(pixels, size, size, theme.Text) : pixels, size, size));
            shownGlass = glass;
        }
        else cover.Brush = t is null or { FromSpotify: true } ? icon : services.Apps.Playing(t) is { } app ? Icons.Get(app.Pin, theme, scale) : null;
        note.Root.IsVisible = cover.Brush == null;
        shown = t?.Cover;
        Width = Metrics.Slot;
        // Без трека значок один на кнопке и стоит по центру.
        cover.Offset = new(t == null || Edge.Upright ? (Box.X - Cover) / 2 : 5, (Box.Y - Cover) / 2, 0);
        if (t != null && !Edge.Upright)
        {
            title.Set(t.Title, t.Playing);
            artist.Set(t.Artist, TextWidth);
            // Те же две строки, что у часов, поэтому стоят на одной линии с ними.
            var top = MathF.Round((Metrics.Height - title.Root.Size.Y - artist.Size.Y) / 2);
            title.Root.Offset = new(Text, top, 0);
            artist.Place(Text, top + title.Root.Size.Y);
            Width = Text + TextWidth + 4; // постоянная: бар не ездит от трека к треку
        }
        FitFace();
    }

    /// <summary>Название едет тем же шагом, что и столбики.</summary>
    public void Step() => title.Step();

    public override bool HasPreview => services.Player.Track != null;
    public override void Preview(BarWindow bar) => MusicPanel.Open(bar, this);

    public override void Click(MouseButton button, BarWindow bar)
    {
        var t = services.Player.Track;
        if (button == MouseButton.Right) BarMenu.ShowForMusic(this, bar);
        else if (services.Apps.Playing(t) is { } app)
        {
            // В браузере окон бывает много, нужно то, где эта песня.
            var window = t == null || t.FromSpotify ? 0 : app.Windows.Find(w => Win32.TitleOf(w).Contains(t.Title, StringComparison.OrdinalIgnoreCase));
            if (window != 0 && window != Win32.GetForegroundWindow()) AppActions.Activate(window);
            else AppActions.Click(app);
        }
        else if (t is null or { FromSpotify: true }) Shell.Open("spotify:");
    }
}

/// <summary>Столбики, которые прыгают под музыку. Клик ставит на паузу и продолжает.</summary>
sealed class VisualizerItem : BarItem
{
    const int Count = 5;
    const float Thick = 3, Space = 3, Tall = 18, Low = 0.16f;
    static readonly float[] Weight = [0.62f, 0.9f, 1, 0.82f, 0.55f], Speed = [7.3f, 9.1f, 6.1f, 10.7f, 8.3f];

    readonly Player player;
    readonly SpriteVisual[] columns = new SpriteVisual[Count];
    readonly float[] tall = new float[Count];
    float loudest = 0.2f, average;

    public VisualizerItem(Player player, Theme theme)
    {
        this.player = player;
        for (var i = 0; i < Count; i++)
        {
            var v = columns[i] = Gfx.Compositor.CreateSpriteVisual();
            v.Size = new(Thick, Tall);
            v.CenterPoint = new(Thick / 2, Tall / 2, 0);
            v.Offset = Edge.Upright ? new(8 + i * (Thick + Space), 8, 0) : new(8 + i * (Thick + Space), (Metrics.Height - Tall) / 2, 0);
            v.Brush = Gfx.Compositor.CreateColorBrush(theme.Text);
            v.Clip = Gfx.Compositor.CreateGeometricClip(Island.Rounded(v.Size, Thick / 2));
            v.Scale = new(1, Low, 1);
            Face.Children.InsertAtTop(v);
        }
        Update();
    }

    public void Update()
    {
        Width = player.Track == null ? 0 : Edge.Upright ? Tall + 2 * 8 : 2 * 8 + Count * Thick + (Count - 1) * Space;
        Root.IsVisible = Width > 0;
        FitFace();
        if (player.Track is not { Playing: true }) foreach (var v in columns) Motion.Grow(v, Low, 250);
    }

    /// <param name="level">Громкость музыки сейчас, 0..1.</param>
    public void Beat(float level)
    {
        // Тихий трек тоже должен прыгать во всю высоту.
        loudest = MathF.Max(MathF.Max(level, 0.05f), loudest * 0.997f);
        var now = level / loudest;
        average += (now - average) * 0.12f;
        var hit = Math.Clamp(0.45f * now + 2.2f * (now - average), 0, 1);
        var t = Environment.TickCount64 / 1000f;
        for (var i = 0; i < Count; i++)
        {
            var sway = 0.65f + 0.35f * MathF.Sin(t * Speed[i] + i * 1.9f);
            var goal = Low + (1 - Low) * Math.Clamp((0.35f * now + 0.75f * hit) * Weight[i] * sway * 1.25f, 0, 1);
            // Без анимации DWM: она не кончалась бы никогда и держала перерисовку на частоте монитора.
            tall[i] += (goal - tall[i]) * 0.6f;
            columns[i].StopAnimation("Scale.Y");
            columns[i].Scale = new(1, MathF.Max(Low, tall[i]), 1);
        }
    }

    public override void Click(MouseButton button, BarWindow bar)
    {
        if (button == MouseButton.Left) player.Toggle();
        else BarMenu.ShowForMusic(this, bar);
    }
}
