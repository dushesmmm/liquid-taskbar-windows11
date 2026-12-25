using System.Numerics;
using Vortice.DirectWrite;
using Windows.UI.Composition;
using WindowsBar.Graphics;

namespace WindowsBar.Bar;

/// <summary>Стеклянная плитка панели. Включённая светлее.</summary>
abstract class QuickCell
{
    readonly Vector2 at, size;
    readonly ShapeVisual light;
    protected Theme Look { get; }
    protected float Scale { get; }

    public ContainerVisual Root { get; } = Gfx.Compositor.CreateContainerVisual();
    /// <summary>Содержимое перерисовываем целиком: меняется редко.</summary>
    protected ContainerVisual Face { get; } = Gfx.Compositor.CreateContainerVisual();

    protected QuickCell(Vector2 at, Vector2 size, Theme look, float scale)
    {
        (this.at, this.size, Look, Scale) = (at, size, look, scale);
        Root.Offset = new(at, 0);
        light = Shape(size, 16, look.Hover, 0);
        Root.Children.InsertAtTop(Shape(size, 16, look.Hover, 0.75f));
        Root.Children.InsertAtTop(Face);
        Root.Children.InsertAtTop(light);
    }

    protected static ShapeVisual Shape(Vector2 size, float radius, Windows.UI.Color color, float opacity)
    {
        var v = Island.Fill(size, radius, Gfx.Compositor.CreateColorBrush(color));
        v.Opacity = opacity;
        return v;
    }

    protected TextVisual Write(string s, float size, Windows.UI.Color color, bool icon = false, bool bold = false, float max = 1000)
    {
        var t = new TextVisual(size, bold ? FontWeight.SemiBold : FontWeight.Normal, color, Scale, icon);
        t.Set(s, max);
        Face.Children.InsertAtTop(t.Root);
        return t;
    }

    public bool Has(Vector2 p) => p.X >= at.X && p.X < at.X + size.X && p.Y >= at.Y && p.Y < at.Y + size.Y;
    public void Light(bool on) => light.Opacity = on ? 0.7f : 0;
    public bool OnRight(Vector2 p, float width) => p.X >= at.X + size.X - width;
}

/// <summary>Большая плитка: кружок со значком, название, состояние, стрелка.</summary>
sealed class QuickTile(Vector2 at, float width, Theme look, float scale) : QuickCell(at, new(width, Height), look, scale)
{
    public const float Height = 56, Arrow = 34;
    const float Circle = 34;
    readonly float width = width;

    public void Set(string glyph, string title, string note, bool on)
    {
        Face.Children.RemoveAll();
        var circle = Shape(new(Circle), Circle / 2, on ? Look.Text : Look.Hover, on ? 0.9f : 1);
        circle.Offset = new(11, (Height - Circle) / 2, 0);
        Face.Children.InsertAtTop(circle);
        foreach (var (layer, opacity) in new[] { (Sys.Network.Ghost(glyph), 0.3f), (glyph, 1f) })
        {
            if (layer == null) continue;
            var g = Write(layer, 17, on ? Look.Ink : Look.Text, icon: true);
            g.Root.Opacity = opacity;
            g.Place(11 + (Circle - g.Size.X) / 2, (Height - g.Size.Y) / 2);
        }
        var room = width - 54 - 26;
        var t = Write(title, 13, Look.Text, bold: true, max: room);
        var n = Write(note, 11, Look.Text, max: room);
        n.Root.Opacity = 0.7f;
        var top = (Height - t.Size.Y - n.Size.Y) / 2;
        t.Place(54, top);
        n.Place(54, top + t.Size.Y);
        var more = Write("\uE76C", 10, Look.Text, icon: true);
        more.Place(width - 20, (Height - more.Size.Y) / 2);
    }
}

/// <summary>Маленькая кнопка: значок и подпись под ним. Включённая белая целиком.</summary>
sealed class QuickButton(Vector2 at, float width, Theme look, float scale) : QuickCell(at, new(width, Height), look, scale)
{
    public const float Height = 58;
    readonly float width = width;

    public void Set(string glyph, string title, bool on = false)
    {
        Face.Children.RemoveAll();
        if (on) Face.Children.InsertAtTop(Shape(new(width, Height), 16, Look.Text, 0.88f));
        var color = on ? Look.Ink : Look.Text;
        var g = Write(glyph, 18, color, icon: true);
        var t = Write(title, 11, color, max: width - 6);
        g.Place((width - g.Size.X) / 2, 11);
        t.Place((width - t.Size.X) / 2, 35);
    }
}
