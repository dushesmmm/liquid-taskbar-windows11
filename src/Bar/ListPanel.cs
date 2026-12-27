using System.Numerics;
using Vortice.DirectWrite;
using Windows.UI.Composition;
using WindowsBar.Graphics;

namespace WindowsBar.Bar;

/// <summary>Строка списка. Icon - цветной значок вместо Glyph, Dots - справа три точки, открывают Menu. Pin - справа булавка, Pinned - уже закреплена. Input - вместо подписей поле ввода, его рисует сам список.</summary>
sealed record ListRow(string Glyph, string Title, string Note = "", bool On = false, Action? Do = null, Action<Anchor>? Menu = null, bool Input = false,
    (CompositionBrush Brush, Vector2 Size)? Picture = null, Action? Pin = null, bool Pinned = false, CompositionBrush? Icon = null, bool Dots = false)
{
    public const float PictureWide = 72, PictureHigh = 40, PinWide = 40;
    public bool Looks(ListRow o) => (Glyph, Title, Note, On, Input, Picture, Pinned, Icon, Dots) == (o.Glyph, o.Title, o.Note, o.On, o.Input, o.Picture, o.Pinned, o.Icon, o.Dots);
}

/// <summary>Список: сверху назад и своя кнопка, строки с прокруткой, внизу ссылка в «Параметры».</summary>
abstract class ListPanel : GlassPopup
{
    protected const float Inset = 14, Row = 50;
    const float Notch = 2 * Row; // прокрутка за щелчок колеса
    const float Head = 56, FootH = 42, Side = 8;
    readonly ContainerVisual view = Gfx.Compositor.CreateContainerVisual(), strip = Gfx.Compositor.CreateContainerVisual();
    readonly ContainerVisual lines = Gfx.Compositor.CreateContainerVisual();
    readonly ShapeVisual mark, footMark;
    readonly StartButton? back;
    readonly StartButton right;
    readonly float room;
    List<ListRow> rows = [];
    int selected = -1;
    float scroll;
    Vector2? mouse;

    protected static float RowWidth => QuickPanel.Sizes.X - 2 * Side;

    /// <param name="button">Значок кнопки справа сверху.</param>
    protected ListPanel(string title, string more, Anchor at, string button = "\uE72C", bool back = true) : base(QuickPanel.Sizes, at, "Бар: " + title)
    {
        room = Size.Y - Head - FootH;
        if (back) this.back = new("\uE72B", new(Inset - 4, (Head - StartButton.Size) / 2), Look, Scale);
        right = new(button, new(Size.X - Inset - StartButton.Size + 4, (Head - StartButton.Size) / 2), Look, Scale);
        var name = new TextVisual(16, FontWeight.SemiBold, Look.Text, Scale);
        name.Set(T(title));
        name.Place(back ? Inset + StartButton.Size + 6 : Inset + 6, (Head - name.Size.Y) / 2);

        view.Size = new(Size.X, room);
        view.Offset = new(0, Head, 0);
        view.Clip = Gfx.Compositor.CreateInsetClip();
        mark = Mark(new(RowWidth, Row), 14);
        strip.Children.InsertAtTop(mark);
        strip.Children.InsertAtTop(lines);
        view.Children.InsertAtTop(strip);

        footMark = Mark(new(RowWidth, FootH - 10), 12);
        footMark.Offset = new(Side, Size.Y - FootH + 2, 0);
        var link = new TextVisual(13, FontWeight.Normal, Look.Text, Scale);
        link.Set(T(more));
        link.Root.Opacity = 0.75f;
        link.Place(Inset + 6, Size.Y - FootH + 2 + (FootH - 10 - link.Size.Y) / 2);
        foreach (var v in new Visual[] { view, right.Root, name.Root, footMark, link.Root }) Panel.Content.Children.InsertAtTop(v);
        if (this.back != null) Panel.Content.Children.InsertAtTop(this.back.Root);
    }

    protected abstract void Refresh();
    protected virtual void Back() { }
    /// <summary>Кнопка справа сверху.</summary>
    protected virtual void RightButton(Anchor at) => Refresh();
    /// <summary>Ссылка внизу.</summary>
    protected abstract void More();
    protected virtual void DrawInput(ContainerVisual row) { }

    protected void Show(List<ListRow> now)
    {
        var same = now.Count == rows.Count && !now.Exists(r => r.Input) && now.Zip(rows).All(p => p.First.Looks(p.Second));
        rows = now;
        if (same) return;
        lines.Children.RemoveAll();
        for (var i = 0; i < rows.Count; i++) lines.Children.InsertAtTop(Draw(rows[i], i));
        ScrollTo(scroll);
        Select(Math.Min(selected, rows.Count - 1));
    }

    ContainerVisual Draw(ListRow r, int i)
    {
        var v = Gfx.Compositor.CreateContainerVisual();
        v.Offset = new(Side, i * Row, 0);
        if (r.Input) { DrawInput(v); return v; }
        TextVisual Write(string s, float size, bool bold = false, bool icon = false, float opacity = 1)
        {
            var t = new TextVisual(size, bold ? FontWeight.SemiBold : FontWeight.Normal, Look.Text, Scale, icon);
            t.Set(s, RowWidth - (r.Picture != null ? 24 + ListRow.PictureWide : 52) - (r.Pin != null ? ListRow.PinWide : 34) - (r.Dots ? ListRow.PinWide : 0));
            t.Root.Opacity = opacity;
            v.Children.InsertAtTop(t.Root);
            return t;
        }
        var x = r.Glyph.Length > 0 || r.Icon != null ? 52f : 12;
        if (r.Picture is var (brush, full))
        {
            var size = full * MathF.Min(ListRow.PictureWide / full.X, ListRow.PictureHigh / full.Y);
            var p = Gfx.Compositor.CreateSpriteVisual();
            (p.Brush, p.Size) = (brush, size);
            p.Clip = Gfx.Compositor.CreateGeometricClip(Island.Rounded(size, 6));
            p.Offset = new(12 + (ListRow.PictureWide - size.X) / 2, (Row - size.Y) / 2, 0);
            v.Children.InsertAtTop(p);
            x = 12 + ListRow.PictureWide + 12;
        }
        else if (r.Icon != null)
        {
            var p = Gfx.Compositor.CreateSpriteVisual();
            (p.Brush, p.Size, p.Offset) = (r.Icon, new(26), new(14, (Row - 26) / 2, 0));
            v.Children.InsertAtTop(p);
        }
        else foreach (var (layer, opacity) in new[] { (Sys.Network.Ghost(r.Glyph), 0.3f), (r.Glyph, 1f) })
        {
            if (string.IsNullOrEmpty(layer)) continue;
            var g = Write(layer, 18, icon: true, opacity: opacity);
            g.Place(27 - g.Size.X / 2, (Row - g.Size.Y) / 2);
        }
        var t = Write(r.Title, 14, bold: r.On);
        var top = (Row - t.Size.Y) / 2;
        if (r.Note.Length > 0)
        {
            var n = Write(r.Note, 11, opacity: 0.7f);
            top = (Row - t.Size.Y - n.Size.Y) / 2;
            n.Place(x, top + t.Size.Y);
        }
        t.Place(x, top);
        if (r.Pin != null)
        {
            var pin = Write(r.Pinned ? "\uE842" : "\uE718", 14, icon: true, opacity: r.Pinned ? 1 : 0.4f);
            pin.Place(RowWidth - ListRow.PinWide / 2 - pin.Middle.X, Row / 2 - pin.Middle.Y);
        }
        if (r.Dots)
        {
            var dots = Write("\uE712", 14, icon: true, opacity: 0.7f);
            dots.Place(RowWidth - ListRow.PinWide / 2 - dots.Middle.X, Row / 2 - dots.Middle.Y);
        }
        if (r.On)
        {
            var ok = Write("\uE73E", 14, icon: true);
            ok.Place(RowWidth - (r.Dots ? ListRow.PinWide + 6 : 16) - ok.Size.X, (Row - ok.Size.Y) / 2);
        }
        return v;
    }

    protected void ScrollTo(float y)
    {
        scroll = Math.Clamp(y, 0, MathF.Max(0, rows.Count * Row - room));
        Motion.Glide(strip, new(0, -scroll, 0));
    }

    /// <summary>Прокрутить так, чтобы строку и следующую было видно.</summary>
    protected void Reveal(int i) => ScrollTo(Math.Clamp(scroll, (i + 2) * Row - room, i * Row));

    int RowAt(Vector2 p)
    {
        if (p.X < Side || p.X >= Size.X - Side || p.Y < Head || p.Y >= Head + room) return -1;
        var i = (int)((p.Y - Head + scroll) / Row);
        return i < rows.Count ? i : -1;
    }

    bool OnFoot(Vector2 p) => p.X >= Side && p.X < Size.X - Side && p.Y >= Size.Y - FootH && p.Y < Size.Y;

    protected void SelectFirst()
    {
        ScrollTo(0);
        Select(0);
    }

    protected void Select(int i)
    {
        if (i >= 0 && (i >= rows.Count || rows[i].Input || rows[i].Do == null)) i = -1;
        if (i >= 0) mark.Offset = new(Side, i * Row, 0);
        mark.Opacity = i >= 0 ? 1 : 0;
        selected = i;
    }

    protected override void Hover(Vector2 p)
    {
        mouse = p;
        Select(RowAt(p));
        back?.Light(back.Has(p));
        right.Light(right.Has(p));
        footMark.Opacity = OnFoot(p) ? 1 : 0;
    }

    protected override void Click(Vector2 p)
    {
        if (back?.Has(p) == true) Back();
        else if (right.Has(p)) RightButton(PointAt(right.Middle, keep: true));
        else if (OnFoot(p)) More();
        else if (RowAt(p) is >= 0 and var i)
        {
            if (rows[i].Input) ClickInput(p.X - Side);
            else if (rows[i].Pin is { } pin && p.X - Side >= RowWidth - ListRow.PinWide) pin();
            else if (rows[i].Dots && p.X - Side >= RowWidth - ListRow.PinWide) OpenMenu(i);
            else rows[i].Do?.Invoke();
        }
    }

    /// <param name="x">От левого края строки.</param>
    protected virtual void ClickInput(float x) { }

    protected override void RightClick(Vector2 p)
    {
        if (RowAt(p) is >= 0 and var i) OpenMenu(i);
    }

    /// <summary>Меню строки поверх списка.</summary>
    protected void OpenMenu(int i) => rows[i].Menu?.Invoke(PointAt(new(Size.X / 2, Head + i * Row - scroll + 6), keep: true));

    protected void OpenMenu(string title)
    {
        if (rows.FindIndex(r => r.Title == title) is >= 0 and var i) OpenMenu(i);
    }

    protected override void Scroll(float notches)
    {
        ScrollTo(scroll - notches * Notch);
        if (mouse is { } p) Select(RowAt(p)); // строка под курсором сменилась, хотя мышь стоит
    }

    protected override void Key(nint key)
    {
        if (key == 0x0D && selected >= 0) rows[selected].Do?.Invoke();
        if (key is not (0x26 or 0x28)) return;
        var by = key == 0x26 ? -1 : 1;
        for (var i = selected + by; i >= 0 && i < rows.Count; i += by)
        {
            if (rows[i].Input || rows[i].Do == null) continue;
            Select(i);
            Reveal(i);
            return;
        }
    }
}
