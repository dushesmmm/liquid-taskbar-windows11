using System.Numerics;
using Vortice.DirectWrite;
using Windows.UI.Composition;
using WindowsBar.Graphics;
using WindowsBar.Native;
using WindowsBar.Sys;

namespace WindowsBar.Bar;

/// <summary>Песня и управление ею. Открывается наведением на обложку, фокус не берёт. Чего плеер не умеет, того на панели нет.</summary>
sealed class MusicPanel : SliderPopup
{
    const float Inset = 14, Wide = 300, Cover = Player.CoverSize, Track = 6, TrackTop = Inset + Cover + 16, KeysTop = TrackTop + 32, KeyStep = 52, VolumeHigh = 30, VolumeTop = KeysTop + PanelKey.Size + 8;
    const int Steps = 1000, StepMs = 250, AskEvery = 4;
    const nint StepTimer = 3;
    static MusicPanel? shown;

    readonly Player player;
    readonly SpriteVisual cover = Gfx.Compositor.CreateSpriteVisual();
    readonly TextVisual title, artist, now, length, note;
    readonly Slider place;
    readonly Slider? loud; // громкость самой программы, та же, что в микшере
    readonly AppVolume? volume;
    readonly PanelKey shuffle, back, play, next, repeat;
    byte[]? drawn;
    bool drawnGlass;
    float skipTo = -1;
    long skipped;
    int ticks;

    public static void Open(BarWindow bar, BarItem from)
    {
        if (shown != null) return;
        CloseCurrent();
        var t = bar.Services.Player.Track;
        var exe = bar.Services.Apps.Playing(t)?.Identity.Exe is { } path ? Path.GetFileName(path) : t?.FromSpotify == true ? "Spotify.exe" : null;
        shown = new(bar.Services.Player, AppVolume.Of(exe), bar.AnchorOf(from));
        shown.Open(focus: false);
    }

    public static void Refresh()
    {
        if (shown is not { } p) return;
        if (p.player.Track == null) p.Close(false); else p.Draw();
    }

    MusicPanel(Player player, AppVolume? volume, Anchor at) : base(new(Wide + 2 * Inset, volume == null ? KeysTop + PanelKey.Size + Inset - 4 : VolumeTop + VolumeHigh + Inset), at, "Бар: музыка")
    {
        (this.player, this.volume) = (player, volume);
        TextVisual Text(float size, FontWeight weight, float opacity = 1, bool icon = false)
        {
            var t = new TextVisual(size, weight, Look.Text, Scale, icon);
            t.Root.Opacity = opacity;
            Panel.Content.Children.InsertAtTop(t.Root);
            return t;
        }
        (cover.Size, cover.Offset) = (new(Cover), new(Inset, Inset, 0));
        cover.Clip = Gfx.Compositor.CreateGeometricClip(Island.Rounded(new(Cover), 12));
        Panel.Content.Children.InsertAtTop(cover);
        (title, artist) = (Text(16, FontWeight.SemiBold), Text(13, FontWeight.Normal, 0.75f));
        (now, length, note) = (Text(11, FontWeight.Normal, 0.75f), Text(11, FontWeight.Normal, 0.75f), Text(30, FontWeight.Normal, icon: true));
        note.Set("\uE8D6");
        note.Place(Inset + (Cover - note.Size.X) / 2, Inset + (Cover - note.Size.Y) / 2);
        place = new(new(Inset, TrackTop), Wide, Track, 0, Steps, 0, Look, Scale, v => skipTo = v * player.Length / Steps);
        Panel.Content.Children.InsertAtTop(place.Root);
        PanelKey Key(int i, string glyph, float size, Action click)
        {
            var k = new PanelKey(glyph, size, new(Size.X / 2 + (i - 2) * KeyStep - PanelKey.Size / 2, KeysTop), Look, Scale, click);
            Panel.Content.Children.InsertAtTop(k.Root);
            return k;
        }
        shuffle = Key(0, "\uE8B1", 16, player.Shuffle);
        back = Key(1, "\uE892", 18, player.Previous);
        play = Key(2, "\uE768", 24, player.Toggle);
        next = Key(3, "\uE893", 18, player.Next);
        repeat = Key(4, "\uE8EE", 16, player.Repeat);
        if (volume != null)
        {
            loud = new(new(Inset, VolumeTop), Wide, VolumeHigh, 0, 100, volume.Level, Look, Scale, v => { volume.Set(v); loud!.SetIcon(Icon(v)); }, Icon(volume.Level));
            Panel.Content.Children.InsertAtTop(loud.Root);
            Sliders.Add(loud);
        }
        Sliders.Add(place);
        player.AskTime();
        Draw();
        Win32.SetTimer(Hwnd, StepTimer, StepMs, 0);
    }

    IEnumerable<PanelKey> Keys => [shuffle, back, play, next, repeat];

    void Draw()
    {
        if (player.Track is not { } t) return;
        const float left = Inset + Cover + 14, wide = Wide - Cover - 14;
        title.Set(t.Title, wide, 2);
        artist.Set(t.Artist, wide);
        var top = Inset + (Cover - title.Size.Y - artist.Size.Y - 2) / 2;
        title.Place(left, top);
        artist.Place(left, top + title.Size.Y + 2);
        var glass = Settings.Current.GlassCover;
        if (t.Cover is { } pixels && (pixels != drawn || glass != drawnGlass))
        {
            const int n = Player.CoverSize;
            cover.Brush = Gfx.Compositor.CreateSurfaceBrush(Gfx.FromPixels(glass ? GlassIcon.Photo(pixels, n, n, Look.Text) : pixels, n, n));
        }
        else if (t.Cover == null) cover.Brush = null;
        (drawn, drawnGlass) = (t.Cover, glass);
        note.Root.IsVisible = t.Cover == null;
        play.Set(t.Playing ? "\uE769" : "\uE768");
        Step();
    }

    void Step()
    {
        var (all, able) = (player.Length, player.Able);
        var on = all > 0;
        place.Root.IsVisible = now.Root.IsVisible = length.Root.IsVisible = on;
        shuffle.Show(able.Shuffle != null, able.Shuffle == true);
        repeat.Show(able.Repeat != null, able.Repeat > 0);
        repeat.Set(able.Repeat == 1 ? "\uE8ED" : "\uE8EE");
        // Плеер узнаёт о перемотке не сразу: пока не ответил, держим выбранное место, иначе полоска прыгнет назад.
        if (Held == null && skipTo >= 0 && Environment.TickCount64 - skipped > 800) skipTo = -1;
        var at = skipTo >= 0 ? skipTo : player.Position;
        if (on && Held == null) place.Show((int)(at / all * Steps));
        now.Set(Clock(at));
        length.Set(Clock(all));
        now.Place(Inset, TrackTop + Track + 5);
        length.Place(Inset + Wide - length.Size.X, TrackTop + Track + 5);
    }

    static string Icon(int level) => level == 0 ? "\uE74F" : level < 34 ? "\uE993" : level < 67 ? "\uE994" : "\uE995";

    protected override void Wheel(int steps) => loud?.Set(loud.Value + 2 * steps);

    static string Clock(float s) => s >= 3600 ? TimeSpan.FromSeconds(s).ToString(@"h\:mm\:ss") : TimeSpan.FromSeconds(s).ToString(@"m\:ss");

    protected override void Released()
    {
        if (skipTo < 0) return;
        skipped = Environment.TickCount64;
        if (player.Able.Seek) player.Seek(skipTo); else skipTo = -1;
        Step();
    }

    protected override void Hover(Vector2 p)
    {
        foreach (var k in Keys) k.Light(k.Has(p));
    }

    protected override void Click(Vector2 p) => Keys.FirstOrDefault(k => k.Has(p))?.Click();

    protected override nint? OnMessage(uint msg, nint w, nint l)
    {
        switch (msg)
        {
            case 0x21: return 3; // MOUSEACTIVATE: игра или видео остаются впереди
            case 0x113 when w == StepTimer:
                if (++ticks % AskEvery == 0) player.AskTime();
                Step();
                return 0;
            case 0x200: Win32.TrackLeave(Hwnd); break;
            case 0x2A3: Hover(new(-1)); return 0;
        }
        return base.OnMessage(msg, w, l);
    }

    public override void Dispose()
    {
        if (shown == this) shown = null;
        volume?.Dispose();
        base.Dispose();
    }
}

/// <summary>Круглая кнопка плеера. Включённая - с подсветкой.</summary>
sealed class PanelKey
{
    public const float Size = 44;
    readonly ShapeVisual mark;
    readonly TextVisual glyph;
    readonly Vector2 at;
    readonly Action click;
    bool on;

    public ContainerVisual Root { get; } = Gfx.Compositor.CreateContainerVisual();

    public PanelKey(string sign, float size, Vector2 at, Theme look, float scale, Action click)
    {
        (this.at, this.click) = (at, click);
        Root.Offset = new(at, 0);
        mark = GlassPopup.Mark(new(Size), Size / 2);
        glyph = new(size, FontWeight.Normal, look.Text, scale, icon: true);
        Root.Children.InsertAtTop(mark);
        Root.Children.InsertAtTop(glyph.Root);
        Set(sign);
    }

    public void Set(string sign)
    {
        glyph.Set(sign);
        glyph.Place((Size - glyph.Size.X) / 2, (Size - glyph.Size.Y) / 2);
    }

    public void Show(bool visible, bool on)
    {
        (Root.IsVisible, this.on) = (visible, on);
        glyph.Root.Opacity = on ? 1 : 0.6f;
        if (mark.Opacity < 1) mark.Opacity = on ? 0.6f : 0;
    }

    public void Light(bool over) => mark.Opacity = over ? 1 : on ? 0.6f : 0;
    public bool Has(Vector2 p) => Root.IsVisible && Vector2.Distance(p, at + new Vector2(Size / 2)) <= Size / 2;
    public void Click() => click();
}
