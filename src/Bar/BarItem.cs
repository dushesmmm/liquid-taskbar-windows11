using System.Numerics;
using Windows.UI.Composition;
using WindowsBar.Graphics;

namespace WindowsBar.Bar;

enum MouseButton { Left, Middle, Right }

/// <summary>Одна кнопка внутри островка. Растёт под курсором, проседает при нажатии.</summary>
abstract class BarItem
{
    bool over, down;

    public ContainerVisual Root { get; } = Gfx.Compositor.CreateContainerVisual();
    /// <summary>То, что растёт и проседает.</summary>
    protected ContainerVisual Face { get; } = Gfx.Compositor.CreateContainerVisual();
    /// <summary>Длина вдоль бара.</summary>
    public virtual float Width { get; protected set; } = Metrics.Slot;
    /// <summary>Размер кнопки в X и Y.</summary>
    protected Vector2 Box => Edge.Turn(Width, Metrics.Height);
    /// <summary>Место от начала островка после раскладки.</summary>
    public float X { get; private set; } = float.NaN;
    protected virtual float Grow => 1.12f;

    protected BarItem() => Root.Children.InsertAtTop(Face);

    protected void FitFace()
    {
        Face.Size = Root.Size = Box;
        Face.CenterPoint = new(Box / 2, 0);
    }

    public void MoveTo(float x)
    {
        if (x == X) return;
        var at = new Vector3(Edge.Turn(x, 0), 0);
        if (float.IsNaN(X)) Root.Offset = at; // только что появилась, ехать неоткуда
        else Motion.Offset(Root, at);
        X = x;
    }

    /// <summary>Тащат мышью: без пружины, прямо под курсор.</summary>
    public void DragTo(float x)
    {
        Root.StopAnimation("Offset");
        Root.Offset = new(Edge.Turn(x, 0), 0);
        X = x;
    }

    public void SetState(bool isOver, bool isDown)
    {
        if (over == isOver && down == isDown) return;
        var moved = over != isOver;
        (over, down) = (isOver, isDown);
        if (moved) HoverChanged(isOver);
        Motion.Scale(Face, down ? 0.9f : over ? Grow : 1);
    }

    /// <summary>Сжаться и отпружинить: в значок что-то упало.</summary>
    public void Pulse()
    {
        Face.StopAnimation("Scale");
        Face.Scale = new(0.85f, 0.85f, 1);
        Motion.Scale(Face, over ? Grow : 1);
    }

    public virtual void Click(MouseButton button, BarWindow bar)
    {
        if (button == MouseButton.Right) BarMenu.Show(bar, this);
    }

    /// <summary>Мышь пришла или ушла.</summary>
    protected virtual void HoverChanged(bool over) { }

    public virtual void Wheel(int steps) { }

    /// <summary>Есть что показать по наведению.</summary>
    public virtual bool HasPreview => false;
    public virtual void Preview(BarWindow bar) { }
}
