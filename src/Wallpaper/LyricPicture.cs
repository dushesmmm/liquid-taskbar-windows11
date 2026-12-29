using System.Numerics;
using Vortice.Direct2D1;
using Vortice.Direct3D11;
using Vortice.DirectWrite;
using Vortice.DXGI;
using WindowsBar.Graphics;
using WindowsBar.Sys;

namespace WindowsBar.Wallpaper;

/// <summary>Одна строка песни картинкой. R - буквы, G - когда спета точка, B - размытые буквы, по ним стекло находит наклон, A - широкое размытие для тени и свечения.</summary>
sealed class LyricPicture : IDisposable
{
    /// <summary>Доля шкалы времени, которую занимает строка: остаток - запас, чтобы конец строки точно залился.</summary>
    public const float Span = 0.96f;
    static ID2D1Factory? factory;

    readonly ID3D11Texture2D texture;
    public ID3D11ShaderResourceView View { get; }
    public int Width { get; }
    public int Tall { get; }
    public int Pad { get; }
    /// <summary>Высота самих строк без полей.</summary>
    public float Height { get; }

    public LyricPicture(WallGpu gpu, LyricLine line, LyricPlace place, LyricFill fill)
    {
        var size = place.Size;
        var layout = Lay(line.Text, place, size);
        // Не хватает высоты или длинное слово шире места - строка мельчает, а не лезет за край и не рвёт слово.
        while ((layout.Metrics.Height > place.Tall || layout.DetermineMinWidth() > place.Width) && size > 0.4f * place.Size)
        {
            layout.Dispose();
            layout = Lay(line.Text, place, size *= 0.92f);
        }
        using var _ = layout;
        Pad = (int)MathF.Ceiling(size * 0.6f);
        var m = layout.Metrics;
        var left = m.Left;
        Height = m.Height;
        (Width, Tall) = ((int)MathF.Ceiling(m.Width) + 2 * Pad, (int)MathF.Ceiling(m.Height) + 2 * Pad);

        var letters = Letters(gpu, layout, new(Pad - left, Pad));
        var near = Blur(letters, Width, Tall, MathF.Max(1, size * 0.035f));
        var wide = Blur(letters, Width, Tall, MathF.Max(2, size * 0.16f));
        var pixels = new byte[Width * Tall * 4];
        for (var i = 0; i < letters.Length; i++) (pixels[i * 4], pixels[i * 4 + 2], pixels[i * 4 + 3]) = (letters[i], near[i], wide[i]);
        Time(pixels, layout, line, new(Pad - left, Pad), fill == LyricFill.Word);
        texture = gpu.Device.CreateTexture2D<byte>(pixels, Format.R8G8B8A8_UNorm, (uint)Width, (uint)Tall, mipLevels: 1);
        View = gpu.Device.CreateShaderResourceView(texture);
    }

    static IDWriteTextLayout Lay(string text, LyricPlace place, float size)
    {
        using var format = Gfx.Write.CreateTextFormat("Segoe UI Variable Display", null, FontWeight.SemiBold, Vortice.DirectWrite.FontStyle.Normal, FontStretch.Normal, size, Lang.Culture.Name);
        format.WordWrapping = WordWrapping.Wrap;
        format.TextAlignment = place.Align switch { 0 => TextAlignment.Leading, 1 => TextAlignment.Trailing, _ => TextAlignment.Center };
        format.SetLineSpacing(LineSpacingMethod.Uniform, size * 1.16f, size * 0.92f);
        var layout = Gfx.Write.CreateTextLayout(text, format, place.Width, 4000);
        // Две неровные строки по центру выглядят хуже двух равных: сужаем, пока рядов столько же.
        if (layout.Metrics.LineCount > 1)
        {
            var rows = layout.Metrics.LineCount;
            float low = place.Width / 2, high = place.Width;
            for (var i = 0; i < 7; i++) { layout.MaxWidth = (low + high) / 2; if (layout.Metrics.LineCount > rows) low = layout.MaxWidth; else high = layout.MaxWidth; }
            layout.MaxWidth = high;
        }
        return layout;
    }

    byte[] Letters(WallGpu gpu, IDWriteTextLayout layout, Vector2 at)
    {
        factory ??= D2D1.D2D1CreateFactory<ID2D1Factory>();
        var d = new Texture2DDescription { Width = (uint)Width, Height = (uint)Tall, MipLevels = 1, ArraySize = 1, Format = Format.B8G8R8A8_UNorm, SampleDescription = new(1, 0), Usage = ResourceUsage.Default, BindFlags = BindFlags.RenderTarget };
        using var drawn = gpu.Device.CreateTexture2D(d);
        using var read = gpu.Device.CreateTexture2D(d with { Usage = ResourceUsage.Staging, BindFlags = BindFlags.None, CPUAccessFlags = CpuAccessFlags.Read });
        using (var surface = drawn.QueryInterface<IDXGISurface>())
        using (var paint = factory.CreateDxgiSurfaceRenderTarget(surface, new RenderTargetProperties(new Vortice.DCommon.PixelFormat(Format.B8G8R8A8_UNorm, Vortice.DCommon.AlphaMode.Premultiplied))))
        using (var white = paint.CreateSolidColorBrush(new Vortice.Mathematics.Color4(1, 1, 1, 1)))
        {
            paint.TextAntialiasMode = Vortice.Direct2D1.TextAntialiasMode.Grayscale;
            paint.BeginDraw();
            paint.Clear(new Vortice.Mathematics.Color4(0, 0, 0, 0));
            paint.DrawTextLayout(at, layout, white);
            paint.EndDraw().CheckError();
        }
        gpu.Context.CopyResource(read, drawn);
        var o = new byte[Width * Tall];
        var map = gpu.Context.Map(read, 0, MapMode.Read);
        unsafe
        {
            for (var y = 0; y < Tall; y++)
            {
                var row = (byte*)map.DataPointer + y * map.RowPitch;
                for (var x = 0; x < Width; x++) o[y * Width + x] = row[x * 4 + 3];
            }
        }
        gpu.Context.Unmap(read, 0);
        return o;
    }

    // atOnce - слово загорается целиком в свой момент. Каждому слову - своё время: слева начало, справа конец. Между словами - время следующего, чтобы заливка не прыгала.
    void Time(byte[] pixels, IDWriteTextLayout layout, LyricLine line, Vector2 at, bool atOnce)
    {
        for (var i = 1; i < pixels.Length; i += 4) pixels[i] = 255;
        var whole = MathF.Max(0.05f, line.End - line.At);
        var from = 0;
        var rows = layout.Metrics.LineCount;
        var row = Height / rows;
        var side = (int)(row * 0.12f);
        foreach (var w in line.Words)
        {
            var bare = w.Text.Trim();
            if (bare == "") continue;
            var index = line.Text.IndexOf(bare, from, StringComparison.Ordinal);
            if (index < 0) continue;
            from = index + bare.Length;
            layout.HitTestTextPosition((uint)index, false, out var x0, out var y0, out var box);
            layout.HitTestTextPosition((uint)(from - 1), true, out var x1, out var y1, out _);
            if (y1 != y0) x1 = x0 + box.Width * bare.Length; // слово перенесли посередине: редкость, точность тут не важна
            int l = (int)(x0 + at.X), r = Math.Max(l + 1, (int)MathF.Ceiling(x1 + at.X)), n = Math.Clamp((int)MathF.Round(y0 / row), 0, (int)rows - 1);
            // Хвосты «g» и «р» свисают за рамку ряда: граница между рядами ниже неё, у крайних рядов - край картинки.
            int t = n == 0 ? 0 : (int)(at.Y + row * (n + 0.12f)), b = n == rows - 1 ? Tall : (int)(at.Y + row * (n + 1.12f));
            float a = (w.At - line.At) / whole, z = atOnce ? a : (w.End - line.At) / whole;
            for (var y = Math.Max(0, t); y < Math.Min(Tall, b); y++)
                for (var x = Math.Max(0, l - side); x < Math.Min(Width, r + side); x++)
                    pixels[(y * Width + x) * 4 + 1] = (byte)Math.Clamp((a + (z - a) * Math.Clamp((x - l) / (float)(r - l), 0, 1)) * Span * 255, 0, 255);
        }
    }

    // Три прохода скользящим средним почти не отличить от настоящего размытия.
    static byte[] Blur(byte[] source, int w, int h, float sigma)
    {
        var r = Math.Max(1, (int)MathF.Round(sigma));
        var (a, b) = ((byte[])source.Clone(), new byte[source.Length]);
        for (var pass = 0; pass < 3; pass++)
        {
            for (var y = 0; y < h; y++) Slide(a, b, y * w, 1, w, r);
            for (var x = 0; x < w; x++) Slide(b, a, x, w, h, r);
        }
        return a;
    }

    static void Slide(byte[] from, byte[] to, int start, int step, int n, int r)
    {
        var sum = 0;
        for (var i = 0; i < Math.Min(r, n); i++) sum += from[start + i * step];
        for (var i = 0; i < n; i++)
        {
            if (i + r < n) sum += from[start + (i + r) * step];
            to[start + i * step] = (byte)(sum / (2 * r + 1));
            if (i - r >= 0) sum -= from[start + (i - r) * step];
        }
    }

    public void Dispose() { View.Dispose(); texture.Dispose(); }
}
