using WindowsBar.Graphics;

namespace WindowsBar.Bar;

/// <summary>«Пуск»: четыре квадратика.</summary>
sealed class StartItem : BarItem
{
    protected override float Grow => 1.15f;

    public StartItem(Theme theme)
    {
        FitFace();
        const float cell = 9, gap = 2, side = 2 * cell + gap; // ровно по пикселям
        var icon = Gfx.Compositor.CreateShapeVisual();
        icon.Size = Face.Size;
        for (var i = 0; i < 4; i++)
        {
            var s = Gfx.Compositor.CreateSpriteShape(Island.Rounded(new(cell), 2.5f));
            s.Offset = new((Width - side) / 2 + i % 2 * (cell + gap), (Metrics.Height - side) / 2 + i / 2 * (cell + gap));
            s.FillBrush = Gfx.Compositor.CreateColorBrush(theme.Text);
            icon.Shapes.Add(s);
        }
        Face.Children.InsertAtTop(icon);
    }

    public override void Click(MouseButton button, BarWindow bar)
    {
        if (button == MouseButton.Left) StartPopup.Open(bar, bar.AnchorOf(this));
        else base.Click(button, bar);
    }
}
