using System.Numerics;
using Windows.UI;

namespace WindowsBar.Graphics;

/// <summary>Цветной значок в стеклянный: главный цвет становится прозрачной подложкой, остальное - рисунком.</summary>
static class GlassIcon
{
    const float Plate = 0.24f; // плотность подложки

    /// <param name="bgra">Пиксели с умноженной альфой, меняются на месте.</param>
    public static void Apply(byte[] bgra, int w, int h, Color ink)
    {
        var alpha = new float[w * h];
        var color = new Vector3[w * h];
        for (var i = 0; i < alpha.Length; i++)
        {
            var a = bgra[i * 4 + 3];
            alpha[i] = a / 255f;
            if (a > 0) color[i] = new Vector3(bgra[i * 4], bgra[i * 4 + 1], bgra[i * 4 + 2]) / a;
        }
        RoundCorners(alpha, w, h);
        var main = MainColor(color, alpha);
        var far = new List<float>();
        for (var i = 0; i < alpha.Length; i++)
            if (alpha[i] > 0.9f) far.Add(Vector3.Distance(color[i], main));
        if (far.Count == 0) return;
        far.Sort();
        var range = MathF.Max(0.3f, far[(int)(far.Count * 0.97f)]); // самый далёкий цвет - самый яркий рисунок
        // Значок из одного цвета: подложки нет, весь он и есть рисунок.
        var plate = far.Count(d => d > range * 0.4f) < far.Count * 0.03f ? 0.85f : Plate;

        var edge = Math.Max(1, w / 34);
        for (var y = 0; y < h; y++)
            for (var x = 0; x < w; x++)
            {
                var i = y * w + x;
                var drawing = Smooth(0.18f, 0.7f, Vector3.Distance(color[i], main) / range);
                var lit = MathF.Max(0, alpha[i] - At(x - edge, y - edge)) * 0.6f + MathF.Max(0, alpha[i] - At(x + edge, y + edge)) * 0.3f;
                var a = MathF.Min(alpha[i], alpha[i] * (plate + (1 - plate) * drawing) + lit);
                bgra[i * 4] = (byte)(ink.B * a);
                bgra[i * 4 + 1] = (byte)(ink.G * a);
                bgra[i * 4 + 2] = (byte)(ink.R * a);
                bgra[i * 4 + 3] = (byte)(255 * a);
            }

        float At(int x, int y) => x < 0 || y < 0 || x >= w || y >= h ? 0 : alpha[y * w + x];
    }

    // Квадратные значки скругляем под остальные.
    static void RoundCorners(float[] alpha, int w, int h)
    {
        if (alpha[0] < 0.9f || alpha[w - 1] < 0.9f || alpha[^1] < 0.9f) return;
        var r = w * 0.24f;
        for (var y = 0; y < h; y++)
            for (var x = 0; x < w; x++)
                alpha[y * w + x] *= Inside(x, y, w, h, r);
    }

    // Угол как у Apple: не дуга, а кривая, которая плавно переходит в прямую сторону. 1 - внутри, 0 - снаружи.
    static float Inside(int x, int y, int w, int h, float r)
    {
        const float power = 2.6f;
        r *= 1.28f; // кривая длиннее дуги, срез угла тот же
        var q = Vector2.Max(Vector2.Zero, Vector2.Abs(new Vector2(x + 0.5f - w / 2f, y + 0.5f - h / 2f)) - new Vector2(w / 2f - r, h / 2f - r));
        return Math.Clamp(r - MathF.Pow(MathF.Pow(q.X, power) + MathF.Pow(q.Y, power), 1 / power) + 0.5f, 0, 1);
    }

    /// <summary>Фотография: светлое остаётся, тёмное становится прозрачным.</summary>
    public static byte[] Photo(byte[] bgra, int w, int h, Color ink)
    {
        var light = new float[w * h];
        for (var i = 0; i < light.Length; i++)
            light[i] = (0.11f * bgra[i * 4] + 0.59f * bgra[i * 4 + 1] + 0.3f * bgra[i * 4 + 2]) / 255;
        var order = light.Order().ToArray();
        var (low, high) = (order[order.Length / 20], order[order.Length * 19 / 20]);
        var result = new byte[bgra.Length];
        for (var i = 0; i < light.Length; i++)
        {
            var a = 0.1f + 0.85f * Math.Clamp((light[i] - low) / MathF.Max(0.15f, high - low), 0, 1);
            (result[i * 4], result[i * 4 + 1], result[i * 4 + 2], result[i * 4 + 3]) =
                ((byte)(ink.B * a), (byte)(ink.G * a), (byte)(ink.R * a), (byte)(255 * a));
        }
        return result;
    }

    /// <summary>Chrome из четырёх цветов автоматика превращает в пятно, поэтому рисуем его сами.</summary>
    /// <param name="main">Обычный Chrome со сплошной серединой, другой профиль - с кольцом.</param>
    public static void Chrome(byte[] bgra, int w, int h, Color ink, bool main)
    {
        const float outer = 0.47f, ring = 0.235f, disc = 0.175f, cut = 0.017f;
        float[] tone = [0.62f, 0.42f, 0.28f];
        const int fine = 3; // сглаживание
        for (var y = 0; y < h; y++)
            for (var x = 0; x < w; x++)
            {
                var sum = 0f;
                for (var k = 0; k < fine * fine; k++)
                    sum += At(new Vector2((x + (k % fine + 0.5f) / fine) / w - 0.5f, (y + (k / fine + 0.5f) / fine) / h - 0.5f));
                var a = sum / (fine * fine);
                var i = (y * w + x) * 4;
                (bgra[i], bgra[i + 1], bgra[i + 2], bgra[i + 3]) = ((byte)(ink.B * a), (byte)(ink.G * a), (byte)(ink.R * a), (byte)(255 * a));
            }

        float At(Vector2 p)
        {
            var r = p.Length();
            if (r > outer) return 0;
            if (r < disc) return main || r > disc - 0.05f ? 1 : 0;
            if (r < ring) return 0;
            if (r > outer - 0.018f) return 0.85f; // кромка
            // Три лопасти, границы идут по касательной к середине.
            var angle = MathF.Atan2(p.Y, p.X) + MathF.Acos(ring / r) + MathF.PI / 2;
            var turn = angle / MathF.Tau * 3;
            turn -= MathF.Floor(turn / 3) * 3;
            var part = turn - MathF.Floor(turn);
            var gap = cut / r / MathF.Tau * 3;
            return part < gap || part > 1 - gap ? 0 : tone[(int)turn % 3];
        }
    }

    /// <summary>Картинка похожа на логотип Chrome: есть и красный, и жёлтый, и зелёный, и синий.</summary>
    public static bool LooksLikeChrome(byte[] bgra)
    {
        int red = 0, yellow = 0, green = 0, blue = 0, all = 0;
        for (var i = 0; i < bgra.Length; i += 4)
        {
            if (bgra[i + 3] < 200) continue;
            all++;
            var (b, g, r) = (bgra[i], bgra[i + 1], bgra[i + 2]);
            if (Math.Max(r, Math.Max(g, b)) - Math.Min(r, Math.Min(g, b)) < 70) continue;
            if (b > r && b > g) blue++;
            else if (g > r) green++;
            else if (g > 140) yellow++;
            else red++;
        }
        return Math.Min(Math.Min(red, yellow), Math.Min(green, blue)) > all * 0.05f;
    }

    // Самый частый цвет, похожие оттенки считаются вместе.
    static Vector3 MainColor(Vector3[] color, float[] alpha)
    {
        var groups = new Dictionary<(int, int, int), (Vector3 Sum, float Count)>();
        for (var i = 0; i < color.Length; i++)
        {
            if (alpha[i] < 0.5f) continue;
            var c = color[i];
            var key = ((int)(c.X * 4.99f), (int)(c.Y * 4.99f), (int)(c.Z * 4.99f));
            var g = groups.GetValueOrDefault(key);
            groups[key] = (g.Sum + c, g.Count + 1);
        }
        if (groups.Count == 0) return default;
        var best = groups.Values.MaxBy(g => g.Count);
        return best.Sum / best.Count;
    }

    static float Smooth(float from, float to, float x)
    {
        x = Math.Clamp((x - from) / (to - from), 0, 1);
        return x * x * (3 - 2 * x);
    }
}
