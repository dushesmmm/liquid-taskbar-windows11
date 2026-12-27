using System.Numerics;
using Vortice.DirectWrite;
using Windows.UI.Composition;
using WindowsBar.Apps;
using WindowsBar.Graphics;
using WindowsBar.Native;

namespace WindowsBar.Bar;

/// <summary>Живые картинки окон программы. Мышь на картинке - на экране остаётся только это окно. Клик выбирает окно, крестик закрывает.</summary>
sealed class PreviewPopup : GlassPopup
{
    const float Inset = 10, Pad = 8, Title = 30, Cross = 28;
    static readonly Vector2 Picture = new(272, 160), Card = Picture + new Vector2(2 * Pad, Title + Pad);
    const int MaxRows = 2, PeekMs = 350;
    const nint PeekTimer = 2;

    static PreviewPopup? shown;
    readonly AppItem item;
    readonly Anchor at;
    readonly List<nint> windows;
    readonly List<DwmThumbnail> thumbs = [];
    readonly ShapeVisual hover;
    readonly int columns;
    int selected = -1;

    /// <param name="pinned">true - открыли кликом: берёт фокус и ждёт выбора. false - живёт, пока мышь рядом.</param>
    /// <returns>false - Windows не отдаёт живые картинки.</returns>
    public static bool Open(AppItem item, Anchor at, bool pinned)
    {
        if (Gfx.Device == 0) return false;
        if (shown != null && shown.item == item && !pinned) return true;
        if (shown != null && shown.item == item && shown.Hovering) { shown.TakeFocus(); return true; }
        CloseCurrent();
        // Порядок окон не должен прыгать от раза к разу, поэтому не по высоте.
        var fit = Math.Max(1, (int)((at.Screen.Bounds.Width / at.Screen.Scale - 2 * Inset - 2 * Metrics.Gap) / Card.X));
        var windows = item.Entry.Windows.OrderBy(h => h).Take(fit * MaxRows).ToList();
        if (windows.Count == 0) return true;
        var columns = Math.Min(fit, windows.Count);
        var rows = (windows.Count + columns - 1) / columns;
        shown = new(item, at, windows, columns, new(columns * Card.X + 2 * Inset, rows * Card.Y + 2 * Inset));
        shown.Open(pinned);
        return true;
    }

    /// <summary>Окна программы изменились: показать новые или закрыться.</summary>
    public static void Refresh()
    {
        if (shown is not { } p) return;
        var now = p.item.Entry.Windows;
        if (now.Count >= p.windows.Count && p.windows.TrueForAll(now.Contains)) return;
        var (item, at, pinned) = (p.item, p.at, !p.Hovering);
        CloseCurrent();
        if (now.Count > 0) Open(item, at, pinned);
    }

    PreviewPopup(AppItem item, Anchor at, List<nint> windows, int columns, Vector2 size) : base(size, at, "Бар: окна")
    {
        (this.item, this.at, this.windows, this.columns) = (item, at, windows, columns);
        var content = Panel.Content.Children;
        hover = Mark(Card, Metrics.Radius - Inset + 2);
        content.InsertAtTop(hover);

        for (var i = 0; i < windows.Count; i++)
        {
            var corner = CornerOf(i);
            var title = new TextVisual(13, FontWeight.Normal, Look.Text, Scale);
            title.Set(Win32.TitleOf(windows[i]), Card.X - Pad - Cross - 8);
            title.Place(corner.X + Pad + 2, corner.Y + (Title - title.Size.Y) / 2);
            content.InsertAtTop(title.Root);
            var cross = new TextVisual(10, FontWeight.Normal, Look.Text, Scale, icon: true);
            cross.Set("\uE711");
            cross.Place(corner.X + Card.X - Cross + (Cross - cross.Size.X) / 2 - 2, corner.Y + (Title - cross.Size.Y) / 2);
            content.InsertAtTop(cross.Root);
            if (WindowPicture.Create(Hwnd, windows[i], Picture, Scale) is var (picture, thumb))
            {
                thumbs.Add(thumb);
                picture.Offset = new(corner + new Vector2(Pad, Title), 0);
                content.InsertAtTop(picture);
            }
        }
    }

    Vector2 CornerOf(int i) => new(Inset + i % columns * Card.X, Inset + i / columns * Card.Y);

    int At(Vector2 p)
    {
        var (x, y) = ((int)MathF.Floor((p.X - Inset) / Card.X), (int)MathF.Floor((p.Y - Inset) / Card.Y));
        var i = y * columns + x;
        return x < 0 || y < 0 || x >= columns || i >= windows.Count ? -1 : i;
    }

    void Select(int i)
    {
        if (i == selected) return;
        if (i >= 0) hover.Offset = new(CornerOf(i), 0);
        Motion.Fade(hover, i >= 0 ? 1 : 0, 80);
        selected = i;
        Win32.KillTimer(Hwnd, PeekTimer);
        if (i < 0) Peek.Hide();
        else if (Peek.Window != 0) Peek.Show(windows[i], Hwnd); // уже подглядываем - без задержки
        else Win32.SetTimer(Hwnd, PeekTimer, PeekMs, 0);
    }

    protected override nint? OnMessage(uint msg, nint w, nint l)
    {
        switch (msg)
        {
            case 0x113 when w == PeekTimer:
                Win32.KillTimer(Hwnd, PeekTimer);
                if (selected >= 0) Peek.Show(windows[selected], Hwnd);
                return 0;
            case 0x200: Win32.TrackLeave(Hwnd); break;
            case 0x2A3: Select(-1); return 0; // мышь ушла
        }
        return base.OnMessage(msg, w, l);
    }

    void Choose(int i)
    {
        if (i < 0) return;
        AppActions.Activate(windows[i]); // до закрытия: пока фокус у нас, Windows это разрешает
        Close(false); // свёрнутое окно выходит вперёд не сразу, старому фокус не возвращаем
    }

    protected override void Hover(Vector2 p) => Select(At(p));

    protected override void Click(Vector2 p)
    {
        var i = At(p);
        if (i < 0) return;
        var inCard = p - CornerOf(i);
        if (inCard.Y < Title && inCard.X >= Card.X - Cross) AppActions.Close(windows[i]);
        else Choose(i);
    }

    protected override void Key(nint key)
    {
        var step = key switch { 0x25 => -1, 0x27 => 1, 0x26 => -columns, 0x28 => columns, _ => 0 };
        if (key == 0x0D) Choose(selected);
        else if (step != 0) Select(selected < 0 ? 0 : Math.Clamp(selected + step, 0, windows.Count - 1));
    }

    public override void Dispose()
    {
        if (shown == this) { shown = null; Peek.Hide(); }
        base.Dispose();
    }

    protected override void Gone() => thumbs.ForEach(t => t.Dispose());
}
