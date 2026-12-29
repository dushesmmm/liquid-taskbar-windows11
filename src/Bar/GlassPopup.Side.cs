using System.Numerics;
using WindowsBar.Graphics;
using WindowsBar.Native;

namespace WindowsBar.Bar;

// С какой стороны от бара стоит панель: над ним, справа или слева.
abstract partial class GlassPopup
{
    /// <summary>Отсюда панель приезжает и сюда уходит: чуть ближе к бару.</summary>
    Vector3 Aside => new(8 * Edge.To(anchor.Side), 0);

    /// <summary>Что стоит на месте, когда высота меняется: 0 - верх, 0,5 - середина, 1 - низ.</summary>
    protected float Lean { get; init; } = 0.5f;

    // Рядом с боковым баром на месте остаётся то, что напротив кнопки, иначе короткая панель от неё уедет.
    static float LeanOf(Vector2 size, Anchor at) =>
        Math.Clamp((at.Bottom - BoundsFor(size, at).Top - Metrics.ShadowRoom * at.Screen.Scale) / (size.Y * at.Screen.Scale), 0, 1);

    protected static Rect BoundsFor(Vector2 size, Anchor at)
    {
        const float room = Metrics.ShadowRoom;
        var (s, b) = (at.Screen.Scale, at.Screen.Bounds);
        int w = (int)MathF.Round((size.X + 2 * room) * s), h = (int)MathF.Round((size.Y + 2 * room) * s);
        var edge = (int)((room - Metrics.Gap) * s); // тени можно за край экрана, стеклу нельзя
        int left, top;
        if (at.Side == BarEdge.Bottom)
        {
            left = Math.Clamp((int)(at.X - w / 2f), b.Left - edge, b.Right - w + edge);
            top = (int)(at.Bottom + room * s) - h;
        }
        else
        {
            left = at.Side == BarEdge.Left ? (int)(at.X - room * s) : (int)(at.X + room * s) - w;
            top = Math.Clamp((int)(at.Bottom - h / 2f), b.Top - edge, Math.Max(b.Top - edge, at.Screen.Floor - h + edge));
        }
        return new() { Left = left, Top = top, Right = left + w, Bottom = top + h };
    }

    bool Outside(Vector2 p) => p.X < 0 || p.Y < 0 || p.X >= Size.X || p.Y >= shownHeight;

    // Мышь на панели, на своей кнопке или между ними - остаёмся.
    void Watch()
    {
        if (Sys.Demo.On) return; // курсор на видео нарисованный
        Win32.GetCursorPos(out var p);
        Win32.GetWindowRect(Hwnd, out var r);
        var room = (Metrics.ShadowRoom - Metrics.Gap) * Scale;
        var onPanel = p.X > r.Left + room && p.X < r.Right - room && p.Y > r.Top + room && p.Y < r.Bottom - room;
        // От панели до дальней стороны бара и вбок на половину кнопки.
        var half = (owner?.Width ?? 0) / 2 * Scale * anchor.Zoom;
        var off = new Vector2(p.X - anchor.X, p.Y - anchor.Bottom);
        var toBar = Vector2.Dot(off, Edge.To(anchor.Side));
        var beside = MathF.Abs(anchor.Side == BarEdge.Bottom ? off.X : off.Y);
        var onOwner = beside <= half && toBar > 0 && toBar <= (Metrics.Gap + Metrics.Height) * Scale * anchor.Zoom;
        away = onPanel || onOwner ? 0 : away + WatchMs;
        if (away >= AwayMs) Close(false);
    }
}
