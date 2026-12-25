using System.Numerics;
using System.Runtime.InteropServices;
using Vortice.DCommon;
using Vortice.DXGI;
using Vortice.Mathematics;
using Windows.UI.Composition;

namespace WindowsBar.Graphics;

/// <summary>Готовые картинки по форме островка: тень и блик. Считаются один раз, середина тянется в обе стороны.</summary>
static class Baked
{
    static readonly Vector2 Light = Vector2.Normalize(new(-0.55f, -0.83f)); // свет сверху слева

    // Дальше от угла картинка вдоль края не меняется, её можно тянуть.
    // Два угла должны влезать в самый узкий островок (44 при радиусе 18), иначе тень съезжает вбок.
    static float Corner(float radius) => radius + 3;
    static readonly Dictionary<(string, float, float, float, float), CompositionBrush> Cache = [];

    /// <summary>Тень только снаружи формы, под прозрачным стеклом темнее не становится.</summary>
    public static CompositionBrush Shadow(float height, float radius, float room, float scale, float strength)
    {
        var corner = Corner(radius);
        var size = new Vector2(2 * corner + 1, MathF.Min(height, 2 * corner + 1)); // ниже двух углов не потянуть
        return Stretchy(("shadow", size.Y, radius, scale, strength), size + new Vector2(2 * room), corner + room, scale, p =>
        {
            var c = p - size / 2 - new Vector2(room);
            var soft = 1 - Smooth(-16, 26, Distance(c - new Vector2(0, 7), size, radius));
            var outside = Math.Clamp(Distance(c, size, radius) * scale + 0.5f, 0, 1);
            var contact = 0.12f * MathF.Exp(-MathF.Max(0, Distance(c, size, radius)) / 1.6f); // край виден и на белом
            return (0, MathF.Min(1, strength * soft * soft + contact) * outside);
        });
    }

    /// <summary>Кромка: ярко на свету, слабее с обратной стороны, внутрь уходит мягкое свечение.</summary>
    public static CompositionBrush Rim(float height, float radius, float scale)
    {
        var corner = Corner(radius);
        var size = new Vector2(2 * corner + 1, MathF.Min(height, 2 * corner + 1)); // ниже двух углов не потянуть
        return Stretchy(("rim", size.Y, radius, scale, 0), size, corner, scale, p =>
        {
            var c = p - size / 2;
            var d = Distance(c, size, radius);
            var facing = Vector2.Dot(Normal(c, size, radius), Light);
            var power = 0.22f + 0.73f * MathF.Pow(MathF.Max(0, facing), 1.6f) + 0.38f * MathF.Pow(MathF.Max(0, -facing), 2);
            var line = Math.Clamp(1.3f - MathF.Abs(d + 0.8f) * 1.15f, 0, 1);
            var glow = d < 0 ? 0.3f * MathF.Exp(d / 3.2f) : 0;
            var inside = Math.Clamp(0.5f - d * scale, 0, 1);
            return (1, power * MathF.Max(line, glow) * inside);
        });
    }

    static CompositionBrush Stretchy((string, float, float, float, float) key, Vector2 size, float inset, float scale,
        Func<Vector2, (float, float)> pixel)
    {
        if (Cache.TryGetValue(key, out var ready)) return ready;
        var grid = Gfx.Compositor.CreateNineGridBrush();
        var image = Image(size, scale, pixel);
        image.Stretch = CompositionStretch.Fill; // по умолчанию Uniform, и края не тянутся
        grid.Source = image;
        var upright = size.Y > 2 * inset ? inset * scale : 0;
        grid.SetInsets(inset * scale, upright, inset * scale, upright);
        grid.SetInsetScales(1 / scale);
        return Cache[key] = grid;
    }

    static float Smooth(float a, float b, float x)
    {
        var t = Math.Clamp((x - a) / (b - a), 0, 1);
        return t * t * (3 - 2 * t);
    }

    static float Distance(Vector2 p, Vector2 size, float r)
    {
        var q = Vector2.Abs(p) - size / 2 + new Vector2(r);
        return Vector2.Max(q, Vector2.Zero).Length() - r + MathF.Min(MathF.Max(q.X, q.Y), 0);
    }

    static Vector2 Normal(Vector2 p, Vector2 size, float r)
    {
        const float e = 0.5f;
        var n = new Vector2(
            Distance(p + new Vector2(e, 0), size, r) - Distance(p - new Vector2(e, 0), size, r),
            Distance(p + new Vector2(0, e), size, r) - Distance(p - new Vector2(0, e), size, r));
        return n.LengthSquared() > 0 ? Vector2.Normalize(n) : n;
    }

    static CompositionSurfaceBrush Image(Vector2 size, float scale, Func<Vector2, (float White, float Alpha)> pixel)
    {
        int w = (int)MathF.Ceiling(size.X * scale), h = (int)MathF.Ceiling(size.Y * scale);
        var data = new byte[w * h * 4];
        for (int y = 0, i = 0; y < h; y++)
            for (var x = 0; x < w; x++, i += 4)
            {
                var (white, a) = pixel(new Vector2(x + 0.5f, y + 0.5f) / scale);
                data[i] = data[i + 1] = data[i + 2] = (byte)(255 * white * a + 0.5f);
                data[i + 3] = (byte)(255 * a + 0.5f);
            }
        var surface = Gfx.CreateSurface(w, h);
        var pin = GCHandle.Alloc(data, GCHandleType.Pinned);
        try
        {
            Gfx.Draw(surface, 1, dc =>
            {
                var format = new Vortice.DCommon.PixelFormat(Format.B8G8R8A8_UNorm, Vortice.DCommon.AlphaMode.Premultiplied);
                using var bitmap = dc.CreateBitmap(new SizeI(w, h), pin.AddrOfPinnedObject(), (uint)(w * 4),
                    new Vortice.Direct2D1.BitmapProperties(format));
                dc.DrawBitmap(bitmap);
            });
        }
        finally { pin.Free(); }
        return Gfx.Compositor.CreateSurfaceBrush(surface);
    }
}
