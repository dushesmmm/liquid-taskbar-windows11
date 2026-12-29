using System.Numerics;
using WindowsBar.Graphics;

namespace WindowsBar.Bar;

/// <summary>Островок и кнопки в нём. X и Width - вдоль бара, у бокового края это сверху вниз. Длину и переезд на новое место ведут пружины.</summary>
sealed class IslandGroup(string name, Island island, List<BarItem> items, float scale)
{
    readonly Spring width = new(0);
    readonly Spring slide = new(0); // насколько блок ещё не доехал до места
    bool placed;

    public string Name => name;
    public List<BarItem> Items => items;
    public Island Island => island;
    public float X { get; private set; }
    public float Width => width.Value;
    public float TargetWidth => width.Target;
    public bool Moving => width.Moving || slide.Moving;
    public float Slide => slide.Value;

    /// <param name="held">Кнопка, которую тащат: её место задаёт мышь.</param>
    public void Layout(BarItem? held)
    {
        var x = Metrics.Pad;
        foreach (var i in items)
        {
            if (i != held) i.MoveTo(Snap(x));
            x += i.Width;
        }
        width.Target = MathF.Max(Metrics.Height, x + Metrics.Pad);
        if (!placed) { width.Jump(); placed = true; }
    }

    // На целый пиксель, иначе текст замылится.
    float Snap(float x) => MathF.Round(x * scale) / scale;

    public void Step(float dt)
    {
        width.Step(dt);
        slide.Step(dt);
    }

    /// <summary>Место сменилось: доехать до него с этого расстояния.</summary>
    public void SlideFrom(float distance) => slide.From(distance);

    public void Place(float x)
    {
        X = x = Snap(x);
        island.SetRect(Edge.Turn(x, Metrics.ShadowRoom), Edge.Turn(Width, Metrics.Height));
    }

    /// <summary>Цель до самого края островка: проще попасть.</summary>
    /// <param name="p">Вдоль бара и поперёк.</param>
    public BarItem? Hit(Vector2 p)
    {
        if (p.Y < Metrics.ShadowRoom || p.Y >= Metrics.ShadowRoom + Metrics.Height || p.X < X || p.X >= X + Width || items.Count == 0) return null;
        var x = X + Metrics.Pad;
        foreach (var i in items.Where(i => i.Width > 0))
            if (p.X < (x += i.Width)) return i;
        return items[^1];
    }
}
