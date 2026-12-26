using System.Numerics;
using Vortice.DirectWrite;
using Windows.UI;
using Windows.UI.Composition;
using WindowsBar.Graphics;

namespace WindowsBar.Wallpaper;

/// <summary>То, что под названием песни. Место - полоса: левый край, середина по высоте, ширина.</summary>
abstract class TrackBlock
{
    public ContainerVisual Root { get; } = Gfx.Compositor.CreateContainerVisual();

    /// <param name="at">Секунда песни.</param>
    public abstract void Step(ReadOnlySpan<float> levels, float at, float length);

    protected static CompositionColorBrush White(float alpha) => Gfx.Compositor.CreateColorBrush(Color.FromArgb((byte)(255 * alpha), 255, 255, 255));

    protected static ShapeVisual Sheet(float w, float h)
    {
        var v = Gfx.Compositor.CreateShapeVisual();
        v.Size = new(w, h);
        return v;
    }

    protected static CompositionRoundedRectangleGeometry Pill(ShapeVisual on, CompositionBrush brush, float x, float y, float w, float h)
    {
        var g = Island.Rounded(new(w, h), MathF.Min(w, h) / 2);
        g.Offset = new(x, y);
        var s = Gfx.Compositor.CreateSpriteShape(g);
        s.FillBrush = brush;
        on.Shapes.Add(s);
        return g;
    }
}

/// <summary>Столбики под звук: низкие частоты в середине, высокие по краям.</summary>
sealed class BarsBlock : TrackBlock
{
    readonly CompositionRoundedRectangleGeometry[] bars;
    readonly float[] shown;
    readonly float wide, step, tall;

    public BarsBlock(float x, float y, float width, float tall, float wide = 5, float gap = 4)
    {
        (this.wide, this.tall, step) = (wide, tall, wide + gap);
        var n = Math.Min(48, (int)((width + gap) / step));
        var sheet = Sheet(n * step - gap, tall);
        sheet.Offset = new(x + (width - sheet.Size.X) / 2, y - tall / 2, 0);
        Root.Children.InsertAtTop(sheet);
        var brush = White(0.94f);
        bars = new CompositionRoundedRectangleGeometry[n];
        shown = new float[n];
        for (var i = 0; i < n; i++) bars[i] = Pill(sheet, brush, i * step, (tall - wide) / 2, wide, shown[i] = wide);
    }

    public override void Step(ReadOnlySpan<float> levels, float at, float length)
    {
        var (mid, last) = ((bars.Length - 1) / 2f, levels.Length - 1);
        for (var i = 0; i < bars.Length; i++)
        {
            var d = MathF.Abs(i - mid) / mid;
            var j = (int)MathF.Round(d * last);
            var v = levels[j] * 0.7f + levels[Math.Max(0, j - 1)] * 0.15f + levels[Math.Min(last, j + 1)] * 0.15f;
            var h = MathF.Round((wide + (tall - wide) * MathF.Min(1, MathF.Pow(v, 0.8f) * 1.35f) * (1 - 0.4f * d * d)) * 2) / 2;
            if (h == shown[i]) continue;
            shown[i] = h;
            bars[i].Size = new(wide, h);
            bars[i].Offset = new(i * step, (tall - h) / 2);
        }
    }
}

/// <summary>Сколько сыграно: полоска или дорожка с формой песни, по бокам минуты.</summary>
sealed class TimeBlock : TrackBlock
{
    const float Thin = 6;
    readonly TextVisual now, all;
    readonly CompositionRoundedRectangleGeometry? line;
    readonly InsetClip? cut;
    readonly float x, y, width, size, long_, unit;
    float shown = -1;

    /// <param name="tall">0 - полоска, иначе высота дорожки.</param>
    public TimeBlock(float x, float y, float width, float tall, float size, string song, float length, float unit)
    {
        (this.x, this.y, this.width, this.size, this.unit) = (x, y, width, size, unit);
        now = new(size, FontWeight.SemiBold, Color.FromArgb(228, 255, 255, 255), unit);
        all = new(size, FontWeight.SemiBold, Color.FromArgb(228, 255, 255, 255), unit);
        Root.Children.InsertAtTop(now.Root);
        Root.Children.InsertAtTop(all.Root);
        var slot = MathF.Round(Text(length).Length * size * 0.54f + size * 0.8f);
        long_ = width - 2 * slot;
        if (tall == 0)
        {
            var sheet = Sheet(long_, Thin);
            sheet.Offset = new(x + slot, y - Thin / 2, 0);
            Pill(sheet, White(0.32f), 0, 0, long_, Thin);
            line = Pill(sheet, White(1), 0, 0, Thin, Thin);
            Root.Children.InsertAtTop(sheet);
            return;
        }
        const float wide = 3, step = 5;
        var n = (int)((long_ + step - wide) / step);
        var form = Form(song, n);
        ShapeVisual Layer(float alpha)
        {
            var sheet = Sheet(n * step, tall);
            var brush = White(alpha);
            for (var i = 0; i < n; i++)
            {
                var h = MathF.Max(wide, MathF.Round(form[i] * tall / 2) * 2);
                Pill(sheet, brush, i * step, (tall - h) / 2, wide, h);
            }
            sheet.Offset = new(x + slot + (long_ - n * step + step - wide) / 2, y - tall / 2, 0);
            Root.Children.InsertAtTop(sheet);
            return sheet;
        }
        long_ = n * step;
        Layer(0.36f);
        Layer(1).Clip = cut = Gfx.Compositor.CreateInsetClip(0, 0, long_, 0);
    }

    public override void Step(ReadOnlySpan<float> levels, float at, float length)
    {
        now.Set(Text(at));
        all.Set(Text(length));
        Plate.Put(now, x, y - size * Plate.Cap / 2, size);
        Plate.Put(all, x + width - all.Size.X, y - size * Plate.Cap / 2, size);
        var done = MathF.Round(Math.Clamp(at / length, 0, 1) * long_ * unit) / unit; // меньше пикселя не двигаем
        if (done == shown) return;
        shown = done;
        if (line != null) line.Size = new(MathF.Max(Thin, done), Thin);
        if (cut != null) cut.RightInset = long_ - done;
    }

    static string Text(float seconds)
    {
        var t = TimeSpan.FromSeconds(Math.Max(0, seconds));
        return t.TotalHours >= 1 ? $"{(int)t.TotalHours}:{t:mm\\:ss}" : $"{(int)t.TotalMinutes}:{t:ss}";
    }

    // Настоящую форму песни Windows не отдаёт. Рисуем выдуманную, но у песни она всегда одна: куплеты тише припевов.
    static float[] Form(string song, int n)
    {
        var seed = 7;
        foreach (var ch in song) seed = unchecked(seed * 31 + ch);
        var random = new Random(seed & 0xFFFFFF);
        const int parts = 9;
        var loud = new float[parts];
        for (var i = 0; i < parts; i++) loud[i] = i == 0 ? 0.35f : i == parts - 1 ? 0.4f : (i % 3 == 2 ? 0.95f : 0.6f) + random.NextSingle() * 0.08f;
        var form = new float[n];
        for (var i = 0; i < n; i++)
        {
            var p = (float)i / n * parts;
            var a = (int)p;
            var f = MathF.Min(1, (p - a) * 4);
            form[i] = ((a > 0 ? loud[a - 1] : 0.15f) * (1 - f) + loud[a] * f) * (0.5f + 0.5f * random.NextSingle()) * MathF.Min(1, (n - i) / 5f);
        }
        var top = form.Max();
        return Array.ConvertAll(form, v => v / top);
    }
}
