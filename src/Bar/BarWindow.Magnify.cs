using System.Numerics;
using WindowsBar.Graphics;
using WindowsBar.Native;

namespace WindowsBar.Bar;

// Значки программ растут под мышью, как в Dock: тот, что под ней, до размера из настроек, соседи поменьше.
sealed partial class BarWindow
{
    const nint WaveTimer = 3;
    const int ShowMs = 900;
    const float Full = 40; // пружина считает в точках, поэтому рост ведём от 0 до 40

    readonly Spring wave = new(0);
    float waveAt; // где мышь, от левого края программ
    AppItem? raised; // чей значок торчит над баром: там тоже ловим мышь

    /// <summary>Мышь над программами. null - ушла или что-то тащит.</summary>
    public void Wave(Vector2? px)
    {
        var item = Settings.Current.GrowIcons && px is { } p ? Hit(p) as AppItem : null;
        if (item != null) waveAt = Along(px!.Value) - appGroup.X;
        var target = item != null ? Full : 0;
        if (target == 0 && wave.Target == 0) return;
        wave.Target = target;
        if (!Motion.Enabled) wave.Jump();
        Spread();
        if (item == raised) return;
        raised = item;
        SetInputShape();
    }

    // Рост считаем от расстояния до мыши, поэтому он идёт за ней без задержки.
    void Spread()
    {
        var by = (Settings.Current.GrowTo / 100f - 1) * wave.Value / Full;
        foreach (var i in appGroup.Items)
            if (i is AppItem a) a.Magnify(by, (waveAt - a.X - a.Width / 2) / Metrics.AppSlot);
    }

    /// <summary>Тянут ползунок размера: показать на средней программе.</summary>
    public void ShowWave()
    {
        if (hidden || appGroup.Items.Count == 0) return;
        var middle = appGroup.Items[appGroup.Items.Count / 2];
        waveAt = middle.X + middle.Width / 2;
        wave.Target = Full;
        Spread();
        Win32.SetTimer(Hwnd, WaveTimer, ShowMs, 0);
    }

    /// <summary>Насколько значок под мышью торчит над баром.</summary>
    static float Overhang => Settings.Current.GrowIcons ? MathF.Max(0, AppItem.TopAt(Settings.Current.GrowTo / 100f)) : 0;

    void SetInputShape()
    {
        var x = Span(g => g.TargetWidth).Left;
        var shape = groups.ConvertAll(g =>
        {
            var r = Box(Edge.Turn(x, Metrics.ShadowRoom), Edge.Turn(g.TargetWidth, Metrics.Height));
            x += g.TargetWidth + Metrics.Gap;
            return r;
        });
        if (raised != null && Overhang > 0)
        {
            var side = Metrics.AppIcon * Settings.Current.GrowTo / 100f;
            var size = Edge.Turn(side, Overhang + Metrics.Height / 2);
            shape.Add(Box(Edge.Turn(0, Metrics.ShadowRoom) + Edge.Inside(RestOf(appGroup) + raised.X + (raised.Width - side) / 2, -Overhang, size), size));
        }
        input.SetShape(shape, Metrics.BarRadius * Scale);

        (float, float, float, float) Box(Vector2 at, Vector2 size) => (at.X * Scale, at.Y * Scale, size.X * Scale, size.Y * Scale);
    }

    /// <summary>Мышь на торчащей части значка - всё равно что на самом баре.</summary>
    Vector2 Lowest(Vector2 p)
    {
        if (raised == null) return p;
        const float near = Metrics.ShadowRoom, far = near + Metrics.Height;
        return Edge.Now switch
        {
            BarEdge.Left => p.X >= far && p.X < far + Overhang ? p with { X = far - 1 } : p,
            BarEdge.Right => p.X < near && p.X >= near - Overhang ? p with { X = near } : p,
            _ => p.Y < near && p.Y >= near - Overhang ? p with { Y = near } : p,
        };
    }
}

sealed partial class BarHost
{
    public static void ShowWave() => current!.bars.ForEach(b => b.ShowWave());
}
