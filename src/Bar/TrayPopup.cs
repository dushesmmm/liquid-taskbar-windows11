using System.Numerics;
using Vortice.DirectWrite;
using Windows.UI.Composition;
using WindowsBar.Apps;
using WindowsBar.Graphics;
using WindowsBar.Native;

namespace WindowsBar.Bar;

/// <summary>Значки трея над стрелкой в быстрых настройках. Под курсором подпись, клики уходят программе.</summary>
sealed class TrayPopup : GlassPopup
{
    const float Slot = 40, Pad = 10, Icon = 16, HintHigh = 26, Room = 30;
    const int Columns = 5, ClickMs = 400;

    static TrayPopup? open;
    static long closed = -ClickMs;
    readonly Func<float, Anchor> place;
    readonly List<TrayIcon> icons;
    readonly AppList apps;
    readonly ShapeVisual mark = Mark(new(Slot), 12);
    readonly ContainerVisual pictures = Gfx.Compositor.CreateContainerVisual(), hint = Gfx.Compositor.CreateContainerVisual();
    int over = -1;

    /// <param name="place">По ширине окошка говорит, где ему встать.</param>
    public static void Toggle(AppList apps, Func<float, Anchor> place)
    {
        // Нажатие на стрелку уже закрыло окошко: оно потеряло фокус.
        if (Environment.TickCount64 - closed < ClickMs) return;
        Show(apps, place, null);
    }

    static void Show(AppList apps, Func<float, Anchor> place, TrayPopup? instead)
    {
        var icons = TrayIcons.Visible;
        if (icons.Count == 0) return;
        var size = new Vector2(Math.Min(icons.Count, Columns), (icons.Count + Columns - 1) / Columns) * Slot + new Vector2(2 * Pad);
        new TrayPopup(apps, place, icons, size, place(size.X) with { Instead = instead }).Open();
    }

    /// <summary>Значки сменились.</summary>
    public static void Refresh()
    {
        if (open is not { } p) return;
        var now = TrayIcons.Visible;
        if (now.Count == 0) p.Close(true);
        else if (now.Count != p.icons.Count) Show(p.apps, p.place, p);
        else if (!now.SequenceEqual(p.icons))
        {
            p.icons.Clear();
            p.icons.AddRange(now);
            p.Draw();
        }
    }

    TrayPopup(AppList apps, Func<float, Anchor> place, List<TrayIcon> icons, Vector2 size, Anchor at) : base(size, at, "Бар: значки")
    {
        (this.apps, this.place, this.icons) = (apps, place, icons);
        Panel.Content.Children.InsertAtTop(mark);
        Panel.Content.Children.InsertAtTop(pictures);
        Group.Children.InsertAtTop(hint); // выше стекла, в запасе окна под тень
        Draw();
        open = this;
        var half = Slot / 2 * Scale;
        TrayIcons.Places = icons.Select((x, i) => (x, i)).DistinctBy(p => (p.x.Window, p.x.Id)).ToDictionary(p => (p.x.Window, p.x.Id), p =>
        {
            var m = PointAt(CornerOf(p.i) + new Vector2(Slot / 2));
            return new Rect { Left = (int)(m.X - half), Top = (int)(m.Bottom - half), Right = (int)(m.X + half), Bottom = (int)(m.Bottom + half) };
        });
    }

    static Vector2 CornerOf(int i) => new(Pad + i % Columns * Slot, Pad + i / Columns * Slot);

    int At(Vector2 p)
    {
        var (x, y) = ((int)MathF.Floor((p.X - Pad) / Slot), (int)MathF.Floor((p.Y - Pad) / Slot));
        var i = y * Columns + x;
        return x < 0 || y < 0 || x >= Columns || i >= icons.Count ? -1 : i;
    }

    void Draw()
    {
        pictures.Children.RemoveAll();
        for (var i = 0; i < icons.Count; i++)
        {
            var (pixels, w, h) = PictureOf(icons[i]);
            var v = Gfx.Compositor.CreateSpriteVisual();
            v.Size = new(Icon);
            v.Brush = Gfx.Compositor.CreateSurfaceBrush(Gfx.FromPixels(pixels, w, h));
            v.Offset = new(CornerOf(i) + new Vector2((Slot - Icon) / 2), 0);
            pictures.Children.InsertAtTop(v);
        }
        Light(over);
    }

    (byte[] Pixels, int Width, int Height) PictureOf(TrayIcon icon)
    {
        var (pixels, w, h) = IconPixels.Trim(icon.Picture!.Value);
        if (!Settings.Current.GlassIcons) return (pixels, w, h);
        // Chrome рисуем тем же рисунком, что на баре. Его же значок микрофона или камеры не трогаем.
        if (AppIdentity.Of(icon.Window).IsChrome && GlassIcon.LooksLikeChrome(pixels))
        {
            w = h = (int)MathF.Ceiling(Icon * 2 * Scale);
            GlassIcon.Chrome(pixels = new byte[w * h * 4], w, h, Look.Text, IsMainChrome(icon.Window));
        }
        else GlassIcon.Apply(pixels, w, h, Look.Text);
        return (pixels, w, h);
    }

    // У другого профиля свой процесс: узнаём его по окнам, которые уже стоят на баре.
    bool IsMainChrome(nint window)
    {
        var pid = TrayIcons.PidOf(window);
        var entry = apps.Entries.Find(e => e.Identity.IsChrome && e.Windows.Exists(w => TrayIcons.PidOf(w) == pid));
        return entry?.Pin.AppId is null or "Chrome";
    }

    void Light(int i)
    {
        over = i;
        mark.Opacity = i >= 0 ? 1 : 0;
        hint.Children.RemoveAll();
        if (i < 0) return;
        mark.Offset = new(CornerOf(i), 0);
        if (icons[i].Name.Length == 0) return;
        var t = new TextVisual(12, FontWeight.Normal, Look.Ink, Scale);
        t.Set(icons[i].Name, Size.X + 2 * Room - 20);
        var wide = MathF.Ceiling(t.Size.X) + 20;
        var x = Metrics.ShadowRoom + Math.Clamp(CornerOf(i).X + (Slot - wide) / 2, -Room, Size.X + Room - wide);
        var y = Metrics.ShadowRoom - HintHigh - 6;
        var plate = Island.Fill(new(wide, HintHigh), 9, Gfx.Compositor.CreateColorBrush(Look.Text));
        plate.Offset = new(x, y, 0);
        t.Place(x + 10, y + (HintHigh - t.Size.Y) / 2);
        hint.Children.InsertAtTop(plate);
        hint.Children.InsertAtTop(t.Root);
    }

    protected override void Hover(Vector2 p)
    {
        if (At(p) is var i && i != over) Light(i);
    }

    // Закроемся сами, когда программа выведет своё окно или меню.
    protected override void Click(Vector2 p) => Send(p, 0x201);
    protected override void RightClick(Vector2 p) => Send(p, 0x204);

    void Send(Vector2 p, uint button)
    {
        if (At(p) is >= 0 and var i) TrayIcons.Click(icons[i], button);
    }

    protected override nint? OnMessage(uint msg, nint w, nint l)
    {
        switch (msg)
        {
            case 0x200: Win32.TrackLeave(Hwnd); break;
            case 0x2A3: Light(-1); return 0; // мышь ушла
            case 0x203 when At(PointOf(l)) is >= 0 and var i: TrayIcons.DoubleClick(icons[i]); return 0;
        }
        return base.OnMessage(msg, w, l);
    }

    public override void Dispose()
    {
        if (open == this) (open, closed) = (null, Environment.TickCount64);
        base.Dispose();
    }
}
