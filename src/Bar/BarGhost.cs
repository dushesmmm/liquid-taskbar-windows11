using System.Numerics;
using WindowsBar.Graphics;
using WindowsBar.Native;

namespace WindowsBar.Bar;

/// <summary>Полоска у края экрана, пока бар тащат к нему: сюда он встанет, если отпустить.</summary>
sealed class BarGhost : GlassWindow
{
    public BarEdge At { get; }
    public BarPlace Where { get; }

    /// <param name="length">Длина бара в точках экрана.</param>
    public BarGhost(Screen s, BarEdge at, BarPlace place, float length)
        : base(ExNoActivate | ExLayered | ExTransparent, "Бар: сюда", BoundsOn(s, at, place, length, out var size), s.Scale, lens: false)
    {
        (At, Where) = (at, place);
        var look = Theme.Current;
        var strip = new Island(size.Y, look.Panel, look, Scale, null, radius: Metrics.BarRadius);
        strip.SetRect(new(Metrics.ShadowRoom), size);
        Group.Children.InsertAtTop(strip.Shadow);
        Group.Children.InsertAtTop(strip.Root);
        Group.Opacity = 0;
        Show();
        Motion.Fade(Group, 1, 120);
    }

    static Rect BoundsOn(Screen s, BarEdge at, BarPlace place, float length, out Vector2 size)
    {
        float thick = Settings.Current.BarHeight, gap = MathF.Max(Metrics.Pad, Settings.Current.BarGap), room = Metrics.ShadowRoom;
        var screen = new Vector2(s.Bounds.Width, s.Floor - s.Bounds.Top) / s.Scale;
        var upright = at != BarEdge.Bottom;
        var whole = upright ? screen.Y : screen.X;
        length = MathF.Min(length, whole - 2 * gap);
        var along = place switch { BarPlace.Left => gap, BarPlace.Right => whole - length - gap, _ => (whole - length) / 2 };
        size = upright ? new(thick, length) : new(length, thick);
        var from = at switch { BarEdge.Left => new Vector2(gap, along), BarEdge.Right => new(screen.X - thick - gap, along), _ => new(along, screen.Y - thick - gap) };
        int left = s.Bounds.Left + (int)((from.X - room) * s.Scale), top = s.Bounds.Top + (int)((from.Y - room) * s.Scale);
        return new() { Left = left, Top = top, Right = left + (int)((size.X + 2 * room) * s.Scale), Bottom = top + (int)((size.Y + 2 * room) * s.Scale) };
    }
}
