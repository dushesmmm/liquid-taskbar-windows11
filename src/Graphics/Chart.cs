using System.Numerics;
using Vortice.Direct2D1;
using Windows.UI.Composition;

namespace WindowsBar.Graphics;

/// <summary>Две плавные линии за последнюю минуту: яркая с заливкой и бледная.</summary>
sealed class Chart(Vector2 size, Windows.UI.Color color, float scale)
{
    public const float Pale = 0.45f;
    readonly CompositionDrawingSurface surface = Gfx.CreateSurface((int)MathF.Ceiling(size.X * scale), (int)MathF.Ceiling(size.Y * scale));
    public SpriteVisual Root { get; } = Gfx.Compositor.CreateSpriteVisual();

    public void Draw(ReadOnlySpan<float> bright, ReadOnlySpan<float> pale, float top)
    {
        var (a, b) = (Points(bright, top), Points(pale, top));
        Gfx.Draw(surface, scale, dc =>
        {
            using var fill = Ink(dc, 0.12f);
            using var weak = Ink(dc, Pale);
            using var strong = Ink(dc, 0.95f);
            using (var area = Path(dc, a, closed: true)) dc.FillGeometry(area, fill);
            using (var line = Path(dc, b, closed: false)) dc.DrawGeometry(line, weak, 1.6f);
            using (var line = Path(dc, a, closed: false)) dc.DrawGeometry(line, strong, 1.8f);
        });
        Root.Brush ??= Gfx.Compositor.CreateSurfaceBrush(surface);
        Root.Size = size;
    }

    ID2D1SolidColorBrush Ink(ID2D1DeviceContext dc, float alpha) =>
        dc.CreateSolidColorBrush(new Vortice.Mathematics.Color4(color.R / 255f, color.G / 255f, color.B / 255f, alpha));

    Vector2[] Points(ReadOnlySpan<float> values, float top)
    {
        var p = new Vector2[values.Length];
        for (var i = 0; i < p.Length; i++)
            p[i] = new(size.X * i / (p.Length - 1), size.Y - 2 - (size.Y - 4) * Math.Min(1, values[i] / top));
        return p;
    }

    ID2D1PathGeometry Path(ID2D1DeviceContext dc, Vector2[] p, bool closed)
    {
        using var factory = dc.Factory;
        var path = factory.CreatePathGeometry();
        using var sink = path.Open();
        sink.BeginFigure(closed ? new(0, size.Y) : p[0], closed ? FigureBegin.Filled : FigureBegin.Hollow);
        if (closed) sink.AddLine(p[0]);
        for (var i = 1; i < p.Length; i++)
        {
            var mid = (p[i - 1].X + p[i].X) / 2;
            sink.AddBezier(new BezierSegment { Point1 = new(mid, p[i - 1].Y), Point2 = new(mid, p[i].Y), Point3 = p[i] });
        }
        if (closed) sink.AddLine(size);
        sink.EndFigure(closed ? FigureEnd.Closed : FigureEnd.Open);
        sink.Close();
        return path;
    }
}
