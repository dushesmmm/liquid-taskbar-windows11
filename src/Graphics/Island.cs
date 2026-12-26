using System.Numerics;
using Windows.UI;
using Windows.UI.Composition;

namespace WindowsBar.Graphics;

/// <summary>Стеклянный островок: линза, ровный оттенок, блик и тень. Размер можно менять на ходу.</summary>
sealed class Island
{
    // Шагов преломления. Каждый стоит видеокарте отдельного прохода, поэтому стоят они через равный сдвиг картинки, а не через равное расстояние:
    // у края чаще, к середине реже. Самая большая ступенька - LensPower / Rings, меньше трёх точек.
    // Семь слоёв вместо одиннадцати почти вдвое легче, ступеньки видны только вблизи. На пяти край уже рваный.
    static int Rings => Settings.Current.LightGlass ?? Gfx.Weak ? 6 : 10;
    const float LensDepth = 16;    // ширина гнутого края
    const float LensPower = 22;    // насколько край сдвигает картинку

    readonly record struct Layer(SpriteVisual Visual, CompositionRoundedRectangleGeometry Shape, CompositionSurfaceBrush? Lens, float Inset);

    readonly List<Layer> layers = [];
    readonly SpriteVisual rim, shadow;
    readonly Backdrop? backdrop;
    readonly CompositionColorBrush body;
    readonly float scale, radius;

    public ContainerVisual Root { get; }
    public ContainerVisual Content { get; }
    Vector2 place;
    /// <summary>Лежит отдельно, под всеми островками, чтобы не затемнять соседей.</summary>
    public Visual Shadow => shadow;

    /// <param name="backdrop">null - системное размытие вместо линзы.</param>
    /// <param name="bare">Ни стекла, ни кромки, ни тени: только содержимое.</param>
    public Island(float height, Color tint, Theme theme, float scale, Backdrop? backdrop, bool bare = false, float radius = Metrics.Radius)
    {
        var c = Gfx.Compositor;
        (this.scale, this.backdrop, this.radius) = (scale, backdrop, radius);
        Root = c.CreateContainerVisual();
        if (bare) { }
        else if (backdrop == null) Add(c.CreateHostBackdropBrush(), null, 0);
        else
            for (int i = 0, rings = Rings; i <= rings; i++)
            {
                // Вложенные фигуры: чем ближе к краю, тем сильнее картинка растянута от середины.
                var brush = c.CreateSurfaceBrush(backdrop.Surface);
                brush.Stretch = CompositionStretch.None;
                brush.HorizontalAlignmentRatio = brush.VerticalAlignmentRatio = 0;
                Add(brush, brush, LensDepth * (1 - MathF.Sqrt(1 - (float)i / rings)));
            }
        body = c.CreateColorBrush(tint);
        if (!bare) Add(body, null, 0);
        rim = c.CreateSpriteVisual();
        if (!bare) rim.Brush = Baked.Rim(height, radius, scale);
        Root.Children.InsertAtTop(rim);
        Content = c.CreateContainerVisual();
        Root.Children.InsertAtTop(Content);
        shadow = c.CreateSpriteVisual();
        if (!bare) shadow.Brush = Baked.Shadow(height, radius, Metrics.ShadowRoom, scale, theme.Shadow);
    }

    void Add(CompositionBrush brush, CompositionSurfaceBrush? lens, float inset)
    {
        var v = Gfx.Compositor.CreateSpriteVisual();
        v.Brush = brush;
        var shape = Rounded(Vector2.One, radius - inset);
        shape.Offset = new(inset);
        v.Clip = Gfx.Compositor.CreateGeometricClip(shape);
        layers.Add(new(v, shape, lens, inset));
        Root.Children.InsertAtTop(v);
    }

    public void Tint(Color tint) => body.Color = tint;

    public void SetRect(Vector2 at, Vector2 size)
    {
        place = at;
        Root.Offset = new(at, 0);
        Root.Size = Content.Size = rim.Size = size;
        shadow.Offset = new(at - new Vector2(Metrics.ShadowRoom), 0);
        shadow.Size = size + new Vector2(2 * Metrics.ShadowRoom);
        foreach (var l in layers)
        {
            l.Visual.Size = size;
            l.Shape.Size = size - new Vector2(2 * l.Inset);
            if (l.Lens == null) continue;
            var k = 1 - l.Inset / LensDepth;
            var half = size / 2;
            var zoom = Vector2.One / (Vector2.One - new Vector2(LensPower * k * k) / half);
            l.Lens.TransformMatrix = Matrix3x2.CreateScale(1 / scale)
                * Matrix3x2.CreateTranslation(backdrop!.Origin / scale - at - half)
                * Matrix3x2.CreateScale(zoom)
                * Matrix3x2.CreateTranslation(half);
        }
    }

    /// <summary>Просесть вниз на столько точек.</summary>
    public void Dip(float by)
    {
        Root.Offset = new(place + new Vector2(0, by), 0);
        shadow.Offset = new(place - new Vector2(Metrics.ShadowRoom) + new Vector2(0, by), 0);
    }

    /// <summary>Закрашенная фигура со сглаженным краем. Обрезка `Clip` край не сглаживает, круги выходят рваными.</summary>
    public static ShapeVisual Fill(Vector2 size, float radius, CompositionBrush brush, CompositionRoundedRectangleGeometry? shape = null)
    {
        var s = Gfx.Compositor.CreateSpriteShape(shape ?? Rounded(size, radius));
        s.FillBrush = brush;
        var v = Gfx.Compositor.CreateShapeVisual();
        v.Size = size;
        v.Shapes.Add(s);
        return v;
    }

    public static CompositionRoundedRectangleGeometry Rounded(Vector2 size, float radius)
    {
        var g = Gfx.Compositor.CreateRoundedRectangleGeometry();
        g.Size = size;
        g.CornerRadius = new(radius);
        return g;
    }
}
