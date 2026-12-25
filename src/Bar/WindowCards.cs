using System.Numerics;
using Vortice.DirectWrite;
using Windows.UI.Composition;
using WindowsBar.Apps;
using WindowsBar.Graphics;
using WindowsBar.Native;

namespace WindowsBar.Bar;

/// <summary>Сетка живых картинок окон с заголовками: общая для Alt+Tab и Win+Tab.</summary>
sealed class WindowCards(List<nint> windows, int columns, Vector2 picture, bool crosses) : IDisposable
{
    public const float Inset = 16, Cross = 28;
    const float Pad = 10, Title = 34, Icon = 20;
    readonly List<DwmThumbnail> thumbs = [];
    ShapeVisual? mark;

    public static Vector2 CardFor(Vector2 picture) => picture + new Vector2(2 * Pad, Title + Pad);
    public static Vector2 SizeOf(int count, int columns, Vector2 picture) =>
        new Vector2(columns, (count + columns - 1) / columns) * CardFor(picture) + new Vector2(2 * Inset);

    readonly Vector2 card = CardFor(picture);

    // Неполный последний ряд стоит по середине.
    public Vector2 CornerOf(int i)
    {
        var row = i / columns;
        var inRow = Math.Min(columns, windows.Count - row * columns);
        return new(Inset + (columns - inRow) * card.X / 2 + i % columns * card.X, Inset + row * card.Y);
    }

    public int At(Vector2 p)
    {
        for (var i = 0; i < windows.Count; i++)
        {
            var c = p - CornerOf(i);
            if (c.X >= 0 && c.Y >= 0 && c.X < card.X && c.Y < card.Y) return i;
        }
        return -1;
    }

    public bool OnCross(Vector2 p, int i)
    {
        var c = p - CornerOf(i);
        return crosses && c.Y < Title && c.X >= card.X - Cross - 4;
    }

    public void Select(int i)
    {
        if (mark != null) Motion.Offset(mark, new(CornerOf(i), 0));
    }

    /// <summary>Куда идти по стрелкам, Tab и обратно.</summary>
    public int Step(int from, KeyCommand to)
    {
        var n = windows.Count;
        return to switch
        {
            KeyCommand.Next or KeyCommand.Right => (from + 1) % n,
            KeyCommand.Back or KeyCommand.Left => (from - 1 + n) % n,
            KeyCommand.Up when from >= columns => from - columns,
            KeyCommand.Down when from / columns < (n - 1) / columns => Math.Min(from + columns, n - 1),
            _ => from,
        };
    }

    public void Build(VisualCollection content, nint host, AppList apps, int selected, float scale)
    {
        var look = Theme.Current;
        mark = Island.Fill(card, 18, Gfx.Compositor.CreateColorBrush(look.Text));
        mark.Opacity = 0.2f;
        mark.Offset = new(CornerOf(selected), 0);
        content.InsertAtTop(mark);
        for (var i = 0; i < windows.Count; i++)
        {
            var corner = CornerOf(i);
            var left = corner.X + Pad;
            if (apps.Of(windows[i]) is { } app)
            {
                var icon = Gfx.Compositor.CreateSpriteVisual();
                icon.Size = new(Icon);
                icon.Brush = Icons.Get(app.Pin, look, scale);
                icon.Offset = new(left, corner.Y + (Title - Icon) / 2, 0);
                content.InsertAtTop(icon);
                left += Icon + 8;
            }
            var title = new TextVisual(13, FontWeight.Normal, look.Text, scale);
            title.Set(Win32.TitleOf(windows[i]), corner.X + card.X - Pad - left - (crosses ? Cross : 0));
            title.Place(left, corner.Y + (Title - title.Size.Y) / 2);
            content.InsertAtTop(title.Root);
            if (crosses)
            {
                var cross = new TextVisual(10, FontWeight.Normal, look.Text, scale, icon: true);
                cross.Set("\uE711");
                cross.Place(corner.X + card.X - Pad - cross.Size.X - 2, corner.Y + (Title - cross.Size.Y) / 2);
                content.InsertAtTop(cross.Root);
            }
            if (Gfx.Device == 0 || WindowPicture.Create(host, windows[i], picture, scale) is not var (image, thumb)) continue;
            thumbs.Add(thumb);
            image.Offset = new(corner + new Vector2(Pad, Title), 0);
            content.InsertAtTop(image);
        }
    }

    public void Dispose() => thumbs.ForEach(t => t.Dispose());
}
