using System.Numerics;
using Vortice.DirectWrite;
using Windows.UI.Composition;
using WindowsBar.Graphics;

namespace WindowsBar.Bar;

/// <summary>Настройки бара посреди экрана: слева разделы, справа строки. Tab - раздел, стрелки и пробел - строки.</summary>
sealed class SettingsPanel : SliderPopup
{
    const float Inset = 14, Nav = 168, NavRow = 40, Head = 58, Right = 456;
    const int Rows = 10; // самый длинный раздел - «Обои» на двух мониторах
    static readonly Vector2 Sizes = new(3 * Inset + Nav + Right, Head + Rows * SettingsRow.Height + Inset);

    readonly List<SettingsRow> rows = [];
    readonly ShapeVisual chosen, hover;
    readonly TextVisual title;
    readonly StartButton close;
    ContainerVisual? content;
    int page, selected = -1;

    public BarWindow Bar { get; }

    public static void Open(BarWindow bar)
    {
        CloseCurrent();
        new SettingsPanel(bar, 0, null).Open();
    }

    /// <summary>Бар пересобирают. Открытые настройки остаются, всё прочее закрывается.</summary>
    public static SettingsPanel? Keep()
    {
        if (Top<SettingsPanel>() is { } open) return open;
        CloseCurrent();
        return null;
    }

    /// <summary>Встать заново на то же место: сменились тема, язык или сам бар.</summary>
    public void Renew(BarWindow bar)
    {
        var fresh = new SettingsPanel(bar, page, this);
        fresh.Select(selected);
        fresh.Open(calm: true);
    }

    /// <summary>Посреди экрана, а с обоями - в правом верхнем углу: посередине стоит плашка, которую как раз и настраивают.</summary>
    static Anchor Place(BarWindow bar, int page, GlassPopup? instead)
    {
        var (b, s) = (bar.Screen.Bounds, bar.Screen.Scale);
        const float gap = 12;
        var side = gap + (Edge.Now == BarEdge.Right ? Settings.Current.BarHeight + Settings.Current.BarGap : 0);
        return SettingsPages.ShowsDesktop(page)
            ? new(bar.Screen, b.Right - (side + Sizes.X / 2) * s, b.Top + (gap + Sizes.Y) * s, null, Instead: instead)
            : new(bar.Screen, (b.Left + b.Right) / 2f, (b.Top + b.Bottom + Sizes.Y * s) / 2, null, Instead: instead);
    }

    Glide? glide;

    /// <summary>Отъехать на место нового раздела.</summary>
    void Go()
    {
        var to = BoundsFor(Sizes, Place(Bar, page, null));
        glide?.Dispose();
        glide = new(Hwnd, to, Post);
    }

    public override void Dispose()
    {
        glide?.Dispose();
        base.Dispose();
    }

    SettingsPanel(BarWindow bar, int page, SettingsPanel? instead) : base(Sizes, Place(bar, page, instead), "Бар: настройки")
    {
        Bar = bar;
        var c = Panel.Content.Children;
        hover = Mark(new(Nav, NavRow), 14);
        chosen = Mark(new(Nav, NavRow), 14);
        chosen.Opacity = 1;
        c.InsertAtTop(hover);
        c.InsertAtTop(chosen);
        Write(T("Настройки"), 15, Inset + 12, 0, Head, FontWeight.SemiBold);
        for (var i = 0; i < SettingsPages.All.Length; i++)
        {
            var (name, glyph, _) = SettingsPages.All[i];
            Write(glyph, 16, Inset + 12, Head + i * NavRow, NavRow, icon: true);
            Write(T(name), 14, Inset + 40, Head + i * NavRow, NavRow);
        }
        title = Write("", 15, 0, 0, Head, FontWeight.SemiBold);
        close = new("\uE711", new(Size.X - Inset - StartButton.Size, (Head - StartButton.Size) / 2), Look, Scale);
        c.InsertAtTop(close.Root);
        Turn(page, quick: true);
    }

    TextVisual Write(string s, float size, float x, float y, float height, FontWeight weight = FontWeight.Normal, bool icon = false)
    {
        var t = new TextVisual(size, weight, Look.Text, Scale, icon);
        if (s.Length > 0) t.Set(s, Nav - 40);
        t.Place(x, y + (height - t.Size.Y) / 2);
        Panel.Content.Children.InsertAtTop(t.Root);
        return t;
    }

    void Turn(int to, bool quick = false)
    {
        page = (to + SettingsPages.All.Length) % SettingsPages.All.Length;
        if (content != null) Panel.Content.Children.Remove(content);
        content = Gfx.Compositor.CreateContainerVisual();
        Panel.Content.Children.InsertAtTop(content);
        rows.Clear();
        Sliders.Clear();
        selected = -1;
        var (name, _, fill) = SettingsPages.All[page];
        title.Set(T(name));
        title.Place(2 * Inset + Nav + SettingsRow.Pad, (Head - title.Size.Y) / 2);
        fill(this);
        var at = new Vector3(Inset, Head + page * NavRow, 0);
        if (quick) { chosen.Offset = at; return; }
        Motion.Offset(chosen, at);
        Go();
        content.Opacity = 0;
        Motion.Fade(content, 1, 120);
    }

    /// <summary>Если открыт этот раздел - перечитать.</summary>
    public static void Reread(string name) { if (Top<SettingsPanel>() is { } p && SettingsPages.All[p.page].Name == name) p.Refresh(); }

    /// <summary>Перечитать раздел, выбранная строка остаётся.</summary>
    public void Refresh()
    {
        var was = selected;
        Turn(page, quick: true);
        Select(was);
    }

    Vector2 NextRow => new(2 * Inset + Nav, Head + rows.Count * SettingsRow.Height);

    void Add(SettingsRow row)
    {
        rows.Add(row);
        content!.Children.InsertAtTop(row.Root);
    }

    public void Toggle(string name, string note, Func<bool> get, Action flip) => Add(new ToggleRow(name, note, get, flip, NextRow, Right, Look, Scale));
    public void Choice(string name, string[] options, int now, Action<int> set) => Add(new ChoiceRow(name, options, now, set, NextRow, Right, Look, Scale));
    public void Pick(string name, string note, string[] options, int now, Action<int> set) => Add(new PickRow(name, note, options, now, set, NextRow, Right, Look, Scale));
    public void Link(string name, string note, string glyph, Action go) => Add(new LinkRow(name, note, glyph, go, NextRow, Right, Look, Scale));

    public SliderRow Slide(string name, string unit, int min, int max, int value, int step, Action<int> changed)
    {
        var row = new SliderRow(name, unit, min, max, value, step, changed, NextRow, Right, Look, Scale);
        Add(row);
        content!.Children.InsertAtTop(row.Slider.Root);
        Sliders.Add(row.Slider);
        return row;
    }

    public void Retint() => Panel.Tint(Look.Panel);

    static int NavAt(Vector2 p) =>
        p.X >= Inset && p.X < Inset + Nav && p.Y >= Head && p.Y < Head + SettingsPages.All.Length * NavRow ? (int)((p.Y - Head) / NavRow) : -1;

    void Select(int i)
    {
        if (i == selected || i >= rows.Count) return;
        if (selected >= 0) rows[selected].Light(false);
        selected = i;
        if (i >= 0) rows[i].Light(true);
    }

    protected override void Released() => Settings.Current.Save();

    protected override void Hover(Vector2 p)
    {
        close.Light(close.Has(p));
        var n = NavAt(p);
        if (n >= 0) hover.Offset = new(Inset, Head + n * NavRow, 0);
        hover.Opacity = n >= 0 && n != page ? 0.5f : 0;
        Select(rows.FindIndex(r => r.Has(p)));
    }

    protected override void Click(Vector2 p)
    {
        if (close.Has(p)) { Close(true); return; }
        if (NavAt(p) is >= 0 and var n)
        {
            if (n != page) Turn(n);
            return;
        }
        if (rows.Find(r => r.Has(p)) is { } row) row.Press(p.X - 2 * Inset - Nav);
    }

    protected override void RightClick(Vector2 p) { }

    protected override void Wheel(int steps)
    {
        if (selected >= 0 && rows[selected] is SliderRow s) s.Shift(steps);
    }

    protected override void Key(nint key)
    {
        switch (key)
        {
            case 0x09: Turn(page + (Native.Win32.GetKeyState(0x10) < 0 ? -1 : 1)); break;
            case 0x26 or 0x28: Select(Math.Clamp(selected + (key == 0x26 ? -1 : 1), 0, rows.Count - 1)); break;
            case 0x25 or 0x27 when selected >= 0: rows[selected].Shift(key == 0x25 ? -1 : 1); break;
            case 0x0D or 0x20 when selected >= 0: rows[selected].Press(-1); break;
        }
    }
}
