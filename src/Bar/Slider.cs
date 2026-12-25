using System.Numerics;
using Vortice.DirectWrite;
using Windows.UI.Composition;
using WindowsBar.Graphics;

namespace WindowsBar.Bar;

/// <summary>Стеклянная дорожка с белой заливкой. Внутри заливки может лежать значок.</summary>
sealed class Slider
{
    readonly CompositionRoundedRectangleGeometry fillShape;
    readonly TextVisual icon;
    readonly Theme look;
    readonly float scale;
    (TextVisual Text, InsetClip Clip)? onFill, onTrack;
    readonly float width, height;
    readonly int min, max;
    readonly Action<int> changed;

    public int Value { get; private set; }
    public ContainerVisual Root { get; } = Gfx.Compositor.CreateContainerVisual();
    public Vector2 At { get; private set; }

    public Slider(Vector2 at, float width, float height, int min, int max, int value, Theme look, float scale, Action<int> changed, string glyph = "")
    {
        (this.look, this.scale) = (look, scale);
        (At, this.min, this.max, this.width, this.height, this.changed) = (at, min, max, width, height, changed);
        Root.Offset = new(at, 0);
        Root.Children.InsertAtTop(Bar(look.Hover, 1, out _));
        Root.Children.InsertAtTop(Bar(look.Text, 0.88f, out fillShape));
        icon = new(16, FontWeight.Normal, look.Ink, scale, icon: true);
        Root.Children.InsertAtTop(icon.Root);
        SetIcon(glyph);
        Show(value);
    }

    ShapeVisual Bar(Windows.UI.Color color, float opacity, out CompositionRoundedRectangleGeometry shape)
    {
        shape = Island.Rounded(new(width, height), height / 2);
        var v = Island.Fill(new(width, height), height / 2, Gfx.Compositor.CreateColorBrush(color), shape);
        v.Opacity = opacity;
        return v;
    }

    public void SetIcon(string glyph)
    {
        icon.Root.IsVisible = glyph.Length > 0;
        if (glyph.Length == 0) return;
        icon.Set(glyph);
        icon.Place((height - icon.Size.X) / 2, (height - icon.Size.Y) / 2);
    }

    /// <summary>Только нарисовать. На нуле остаётся кружок, за него видно, где ползунок.</summary>
    public void Show(int value)
    {
        Value = Math.Clamp(value, min, max);
        fillShape.Size = new(height + (width - height) * (Value - min) / (max - min), height);
        ClipNumber();
    }

    /// <summary>Число посередине полосы. На белой заливке оно тёмное, на пустой дорожке светлое, граница идёт прямо по цифрам.</summary>
    public void ShowNumber(string text, float opacity = 1)
    {
        onFill ??= Layer(look.Ink);
        onTrack ??= Layer(look.Text);
        foreach (var (t, _) in new[] { onFill.Value, onTrack.Value })
        {
            t.Set(text);
            t.Place((width - t.Size.X) / 2, (height - t.Size.Y) / 2);
            t.Root.Opacity = opacity;
        }
        ClipNumber();

        (TextVisual, InsetClip) Layer(Windows.UI.Color color)
        {
            var t = new TextVisual(15, FontWeight.SemiBold, color, scale);
            var box = Gfx.Compositor.CreateContainerVisual();
            var clip = Gfx.Compositor.CreateInsetClip();
            (box.Size, box.Clip) = (new(width, height), clip);
            box.Children.InsertAtTop(t.Root);
            Root.Children.InsertAtTop(box);
            return (t, clip);
        }
    }

    void ClipNumber()
    {
        if (onFill is not var (_, fill) || onTrack is not var (_, track)) return;
        fill.RightInset = width - fillShape.Size.X;
        track.LeftInset = fillShape.Size.X;
    }

    public void Set(int value)
    {
        var before = Value;
        Show(value);
        if (Value != before) changed(Value);
    }

    public bool Has(Vector2 p) => Root.IsVisible && p.X >= At.X - 8 && p.X < At.X + width + 8 && p.Y >= At.Y - 4 && p.Y < At.Y + height + 4;
    public void SetAt(float x) => Set(min + (int)MathF.Round((x - At.X - height / 2) / (width - height) * (max - min)));
}
