using System.Numerics;
using Vortice.DirectWrite;
using Windows.UI.Composition;

namespace WindowsBar.Graphics;

/// <summary>Строка постоянной ширины. Что не влезло, едет по кругу, движение считает DWM.</summary>
sealed class Marquee
{
    const float Space = 28, Speed = 28; // точек между повторами и точек в секунду
    const float Rest = 2;               // секунд стоит в начале круга

    readonly TextVisual text;
    readonly SpriteVisual copy = Gfx.Compositor.CreateSpriteVisual();
    readonly ContainerVisual belt = Gfx.Compositor.CreateContainerVisual();
    readonly float width;
    string shown = "";
    bool running;

    public ContainerVisual Root { get; } = Gfx.Compositor.CreateContainerVisual();

    public Marquee(float size, FontWeight weight, Windows.UI.Color color, float scale, float width)
    {
        this.width = width;
        text = new(size, weight, color, scale);
        belt.Children.InsertAtTop(text.Root);
        belt.Children.InsertAtTop(copy);
        Root.Children.InsertAtTop(belt);
        Root.Clip = Gfx.Compositor.CreateInsetClip();
    }

    /// <param name="move">false - стоять в начале, например на паузе.</param>
    public void Set(string value, bool move)
    {
        var changed = value != shown;
        if (changed)
        {
            shown = value;
            text.Set(value, Motion.Enabled ? 1000 : width);
            Root.Size = new(width, text.Size.Y);
            (copy.Brush, copy.Size) = (text.Root.Brush, text.Size);
            copy.Offset = new(text.Size.X + Space, 0, 0);
        }
        var run = move && Motion.Enabled && text.Size.X > width;
        copy.IsVisible = run;
        if (run == running && !changed) return;
        running = run;
        belt.StopAnimation("Offset.X");
        belt.Offset = Vector3.Zero;
        if (!run) return;
        var way = text.Size.X + Space;
        var time = Rest + way / Speed;
        var a = Gfx.Compositor.CreateScalarKeyFrameAnimation();
        var line = Gfx.Compositor.CreateLinearEasingFunction();
        a.InsertKeyFrame(0, 0);
        a.InsertKeyFrame(Rest / time, 0, line);
        a.InsertKeyFrame(1, -way, line);
        a.Duration = TimeSpan.FromSeconds(time);
        a.IterationBehavior = AnimationIterationBehavior.Forever;
        belt.StartAnimation("Offset.X", a);
    }
}
