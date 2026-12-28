using System.Numerics;

namespace WindowsBar.Wallpaper;

/// <summary>Обложка нужного размера со скруглёнными углами. Скругляем в самих пикселях: обрезка слоя край не сглаживает.</summary>
static class CoverArt
{
    /// <param name="source">BGRA, квадрат n на n.</param>
    public static byte[] Fit(byte[] source, int n, int size, float radius)
    {
        var p = new byte[size * size * 4];
        for (var y = 0; y < size; y++)
            for (var x = 0; x < size; x++)
            {
                // Среднее по всем точкам, что попали в эту: простое сжатие вчетверо рябит.
                int x0 = x * n / size, x1 = Math.Max(x0 + 1, (x + 1) * n / size), y0 = y * n / size, y1 = Math.Max(y0 + 1, (y + 1) * n / size);
                var sum = Vector3.Zero;
                for (var v = y0; v < y1; v++)
                    for (var u = x0; u < x1; u++)
                    {
                        var i = (v * n + u) * 4;
                        sum += new Vector3(source[i], source[i + 1], source[i + 2]);
                    }
                Put(p, size, x, y, sum / ((x1 - x0) * (y1 - y0)), radius);
            }
        return p;
    }

    /// <summary>Своя обложка для песни: цвет и поворот рисунка у каждой свои, всегда одни и те же.</summary>
    public static byte[] Invent(string song, int size)
    {
        var hash = song.Aggregate(2166136261u, (h, ch) => unchecked((h ^ ch) * 16777619));
        var p = Invent(Array.ConvertAll(Palette.Rgb(Palette.Of($"{hash}")), c => new Vector3(MathF.Pow(c.X, 0.68f), MathF.Pow(c.Y, 0.68f), MathF.Pow(c.Z, 0.68f))), size, 0); // цвета фона темнее, чем нужно диску
        var turn = hash >> 13 & 3;
        if (turn == 0) return p;
        var to = new byte[p.Length];
        var from = System.Runtime.InteropServices.MemoryMarshal.Cast<byte, uint>(p.AsSpan());
        var into = System.Runtime.InteropServices.MemoryMarshal.Cast<byte, uint>(to.AsSpan());
        for (var y = 0; y < size; y++)
            for (var x = 0; x < size; x++)
                into[y * size + x] = from[turn switch { 1 => (size - 1 - x) * size + y, 2 => (size - 1 - y) * size + size - 1 - x, _ => x * size + size - 1 - y }];
        return to;
    }

    /// <summary>Обложки нет: круги один на другом, цвета как у фона.</summary>
    public static byte[] Invent(Vector3[] colours, int size, float radius)
    {
        (float X, float Y, float R, int From, int To)[] discs = [(0.60f, 0.66f, 0.66f, 2, 0), (0.66f, 0.74f, 0.50f, 3, 1), (0.71f, 0.81f, 0.345f, 4, 2), (0.75f, 0.87f, 0.20f, 4, 3)];
        var p = new byte[size * size * 4];
        for (var y = 0; y < size; y++)
            for (var x = 0; x < size; x++)
            {
                var at = new Vector2(x + 0.5f, y + 0.5f) / size;
                var c = Vector3.Lerp(colours[1], colours[0], (at.X + at.Y) / 2);
                foreach (var d in discs)
                {
                    var away = Vector2.Distance(at, new(d.X, d.Y)) - d.R;
                    c *= 1 - 0.3f * MathF.Exp(-MathF.Max(0, away) / 0.05f); // тень на том, что ниже
                    var t = Math.Clamp((at.Y - d.Y + 0.75f * d.R) / (1.55f * d.R), 0, 1);
                    c = Vector3.Lerp(c, Vector3.Lerp(colours[d.From], colours[d.To], t), Math.Clamp(0.5f - away * size, 0, 1));
                }
                Put(p, size, x, y, new Vector3(c.Z, c.Y, c.X) * 255, radius);
            }
        return p;
    }

    static void Put(byte[] p, int size, int x, int y, Vector3 bgr, float radius)
    {
        var half = new Vector2(size / 2f);
        var q = Vector2.Max(Vector2.Abs(new Vector2(x + 0.5f, y + 0.5f) - half) - half + new Vector2(radius), Vector2.Zero);
        var inside = Math.Clamp(radius - q.Length() + 0.5f, 0, 1);
        var i = (y * size + x) * 4;
        bgr = Vector3.Clamp(bgr, Vector3.Zero, new(255)) * inside;
        (p[i], p[i + 1], p[i + 2], p[i + 3]) = ((byte)(bgr.X + 0.5f), (byte)(bgr.Y + 0.5f), (byte)(bgr.Z + 0.5f), (byte)(255 * inside + 0.5f));
    }
}
