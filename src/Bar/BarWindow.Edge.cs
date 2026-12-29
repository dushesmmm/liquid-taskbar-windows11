using System.Numerics;
using WindowsBar.Graphics;
using WindowsBar.Native;

namespace WindowsBar.Bar;

// Край экрана: окно бара у него, и как бар перетаскивают к другому.
sealed partial class BarWindow
{
    const float EdgeZone = 140; // так близко к чужому краю бар переезжает, в точках

    BarGhost? ghost;

    /// <summary>Длина места под бар в точках.</summary>
    float Long => (Edge.Upright ? bounds.Height : bounds.Width) / Scale;

    /// <summary>За край экрана: оттуда бар выезжает и туда прячется.</summary>
    static Vector3 Lowered => new(Metrics.ShadowRoom * Edge.Out, 0);

    // Окно во всю длину края: островки растут внутри, само окно не двигается.
    static Rect BoundsOn(Screen s)
    {
        var thick = (int)MathF.Round((Metrics.Height + 2 * Metrics.ShadowRoom) * ScaleOn(s));
        var over = (int)MathF.Round(Metrics.ShadowRoom * ScaleOn(s) - Settings.Current.BarGap * s.Scale); // столько окна за краем
        var b = s.Bounds;
        return Edge.Now switch
        {
            BarEdge.Left => new() { Left = b.Left - over, Top = b.Top, Right = b.Left - over + thick, Bottom = s.Floor },
            BarEdge.Right => new() { Left = b.Right + over - thick, Top = b.Top, Right = b.Right + over, Bottom = s.Floor },
            _ => new() { Left = b.Left, Top = s.Floor + over - thick, Right = b.Right, Bottom = s.Floor + over },
        };
    }

    // Сбоку может стоять другой монитор: тени и уезжающему бару на нём делать нечего.
    void KeepOnScreen()
    {
        if (!Edge.Upright || Group.Parent is not { } root) return;
        root.Size = new Vector2(bounds.Width, bounds.Height) / Scale;
        root.Clip = Gfx.Compositor.CreateInsetClip(MathF.Max(0, Screen.Bounds.Left - bounds.Left) / Scale, 0, MathF.Max(0, bounds.Right - Screen.Bounds.Right) / Scale, 0);
    }

    /// <summary>Сколько прошли вдоль бара, в точках.</summary>
    public float Along(Vector2 px) => Edge.Turn(px).X / Scale;
    public float Across(Vector2 px) => Edge.Turn(px).Y / Scale;

    // Мышь у другого края: показать, куда бар встанет.
    void AimEdge(Vector2 px)
    {
        var p = new Vector2(bounds.Left, bounds.Top) + px;
        var b = Screen.Bounds;
        float To(BarEdge e) => e switch { BarEdge.Left => p.X - b.Left, BarEdge.Right => b.Right - p.X, _ => Screen.Floor - p.Y } / Screen.Scale;
        var near = Enum.GetValues<BarEdge>().MinBy(To);
        if (To(near) > EdgeZone || To(Edge.Now) <= EdgeZone) { DropGhost(); return; }
        var part = near == BarEdge.Bottom ? (p.X - b.Left) / b.Width : (p.Y - b.Top) / (Screen.Floor - b.Top);
        var place = part < 1 / 3f ? BarPlace.Left : part > 2 / 3f ? BarPlace.Right : BarPlace.Center;
        if (ghost?.At == near && ghost.Where == place) return;
        ghost?.Dispose();
        ghost = new(Screen, near, place, Span(g => g.TargetWidth).Width * Zoom);
        Motion.Fade(Group, 0.35f, 120);
    }

    void DropGhost()
    {
        if (ghost == null) return;
        ghost.Dispose();
        ghost = null;
        Motion.Fade(Group, 1, 120);
    }

    /// <summary>Отпустили у другого края. false - бар остаётся на своём.</summary>
    bool MoveToEdge()
    {
        if (ghost is not { } to) return false;
        (Settings.Current.BarEdge, Settings.Current.BarPlace) = (to.At, to.Where);
        to.Dispose();
        ghost = null;
        BarHost.EdgeChanged();
        return true;
    }
}
