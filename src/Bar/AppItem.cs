using System.Numerics;
using Windows.UI.Composition;
using WindowsBar.Apps;
using WindowsBar.Graphics;

namespace WindowsBar.Bar;

/// <summary>Программа на баре: значок и метка снизу, у активной метка шире.</summary>
sealed class AppItem : BarItem
{
    readonly ShapeVisual mark;

    public AppEntry Entry { get; }
    public override float Width => Metrics.AppSlot;

    public AppItem(AppEntry entry, Theme theme, float scale)
    {
        Entry = entry;
        FitFace();
        var icon = Gfx.Compositor.CreateSpriteVisual();
        icon.Size = new(Metrics.AppIcon);
        icon.Offset = new((Width - Metrics.AppIcon) / 2, (Metrics.Height - Metrics.AppIcon) / 2 - 1, 0);
        icon.Brush = Icons.Get(entry.Pin, theme, scale);
        Face.Children.InsertAtTop(icon);

        mark = Island.Fill(new(14, 3), 1.5f, Gfx.Compositor.CreateColorBrush(theme.Text));
        mark.Offset = new((Width - 14) / 2, Metrics.Height - 6, 0);
        mark.CenterPoint = new(7, 1.5f, 0);
        mark.Opacity = 0;
        Root.Children.InsertAtTop(mark);
        Update();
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
