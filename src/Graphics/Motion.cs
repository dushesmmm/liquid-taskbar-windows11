using System.Numerics;
using Windows.UI.Composition;
using WindowsBar.Native;

namespace WindowsBar.Graphics;

/// <summary>Пружины. Считает их DWM, новая цель подхватывает движение с текущего места.</summary>
static class Motion
{
    public static bool Enabled { get; private set; } = true;

    public static void Refresh() // SPI_GETCLIENTAREAANIMATION
    {
        if (Win32.SystemParametersInfoW(0x1042, 0, out var on, 0)) Enabled = on != 0;
    }

    public static void Scale(Visual v, System.Numerics.Vector2 to) => Spring(v, "Scale", new(to, 1), 0.7f, 50);
    public static void Scale(Visual v, float to) => Spring(v, "Scale", new(to, to, 1), 0.55f, 45);
    public static void Offset(Visual v, Vector3 to) => Spring(v, "Offset", to, 0.75f, 60);

    /// <summary>Прокрутка: сразу срывается с места и плавно тормозит. Пружина не годится: колесо шлёт новые цели каждые несколько миллисекунд, и она не успевает разогнаться.</summary>
    public static void Glide(Visual v, Vector3 to)
    {
        if (!Enabled) { v.StopAnimation("Offset"); v.Offset = to; return; }
        var c = v.Compositor;
        var a = c.CreateVector3KeyFrameAnimation();
        a.InsertKeyFrame(1, to, c.CreateCubicBezierEasingFunction(new(0.1f, 0.7f), new(0.3f, 1)));
        a.Duration = TimeSpan.FromMilliseconds(160);
        v.StartAnimation("Offset", a);
    }

    public static void Fade(Visual v, float to, int ms = 140, int wait = 0)
    {
        if (!Enabled) { v.StopAnimation("Opacity"); v.Opacity = to; return; }
        var a = v.Compositor.CreateScalarKeyFrameAnimation();
        a.InsertKeyFrame(1, to);
        a.Duration = TimeSpan.FromMilliseconds(ms);
        a.DelayTime = TimeSpan.FromMilliseconds(wait);
        v.StartAnimation("Opacity", a);
    }

    /// <summary>Довести дугу до доли круга.</summary>
    public static void Trim(CompositionGeometry g, float to)
    {
        if (!Enabled) { g.StopAnimation("TrimEnd"); g.TrimEnd = to; return; }
        var a = g.Compositor.CreateScalarKeyFrameAnimation();
        a.InsertKeyFrame(1, to);
        a.Duration = TimeSpan.FromMilliseconds(600);
        g.StartAnimation("TrimEnd", a);
    }

    /// <summary>Высота столбика: линейно, следующая цель придёт раньше, чем движение кончится.</summary>
    public static void Grow(Visual v, float to, int ms)
    {
        if (!Enabled) { v.Scale = new(1, to, 1); return; }
        var a = v.Compositor.CreateScalarKeyFrameAnimation();
        a.InsertKeyFrame(1, to, v.Compositor.CreateLinearEasingFunction());
        a.Duration = TimeSpan.FromMilliseconds(ms);
        v.StartAnimation("Scale.Y", a);
    }

    static void Spring(Visual v, string property, Vector3 to, float damping, int periodMs)
    {
        if (!Enabled)
        {
            v.StopAnimation(property);
            if (property == "Scale") v.Scale = to; else v.Offset = to;
            return;
        }
        var a = v.Compositor.CreateSpringVector3Animation();
        a.FinalValue = to;
        a.DampingRatio = damping;
        a.Period = TimeSpan.FromMilliseconds(periodMs);
        v.StartAnimation(property, a);
    }
}
