using System.Numerics;
using Windows.UI.Composition;
using WindowsBar.Graphics;
using WindowsBar.Native;

namespace WindowsBar.Bar;

/// <summary>Живая картинка окна, вписанная в прямоугольник.</summary>
static class WindowPicture
{
    /// <returns>null - Windows не отдаёт картинку.</returns>
    public static (ContainerVisual Visual, DwmThumbnail Thumb)? Create(nint host, nint window, Vector2 box, float scale)
    {
        if (DwmThumbnail.TryCreate(host, window, Win32.RestoredBounds(window), Gfx.Device) is not { } thumb) return null;
        var c = Gfx.Compositor;
        var full = thumb.FitSource();
        var size = Vector2.Min(box, Round(full * MathF.Min(box.X / full.X, box.Y / full.Y), scale));
        var inner = Shrink(thumb.Visual, full, size, scale);
        var frame = c.CreateContainerVisual();
        frame.Size = size;
        frame.Clip = c.CreateGeometricClip(Island.Rounded(size, 8));
        frame.Children.InsertAtTop(inner);
        frame.Offset = new(Round((box - size) / 2, scale), 0);
        var middle = c.CreateContainerVisual();
        middle.Size = box;
        middle.Children.InsertAtTop(frame);
        return (middle, thumb);
    }

    // Сжать в 8 раз за один заход - буквы рассыпаются: берутся 4 точки из 64. Поэтому каждый раз вдвое.
    static Visual Shrink(Visual picture, Vector2 full, Vector2 size, float scale)
    {
        var c = Gfx.Compositor;
        var source = c.CreateContainerVisual();
        source.Size = full;
        source.Children.InsertAtTop(picture);
        Visual now = source;
        for (var at = full; ; )
        {
            var surface = c.CreateVisualSurface();
            surface.SourceVisual = now;
            surface.SourceSize = at;
            var brush = c.CreateSurfaceBrush(surface);
            brush.Stretch = CompositionStretch.Fill;
            var sprite = c.CreateSpriteVisual();
            sprite.Brush = brush;
            var half = new Vector2(MathF.Ceiling(at.X / 2), MathF.Ceiling(at.Y / 2));
            var last = half.X < size.X * scale;
            sprite.Size = last ? size : half;
            if (last) return sprite;
            (now, at) = (sprite, half);
        }
    }

    static Vector2 Round(Vector2 v, float scale) => new(MathF.Round(v.X * scale) / scale, MathF.Round(v.Y * scale) / scale);
}
