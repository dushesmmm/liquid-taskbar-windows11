using System.Numerics;

namespace WindowsBar.Bar;

/// <summary>Что делает мышь на баре: наведение, нажатие, перетаскивание, колесо.</summary>
sealed class PointerState(BarWindow bar)
{
    const float DragStart = 6;

    BarItem? over, pressed, wasOpen;
    MouseButton button;
    Vector2 pressedAt;
    float grabX;
    bool holdingBlock, holdingBar;
    int wheel;

    public AppItem? Dragged { get; private set; }
    /// <summary>Кнопку мыши держат.</summary>
    public bool Busy => pressed != null || Dragged != null || holdingBlock || holdingBar;
    public bool Over => over != null;

    public void Move(Vector2 px)
    {
        if (holdingBar || holdingBlock || Dragged != null) bar.Wave(null);
        if (holdingBar) { bar.DragBar(grabX + bar.Along(px - pressedAt), px); return; }
        if (holdingBlock) { bar.DragBlock(grabX + bar.Along(px - pressedAt)); return; }
        if (Dragged != null) { bar.DragApp(Dragged, grabX + bar.Along(px - pressedAt)); return; }
        if (pressed is AppItem app && button == MouseButton.Left && MathF.Abs(bar.Along(px - pressedAt)) > DragStart)
        {
            GlassPopup.CloseCurrent();
            Dragged = app;
            grabX = app.X;
            bar.Raise(app);
            app.SetState(true, false);
            return;
        }
        if (pressed is StartItem && button == MouseButton.Left && MathF.Abs(bar.Along(px - pressedAt)) + MathF.Abs(bar.Across(px - pressedAt)) > DragStart)
        {
            GlassPopup.CloseCurrent();
            pressed.SetState(false, false);
            holdingBar = true;
            grabX = bar.HoldBar();
            return;
        }
        if (pressed != null && button == MouseButton.Left && MathF.Abs(bar.Along(px - pressedAt)) > DragStart
            && bar.MovableBlock(pressed) is { } block)
        {
            GlassPopup.CloseCurrent();
            pressed.SetState(false, false);
            holdingBlock = true;
            grabX = block.X;
            bar.HoldBlock(block);
            return;
        }
        SetOver(bar.Hit(px));
        bar.Wave(px);
    }

    public void Press(Vector2 px, MouseButton b)
    {
        // Повторный клик закрывает панель. Но открытую наведением клик по той же кнопке оставляет.
        var hovering = GlassPopup.CurrentHovering;
        wasOpen = hovering ? null : GlassPopup.CurrentOwner;
        if (!hovering || b != MouseButton.Left || GlassPopup.CurrentOwner != bar.Hit(px)) GlassPopup.CloseCurrent();
        bar.StopHover();
        if (pressed != null) return;
        (pressed, pressedAt, button) = (bar.Hit(px), px, b);
        SetOver(pressed);
        pressed?.SetState(true, true);
    }

    public void Release(Vector2 px, MouseButton b)
    {
        if (b != button || pressed is not { } item) return;
        if (holdingBar) { Cancel(); return; } // бар уезжает из-под мыши
        if (Dragged != null || holdingBlock) { Cancel(); SetOver(bar.Hit(px)); return; }
        pressed = null;
        var hit = bar.Hit(px);
        SetOver(hit);
        item.SetState(item == hit, false);
        if (item == hit && item != wasOpen) item.Click(b, bar);
    }

    /// <summary>Мышь отобрали или кнопка ушла: ничего не нажимаем.</summary>
    public void Cancel()
    {
        var dropped = Dragged;
        (Dragged, pressed) = (null, null);
        if (dropped != null) bar.DropApp();
        if (holdingBlock) { holdingBlock = false; bar.DropBlock(); }
        if (holdingBar) { holdingBar = false; bar.DropBar(); }
        SetOver(null);
        bar.Wave(null);
    }

    public void Leave()
    {
        bar.Wave(null);
        if (pressed == null) SetOver(null);
    }

    public void Forget(BarItem item)
    {
        if (over == item) over = null;
        if (pressed == item) (pressed, Dragged) = (null, null);
    }

    public void Wheel(Vector2 px, int delta)
    {
        wheel += delta; // тачпад шлёт мелкими долями
        var steps = wheel / 120;
        wheel -= steps * 120;
        if (steps != 0) bar.Hit(px)?.Wheel(steps);
    }

    void SetOver(BarItem? item)
    {
        var moved = over != item;
        if (moved) over?.SetState(false, false);
        over = item;
        if (moved && pressed == null) bar.HoverChanged(item);
        over?.SetState(true, over == pressed);
    }
}
