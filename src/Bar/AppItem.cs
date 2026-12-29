using System.Numerics;
using Windows.UI.Composition;
using WindowsBar.Apps;
using WindowsBar.Graphics;

namespace WindowsBar.Bar;

/// <summary>Программа на баре: значок и метка снизу, у активной метка шире.</summary>
sealed class AppItem : BarItem
{
    const float IconTop = (Metrics.Height - Metrics.AppIcon) / 2 - 1, IconBottom = IconTop + Metrics.AppIcon;
    readonly ShapeVisual mark;
    readonly SpriteVisual icon;

    public AppEntry Entry { get; }
    public override float Width => Metrics.AppSlot;

    public AppItem(AppEntry entry, Theme theme, float scale)
    {
        Entry = entry;
        FitFace();
        icon = Gfx.Compositor.CreateSpriteVisual();
        icon.Size = new(Metrics.AppIcon);
        icon.Offset = new((Width - Metrics.AppIcon) / 2, IconTop, 0);
        icon.CenterPoint = new(Metrics.AppIcon / 2, Metrics.AppIcon, 0); // растёт вверх, низ на месте
        icon.Brush = Icons.Get(entry.Pin, theme, scale);
        Face.Children.InsertAtTop(icon);

        mark = Island.Fill(new(14, 3), 1.5f, Gfx.Compositor.CreateColorBrush(theme.Text));
        mark.Offset = new((Width - 14) / 2, Metrics.Height - 6, 0);
        mark.CenterPoint = new(7, 1.5f, 0);
        mark.Opacity = 0;
        Root.Children.InsertAtTop(mark);
        Update();
    }

    protected override float Grow => Settings.Current.GrowIcons ? 1 : base.Grow;

    /// <summary>Насколько значок такого размера выше края бара.</summary>
    public static float TopAt(float size) => Metrics.AppIcon * size - IconBottom;

    /// <param name="by">Прибавка к размеру прямо под мышью.</param>
    /// <param name="away">Сколько мест до мыши, со знаком.</param>
    public void Magnify(float by, float away)
    {
        var far = MathF.Abs(away);
        var near = far < 2 ? MathF.Pow(MathF.Cos(far * MathF.PI / 4), 3.4f) : 0; // сосед получает около трети
        icon.Scale = new(1 + by * near, 1 + by * near, 1);
        // Соседи чуть расходятся, иначе самые крупные задели бы друг друга. К третьему месту сдвиг гаснет.
        var push = far < 1 ? far : MathF.Max(0, (3 - far) / 2);
        icon.Offset = new((Width - Metrics.AppIcon) / 2 - MathF.Sign(away) * 5 * by * push, IconTop, 0);
    }

    public void Update()
    {
        Motion.Fade(mark, Entry.Windows.Count > 0 ? 1 : 0);
        Motion.Scale(mark, new Vector2(Entry.Active ? 1 : 0.3f, 1));
    }

    public override bool HasPreview => Entry.Windows.Count > 0;
    public override void Preview(BarWindow bar) => PreviewPopup.Open(this, bar.AnchorOf(this), pinned: false);

    public override void Click(MouseButton button, BarWindow bar)
    {
        switch (button)
        {
            case MouseButton.Left when Entry.Windows.Count > 1:
                if (!PreviewPopup.Open(this, bar.AnchorOf(this), pinned: true)) BarMenu.ShowWindows(this, bar);
                break;
            case MouseButton.Left when Entry.Windows.Count == 0 && CalcPanel.Replaces(Entry.Pin.Launch): CalcPanel.Open(bar.AnchorOf(this)); break;
            case MouseButton.Left:
                AppActions.Click(Entry);
                GlassPopup.CloseCurrent();
                break;
            case MouseButton.Middle: AppActions.Launch(Entry); break;
            case MouseButton.Right: BarMenu.ShowFor(this, bar); break;
        }
    }
}
