using System.Numerics;
using Vortice.DirectWrite;
using Windows.UI.Composition;
using WindowsBar.Graphics;

namespace WindowsBar.Bar;

/// <summary>Строка меню. Без действия - заголовок, без текста - разделитель.</summary>
sealed record MenuItem(string Text, Action? Do = null, bool Checked = false)
{
    public static readonly MenuItem Line = new("");
    public float Height => Do != null ? 34 : Text.Length > 0 ? 26 : 9;
}

sealed class GlassMenu : GlassPopup
{
    const float Inset = 8, Left = 36, Right = 18, MinWidth = 180, MaxText = 280;

    readonly List<(MenuItem Item, float Y)> rows = [];
    readonly ShapeVisual hover;
    int selected = -1;

    public static void Open(List<MenuItem> items, Anchor at)
    {
        CloseAbove(at.Parent);
        var texts = items.ConvertAll(i =>
        {
            var t = new TextVisual(i.Do != null ? 14 : 12, i.Do != null ? FontWeight.Normal : FontWeight.SemiBold, Look.Text, at.Screen.Scale);
            if (i.Text.Length > 0) t.Set(i.Text, MaxText);
            if (i.Do == null) t.Root.Opacity = 0.65f;
            return t;
        });
        var size = new Vector2(MathF.Max(MinWidth, MathF.Ceiling(texts.Max(t => t.Size.X)) + Left + Right), items.Sum(i => i.Height) + 2 * Inset);
        new GlassMenu(items, texts, size, at).Open();
    }

    GlassMenu(List<MenuItem> items, List<TextVisual> texts, Vector2 size, Anchor at) : base(size, at, "Бар: меню")
    {
        var c = Gfx.Compositor;
        var content = Panel.Content.Children;
        hover = Mark(new(size.X - 2 * Inset, 34), Metrics.Radius - Inset);
        content.InsertAtTop(hover);

        var y = Inset;
        for (var i = 0; i < items.Count; i++)
        {
            var item = items[i];
            rows.Add((item, y));
            if (item.Text.Length == 0)
            {
                var line = c.CreateSpriteVisual();
                line.Brush = c.CreateColorBrush(Look.Hover);
                line.Size = new(size.X - 2 * Right, 1);
                line.Offset = new(Right, y + 4, 0);
                content.InsertAtTop(line);
            }
            else
            {
                texts[i].Place(item.Do != null ? Left : Right, y + (item.Height - texts[i].Size.Y) / 2);
                content.InsertAtTop(texts[i].Root);
            }
            if (item.Checked)
            {
                var mark = new TextVisual(12, FontWeight.Normal, Look.Text, Scale, icon: true);
                mark.Set("\uE73E");
                mark.Place(Right, y + (item.Height - mark.Size.Y) / 2);
                content.InsertAtTop(mark.Root);
            }
            y += item.Height;
        }
    }

    int RowAt(Vector2 p) => p.X < 0 || p.X >= Size.X ? -1
        : rows.FindIndex(r => r.Item.Do != null && p.Y >= r.Y && p.Y < r.Y + r.Item.Height);

    void Select(int i)
    {
        if (i == selected) return;
        if (i >= 0) hover.Offset = new(Inset, rows[i].Y, 0);
        Motion.Fade(hover, i >= 0 ? 1 : 0, 80);
        selected = i;
    }

    void Step(int by)
    {
        if (!rows.Exists(r => r.Item.Do != null)) return;
        var i = selected < 0 && by < 0 ? 0 : selected;
        do i = (i + by + rows.Count) % rows.Count; while (rows[i].Item.Do == null);
        Select(i);
    }

    void Run(int i)
    {
        if (i < 0) return; // заголовок или разделитель
        rows[i].Item.Do?.Invoke(); // пока фокус у меню, Windows разрешает вывести вперёд другое окно
        Close(true);
    }

    protected override void Hover(Vector2 p) => Select(RowAt(p));
    protected override void Click(Vector2 p) => Run(RowAt(p));

    protected override void Key(nint key)
    {
        if (key == 0x26) Step(-1);
        else if (key == 0x28) Step(1);
        else if (key == 0x0D) Run(selected);
    }
}
