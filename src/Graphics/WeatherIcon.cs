using System.Numerics;
using Vortice.Direct2D1;
using Vortice.Mathematics;
using Windows.UI.Composition;
using WindowsBar.Sys;

namespace WindowsBar.Graphics;

/// <summary>Одноцветные значки погоды. В шрифте Windows их нет, поэтому рисуем сами на сетке 24x24.</summary>
static class WeatherIcon
{
    public static CompositionSurfaceBrush Create(Sky sky, bool day, float size, float scale, Windows.UI.Color color)
    {
        var px = (int)MathF.Ceiling(size * scale);
        var surface = Gfx.CreateSurface(px, px);
        Gfx.Draw(surface, px / 24f, dc =>
        {
            using var ink = dc.CreateSolidColorBrush(new Color4(color.R / 255f, color.G / 255f, color.B / 255f, 1));
            using var none = dc.CreateSolidColorBrush(new Color4(0, 0, 0, 0));
            switch (sky)
            {
                case Sky.Clear when day: Sun(dc, ink, new(12, 12), 4.6f, 1); break;
                case Sky.Clear: Moon(dc, ink, none, new(12, 12), 8); break;
                case Sky.Partly:
                    if (day) Sun(dc, ink, new(15.5f, 8.5f), 3.6f, 0.8f); else Moon(dc, ink, none, new(16, 8), 5.5f);
                    Cut(dc, () => Cloud(dc, none, new(10.5f, 15), 1.6f));
                    Cloud(dc, ink, new(10.5f, 15), 0);
                    break;
                case Sky.Cloudy: Cloud(dc, ink, new(12, 13), 0, 1.15f); break;
                case Sky.Fog:
                    Cloud(dc, ink, new(12, 9), 0);
                    Line(dc, ink, new(5, 17), new(19, 17));
                    Line(dc, ink, new(7.5f, 20.5f), new(16.5f, 20.5f));
                    break;
                case Sky.Rain:
                    Cloud(dc, ink, new(12, 9), 0);
                    foreach (var x in new[] { 8f, 12.5f, 17f }) Line(dc, ink, new(x, 16.5f), new(x - 1.5f, 20.5f));
                    break;
                case Sky.Snow:
                    Cloud(dc, ink, new(12, 9), 0);
                    foreach (var p in new Vector2[] { new(7.5f, 17), new(12, 18.8f), new(16.5f, 17), new(9.2f, 21), new(14.8f, 21) }) Dot(dc, ink, p, 1.15f);
                    break;
                case Sky.Storm:
                    Cloud(dc, ink, new(12, 9), 0);
                    Line(dc, ink, new(13, 15.5f), new(10.5f, 18.6f));
                    Line(dc, ink, new(10.5f, 18.6f), new(13.5f, 18.6f));
                    Line(dc, ink, new(13.5f, 18.6f), new(11, 22));
                    break;
            }
        });
        return Gfx.Compositor.CreateSurfaceBrush(surface);
    }

    static void Dot(ID2D1DeviceContext dc, ID2D1Brush b, Vector2 at, float r) => dc.FillEllipse(new Ellipse(at, r, r), b);

    static void Line(ID2D1DeviceContext dc, ID2D1Brush b, Vector2 from, Vector2 to)
    {
        dc.DrawLine(from, to, b, 1.7f);
        Dot(dc, b, from, 0.85f);
        Dot(dc, b, to, 0.85f);
    }

    static void Sun(ID2D1DeviceContext dc, ID2D1Brush b, Vector2 at, float r, float k)
    {
        Dot(dc, b, at, r);
        for (var i = 0; i < 8; i++)
        {
            var way = new Vector2(MathF.Cos(i * MathF.PI / 4), MathF.Sin(i * MathF.PI / 4));
            Line(dc, b, at + way * (r + 2.4f * k), at + way * (r + 4.4f * k));
        }
    }

    static void Moon(ID2D1DeviceContext dc, ID2D1Brush ink, ID2D1Brush none, Vector2 at, float r)
    {
        Dot(dc, ink, at, r);
        Cut(dc, () => Dot(dc, none, at + new Vector2(r * 0.45f, -r * 0.35f), r * 0.82f));
    }

    static void Cloud(ID2D1DeviceContext dc, ID2D1Brush b, Vector2 at, float grow, float k = 1)
    {
        Dot(dc, b, at + new Vector2(-4.6f, 1.4f) * k, 3.4f * k + grow);
        Dot(dc, b, at + new Vector2(-0.6f, -1.6f) * k, 4.9f * k + grow);
        Dot(dc, b, at + new Vector2(4.8f, 1) * k, 3.8f * k + grow);
        dc.FillRectangle(new Rect(at.X - 4.6f * k, at.Y - grow, 9.4f * k, 4.8f * k + 2 * grow), b);
    }

    // Стереть, а не закрасить: под значком стекло.
    static void Cut(ID2D1DeviceContext dc, Action draw)
    {
        dc.PrimitiveBlend = PrimitiveBlend.Copy;
        draw();
        dc.PrimitiveBlend = PrimitiveBlend.SourceOver;
    }
}
