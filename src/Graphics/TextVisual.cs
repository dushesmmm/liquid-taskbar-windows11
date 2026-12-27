using System.Numerics;
using Vortice.DirectWrite;
using Windows.UI.Composition;
using FontStyle = Vortice.DirectWrite.FontStyle;

namespace WindowsBar.Graphics;

/// <summary>Строка текста или значок из шрифта Segoe Fluent Icons. Перерисовывается, только если изменилась.</summary>
sealed class TextVisual(float size, FontWeight weight, Windows.UI.Color color, float scale, bool icon = false, string font = "Segoe UI Variable Text")
{
    const string TextFont = "Segoe UI Variable Text", IconFont = "Segoe Fluent Icons";
    CompositionDrawingSurface? surface;
    string shown = "";

    public SpriteVisual Root { get; } = Gfx.Compositor.CreateSpriteVisual();
    public Vector2 Size => Root.Size;
    /// <summary>Середина самих букв, а не строки: у строки сверху и снизу разный запас.</summary>
    public Vector2 Middle { get; private set; }

    /// <summary>От верха строки до линии, на которой стоят буквы.</summary>
    public float Baseline { get; private set; }

    /// <param name="lines">Больше одной - переносим по словам, лишнее кончается многоточием.</param>
    public void Set(string text, float maxWidth = 1000, int lines = 1)
    {
        if (text == shown) return;
        shown = text;
        using var format = Gfx.Write.CreateTextFormat(icon ? IconFont : font, null, weight,
            FontStyle.Normal, FontStretch.Normal, size, Lang.Culture.Name);
        format.WordWrapping = lines > 1 ? WordWrapping.Wrap : WordWrapping.NoWrap;
        using var layout = Gfx.Write.CreateTextLayout(text, format, maxWidth, lines > 1 ? lines * size * 1.4f : 100);
        using var dots = Gfx.Write.CreateEllipsisTrimmingSign(format);
        layout.SetTrimming(new Trimming { Granularity = TrimmingGranularity.Character }, dots);
        var m = layout.Metrics;
        int w = Math.Max(1, (int)MathF.Ceiling(Math.Min(m.Width, maxWidth) * scale) + 2), h = Math.Max(1, (int)MathF.Ceiling((lines > 1 ? Math.Min(m.Height, lines * size * 1.4f) : m.Height) * scale));
        var o = layout.OverhangMetrics; // насколько буквы вылезли за рамку, внутри неё - меньше нуля
        Middle = new((maxWidth + o.Right - o.Left) / 2, (100 + o.Bottom - o.Top) / 2);
        Baseline = layout.LineMetrics[0].Baseline;
        surface?.Dispose();
        surface = Gfx.CreateSurface(w, h);
        Gfx.Draw(surface, scale, dc =>
        {
            using var brush = dc.CreateSolidColorBrush(
                new Vortice.Mathematics.Color4(color.R / 255f, color.G / 255f, color.B / 255f, color.A / 255f));
            dc.DrawTextLayout(Vector2.Zero, layout, brush);
        });
        Root.Brush = Gfx.Compositor.CreateSurfaceBrush(surface);
        Root.Size = new Vector2(w, h) / scale;
    }

    /// <summary>Ширина обычной строки вместе с пробелами в конце.</summary>
    public static float Measure(string text, float size, bool icon = false)
    {
        if (text.Length == 0) return 0;
        using var format = Gfx.Write.CreateTextFormat(icon ? IconFont : TextFont, null, FontWeight.Normal, FontStyle.Normal, FontStretch.Normal, size, Lang.Culture.Name);
        format.WordWrapping = WordWrapping.NoWrap;
        using var layout = Gfx.Write.CreateTextLayout(text, format, 10_000, 100);
        return layout.Metrics.WidthIncludingTrailingWhitespace;
    }

    /// <summary>Поставить на целый пиксель, иначе буквы замылятся.</summary>
    public void Place(float x, float y) =>
        Root.Offset = new(MathF.Round(x * scale) / scale, MathF.Round(y * scale) / scale, 0);
}
