using System.Numerics;

namespace WindowsBar.Wallpaper;

/// <summary>Пять цветов обложки от тёмного к яркому. Новая песня - цвета плавно перетекают в новые. Считаем в Oklab: там полпути между двумя цветами не сереет.</summary>
sealed class Palette
{
    public const int Count = 5;
    const float Seconds = 2.2f;
    // Шейдеры ждут лесенку яркости: на ней держатся и глубина, и белый текст на плашке.
    static readonly float[] Steps = [0.19f, 0.41f, 0.62f, 0.78f, 0.93f], Night = [0.11f, 0.28f, 0.50f, 0.63f, 0.80f], Day = [0.24f, 0.50f, 0.73f, 0.87f, 0.96f], Rich = [0.40f, 0.78f, 1, 0.84f, 0.42f];

    readonly Vector3[] now = Calm();
    Vector3[] from = Calm(), to = Calm();
    float part = 1;

    public bool Moving => part < 1;

    public void Flow(Vector3[] next)
    {
        if (next.AsSpan().SequenceEqual(to)) return;
        (from, to, part) = ((Vector3[])now.Clone(), next, 0);
    }

    public void Step(float dt)
    {
        if (!Moving) return;
        part = MathF.Min(1, part + dt / Seconds);
        var k = part * part * (3 - 2 * part);
        for (var i = 0; i < Count; i++) now[i] = Between(from[i], to[i], k);
    }

    // Оттенок ведём по кругу: от синего к красному через фиолетовый. По прямой посередине был бы серый.
    static Vector3 Between(Vector3 a, Vector3 b, float k)
    {
        var (ca, cb) = (Chroma(a), Chroma(b));
        if (ca < 0.02f || cb < 0.02f) return Vector3.Lerp(a, b, k); // у серого оттенка нет
        var hue = MathF.Atan2(a.Z, a.Y);
        hue += MathF.IEEERemainder(MathF.Atan2(b.Z, b.Y) - hue, MathF.Tau) * k;
        var c = Polar(ca + (cb - ca) * k, hue);
        return new(a.X + (b.X - a.X) * k, c.X, c.Y);
    }

    public Vector3 this[int i] => Vector3.Clamp(ToRgb(now[i]), Vector3.Zero, Vector3.One);

    /// <summary>К каким цветам идём.</summary>
    public Vector3[] Next => Rgb(to);

    /// <summary>Палитра внутри в Lab, а рисовать надо в RGB. Забыли перевести - всё выходит тёмно-красным.</summary>
    public static Vector3[] Rgb(Vector3[] lab) => Array.ConvertAll(lab, c => Vector3.Clamp(ToRgb(c), Vector3.Zero, Vector3.One));

    /// <summary>Музыки нет: спокойный синий.</summary>
    public static Vector3[] Calm() => Ladder(i => Polar(0.13f, 4.45f - 0.12f * i));

    /// <summary>«Волны» без музыки красные с чёрным.</summary>
    public static Vector3[] Red() => [new(0.10f, 0, 0), new(0.42f, 0.17f, 0.05f), new(0.63f, 0.24f, 0.09f), new(0.66f, 0.225f, 0.115f), new(0.72f, 0.18f, 0.11f)];

    /// <summary>У песни нет обложки: у каждой свой оттенок, всегда один и тот же.</summary>
    public static Vector3[] Of(string song)
    {
        var seed = 17; // string.GetHashCode каждый запуск разный
        foreach (var ch in song) seed = unchecked(seed * 31 + ch);
        var hue = (seed & 0xFFFF) / 65536f * MathF.Tau;
        return Ladder(i => Polar(0.17f, Shade(hue, i)));
    }

    /// <param name="cover">BGRA, квадрат n на n.</param>
    public static Vector3[] Of(byte[] cover, int n)
    {
        var step = Math.Max(1, n / 64);
        var spots = new List<Vector3>();
        for (var y = step / 2; y < n; y += step)
            for (var x = step / 2; x < n; x += step)
            {
                var i = (y * n + x) * 4;
                spots.Add(FromRgb(new Vector3(cover[i + 2], cover[i + 1], cover[i]) / 255));
            }
        // Тёмная обложка - тёмный фон, иначе чёрное с красным разгорается до розового. Светлая - светлый, иначе жёлтое буреет.
        var mean = spots.Average(s => s.X);
        var dark = Math.Clamp((0.52f - mean) / 0.22f, 0, 1) - Math.Clamp((mean - 0.62f) / 0.2f, 0, 1);
        var bright = spots.Select(Chroma).Order().ElementAt(spots.Count * 97 / 100);
        var rich = spots.Where(s => Chroma(s) > MathF.Max(0.03f, bright * 0.3f)).ToList();
        if (bright < 0.035f || rich.Count < spots.Count / 50) return Ladder(_ => Vector2.Zero, dark); // чёрно-белая остаётся серой

        // Круг оттенков: сколько краски какого цвета. Берём до трёх главных и не смешиваем: голубое с розовым в среднем даёт болото.
        const int parts = 36;
        var wheel = new float[parts];
        foreach (var s in rich) wheel[Part(s)] += Chroma(s);
        var soft = Enumerable.Range(0, parts).Select(k => Near(k, 0) + 0.7f * (Near(k, -1) + Near(k, 1)) + 0.3f * (Near(k, -2) + Near(k, 2))).ToArray();
        float Near(int k, int by) => wheel[(k + by + parts) % parts];
        var main = new List<int>();
        foreach (var k in Enumerable.Range(0, parts).OrderByDescending(k => soft[k]))
            if (main.Count < 3 && soft[k] > soft.Max() * 0.22f && main.TrueForAll(m => Math.Abs((k - m + parts * 3 / 2) % parts - parts / 2) >= 5)) main.Add(k);
        var tones = main.ConvertAll(k =>
        {
            var near = rich.Where(s => Math.Abs((Part(s) - k + parts * 3 / 2) % parts - parts / 2) <= 1).ToList();
            var sum = near.Aggregate(Vector3.Zero, (a, s) => a + s * Chroma(s));
            var strong = near.Select(Chroma).Order().ElementAt(near.Count * 92 / 100);
            var own = near.Where(s => Chroma(s) >= strong * 0.8f).Average(s => s.X); // насколько светлая сама краска, без теней и полутонов
            return (Hue: MathF.Atan2(sum.Z, sum.Y), Light: near.Average(s => s.X), Own: own, Strong: strong);
        });
        // Главный цвет - в середине, его на экране больше всего. Второй и третий уходят в тени и в свет.
        var (centre, shade, light) = (tones[0], tones[0], tones[0]);
        if (tones.Count == 2) { if (tones[1].Light < centre.Light) shade = tones[1]; else light = tones[1]; }
        if (tones.Count == 3) (shade, light) = tones[1].Light < tones[2].Light ? (tones[1], tones[2]) : (tones[2], tones[1]);
        if (dark < 0) dark *= 1 - 0.9f * MathF.Max(0, MathF.Cos(centre.Hue - 0.4f)); // светлый красный - розовый, красное не светлим
        // Белое, серое и чёрное - тоже цвета обложки. Много белого - блики белые, много чёрного - тени чёрные.
        var plain = spots.Where(s => Chroma(s) < 0.045f).ToList();
        var paper = plain.Where(s => s.X > 0.72f).ToList();
        var white = Share(paper.Count);
        var black = MathF.Max(white, Share(plain.Count(s => s.X < 0.3f)));
        var tint = paper.Count == 0 ? Vector2.Zero : new Vector2(paper.Average(s => s.Y), paper.Average(s => s.Z));
        float Share(int count) => Math.Clamp((count / (float)spots.Count - 0.15f) / 0.2f, 0, 1);
        // Краски чуть-чуть, а белого и чёрного рядом нет - фон сдержанный.
        var calm = 0.6f + 0.4f * MathF.Max(MathF.Max(white, black), MathF.Min(1, rich.Count / (spots.Count * 0.3f)));
        var steps = Ladder(k =>
        {
            var c = k < 2 ? shade : k == 2 ? centre : light;
            return Polar(Math.Clamp(c.Strong * 1.3f, 0.09f, 0.25f) * calm, Shade(c.Hue, k));
        }, dark, Math.Clamp(centre.Own, 0.42f, 0.74f));
        steps[0] = Vector3.Lerp(steps[0], new(0.12f, steps[0].Y * 0.2f, steps[0].Z * 0.2f), black);
        // Есть второй цвет посветлее - он остаётся, белым будет только самый верх.
        if (light == centre) steps[3] = Vector3.Lerp(steps[3], new(0.82f, tint.X, tint.Y), Share(paper.Count - spots.Count / 5));
        steps[4] = Vector3.Lerp(steps[4], new(0.95f, tint.X, tint.Y), white);
        return steps;

        static int Part(Vector3 lab) => (int)((MathF.Atan2(lab.Z, lab.Y) / MathF.Tau + 1) * parts) % parts;
    }

    /// <summary>Как в живописи: тень уходит к синему, свет к жёлтому. Без этого обложка одного цвета даёт плоский фон.</summary>
    static float Shade(float hue, int step)
    {
        const float yellow = 1.85f, blue = 4.75f, orange = 1.0f;
        // Тёмный жёлтый - это болото. Ведём его в золото и коричневый.
        var swamp = MathF.Max(0, 1 - MathF.Abs(MathF.IEEERemainder(hue - 1.8f, MathF.Tau)) / 0.6f);
        if (step <= 2 && swamp > 0) return hue + Math.Clamp(orange - hue, -1, 0) * swamp * (step == 2 ? 0.15f : 0.6f);
        if (step == 2) return hue;
        // Тёплые тени почти не трогаем: синева делает из красного малиновый. Светлый красный без желтизны - розовый.
        var most = step > 2 ? 0.05f + 0.06f * MathF.Max(0, MathF.Cos(hue - 0.5f)) : 0.13f - 0.10f * MathF.Max(0, MathF.Cos(hue - 0.7f));
        var away = MathF.IEEERemainder((step < 2 ? blue : yellow) - hue, MathF.Tau);
        return hue + Math.Clamp(away, -most, most) * Math.Abs(step - 2);
    }

    static float Chroma(Vector3 lab) => MathF.Sqrt(lab.Y * lab.Y + lab.Z * lab.Z);
    static Vector2 Polar(float chroma, float hue) => new(chroma * MathF.Cos(hue), chroma * MathF.Sin(hue));

    static Vector3[] Ladder(Func<int, Vector2> colour, float dark = 0 /* 1 - ночь, -1 - день */, float main = 0 /* яркость главного цвета, 0 - по лесенке */)
    {
        var steps = new Vector3[Count];
        for (var i = 0; i < Count; i++)
        {
            var c = colour(i) * Rich[i];
            var light = Steps[i] + ((dark > 0 ? Night : Day)[i] - Steps[i]) * MathF.Abs(dark);
            if (main > 0) light = i switch { 1 => MathF.Min(light, main - 0.15f), 2 => main, 3 => MathF.Max(light, main + 0.12f), _ => light };
            // Такого яркого цвета на экране нет - приглушаем, пока не влезет, а оттенок не трогаем.
            for (var k = 0; k < 40 && !Fits(ToRgb(new(light, c.X, c.Y))); k++) c *= 0.96f;
            steps[i] = new(light, c.X, c.Y);
        }
        return steps;
    }

    static bool Fits(Vector3 c) => MathF.Min(c.X, MathF.Min(c.Y, c.Z)) >= -0.001f && MathF.Max(c.X, MathF.Max(c.Y, c.Z)) <= 1.001f;

    static Vector3 FromRgb(Vector3 c)
    {
        static float Line(float v) => v <= 0.04045f ? v / 12.92f : MathF.Pow((v + 0.055f) / 1.055f, 2.4f);
        var (r, g, b) = (Line(c.X), Line(c.Y), Line(c.Z));
        var l = MathF.Cbrt(0.4122214708f * r + 0.5363325363f * g + 0.0514459929f * b);
        var m = MathF.Cbrt(0.2119034982f * r + 0.6806995451f * g + 0.1073969566f * b);
        var s = MathF.Cbrt(0.0883024619f * r + 0.2817188376f * g + 0.6299787005f * b);
        return new(0.2104542553f * l + 0.7936177850f * m - 0.0040720468f * s,
            1.9779984951f * l - 2.4285922050f * m + 0.4505937099f * s,
            0.0259040371f * l + 0.7827717662f * m - 0.8086757660f * s);
    }

    static Vector3 ToRgb(Vector3 c)
    {
        static float Cube(float v) => v * v * v;
        static float Curve(float v) => v <= 0.0031308f ? 12.92f * v : 1.055f * MathF.Pow(v, 1 / 2.4f) - 0.055f;
        var l = Cube(c.X + 0.3963377774f * c.Y + 0.2158037573f * c.Z);
        var m = Cube(c.X - 0.1055613458f * c.Y - 0.0638541728f * c.Z);
        var s = Cube(c.X - 0.0894841775f * c.Y - 1.2914855480f * c.Z);
        return new(Curve(4.0767416621f * l - 3.3077115913f * m + 0.2309699292f * s),
            Curve(-1.2684380046f * l + 2.6097574011f * m - 0.3413193965f * s),
            Curve(-0.0041960863f * l - 0.7034186147f * m + 1.7076147010f * s));
    }
}
