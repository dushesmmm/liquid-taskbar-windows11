using System.Numerics;
using Vortice.DirectWrite;
using Windows.UI.Composition;

namespace WindowsBar.Graphics;

/// <summary>Строка постоянной ширины. Что не влезло, едет по кругу. Двигаем сами общим шагом с музыкой: бесконечная анимация заставляла DWM перерисовывать стекло с частотой монитора.</summary>
sealed class Marquee
{
    const float Space = 28, Speed = 28; // точек между повторами и точек в секунду
    const float Rest = 2;               // секунд стоит в начале круга

    readonly TextVisual text;
    readonly SpriteVisual copy = Gfx.Compositor.CreateSpriteVisual();
    readonly ContainerVisual belt = Gfx.Compositor.CreateContainerVisual();
    readonly float width, scale;
    string shown = "";
    bool running;
    long started;

    public ContainerVisual Root { get; } = Gfx.Compositor.CreateContainerVisual();

    public Marquee(float size, FontWeight weight, Windows.UI.Color color, float scale, float width)
    {
        (this.width, this.scale) = (width, scale);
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
        belt.Offset = Vector3.Zero;
        started = Environment.TickCount64;
    }

    /// <summary>Подвинуть на место, где строка должна быть сейчас.</summary>
    public void Step()
    {
        if (!running) return;
        var way = text.Size.X + Space;
        var t = (Environment.TickCount64 - started) / 1000f % (Rest + way / Speed);
        // На целый пиксель: буквы не мылятся.
        belt.Offset = new(-MathF.Round(MathF.Max(0, t - Rest) * Speed * scale) / scale, 0, 0);
    }
}
