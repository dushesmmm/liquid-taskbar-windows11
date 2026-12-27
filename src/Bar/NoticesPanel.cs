using System.Numerics;
using Vortice.DirectWrite;
using Windows.UI.Composition;
using WindowsBar.Apps;
using WindowsBar.Graphics;
using WindowsBar.Native;
using WindowsBar.Sys;

namespace WindowsBar.Bar;

/// <summary>Уведомления карточками. Клик открывает программу, крестик убирает карточку, корзина сверху - все. Открывается колокольчиком в быстрых настройках, рядом со стрелкой трея.</summary>
sealed partial class NoticesPanel : GlassPopup
{
    const float Inset = 14, Head = 56, Foot = 42, Gap = 8, Pad = 12, Icon = 20, Cross = 32, Notch = 100;
    const int BodyLines = 4;
    static readonly Dictionary<string, bool> Known = []; // можно ли открыть программу по её имени
    static NoticesPanel? open;

    sealed record Card(Notice Of, float Top, float Height, ShapeVisual Mark, ContainerVisual Root);

    readonly BarWindow bar;
    readonly ContainerVisual strip = Gfx.Compositor.CreateContainerVisual();
    readonly StartButton back, clear;
    readonly BarItem from;
    readonly ShapeVisual footMark;
    readonly TextVisual empty;
    readonly List<Card> cards = [];
    readonly float room;
    List<Notice> shown = [];
    float scroll, full;
    Vector2 mouse = new(-1);

    Notices Source => bar.Services.Notices;

    /// <param name="instead">Быстрые настройки, на месте которых встаём.</param>
    public static void Open(BarWindow bar, BarItem from, GlassPopup instead) => new NoticesPanel(bar, from, instead).Open();

    public static void Refresh() => open?.Fill();

    NoticesPanel(BarWindow bar, BarItem from, GlassPopup instead) : base(QuickPanel.Sizes, bar.AnchorOf(from) with { Instead = instead }, "Бар: уведомления")
    {
        (this.bar, this.from, open) = (bar, from, this);
        room = Size.Y - Head - Foot;
        back = new("\uE72B", new(Inset - 4, (Head - StartButton.Size) / 2), Look, Scale);
        clear = new("\uE74D", new(Size.X - Inset - StartButton.Size + 4, (Head - StartButton.Size) / 2), Look, Scale);
        var name = Write(T("Уведомления"), 16, bold: true);
        name.Place(Inset + StartButton.Size + 6, (Head - name.Size.Y) / 2);
        var view = Gfx.Compositor.CreateContainerVisual();
        (view.Size, view.Offset, view.Clip) = (new(Size.X, room), new(0, Head, 0), Gfx.Compositor.CreateInsetClip());
        view.Children.InsertAtTop(strip);
        footMark = Mark(new(Size.X - 16, Foot - 10), 12);
        footMark.Offset = new(8, Size.Y - Foot + 2, 0);
        var link = Write(T("Настройки уведомлений"), 13, opacity: 0.75f);
        link.Place(Inset + 6, Size.Y - Foot + 2 + (Foot - 10 - link.Size.Y) / 2);
        empty = new(14, FontWeight.Normal, Look.Text, Scale);
        foreach (var v in new Visual[] { view, back.Root, clear.Root, name.Root, footMark, link.Root, empty.Root }) Panel.Content.Children.InsertAtTop(v);
        Fill();
        Source.See();
    }

    TextVisual Write(string s, float size, bool bold = false, float opacity = 1, float wide = 1000, int lines = 1, bool icon = false)
    {
        var t = new TextVisual(size, bold ? FontWeight.SemiBold : FontWeight.Normal, Look.Text, Scale, icon);
        t.Set(s, wide, lines);
        t.Root.Opacity = opacity;
        return t;
    }

    void Fill()
    {
        var now = Source.All;
        clear.Root.IsVisible = now.Count > 0;
        empty.Root.IsVisible = now.Count == 0;
        if (now.Count == 0)
        {
            empty.Set(Source.Allowed ? T("Новых уведомлений нет") : T("Нажми, чтобы разрешить бару их читать"), Size.X - 2 * Inset);
            empty.Place((Size.X - empty.Size.X) / 2, Head + (room - empty.Size.Y) / 2);
        }
        if (now.SequenceEqual(shown)) return;
        shown = now;
        held = moved = null;
        var was = cards.ToDictionary(c => c.Of.Id, c => c.Top);
        strip.Children.RemoveAll();
        cards.Clear();
        full = 0;
        foreach (var n in now)
        {
            var card = Draw(n, full);
            cards.Add(card);
            // Соседи подъезжают на освободившееся место.
            if (was.TryGetValue(n.Id, out var old) && old != full)
            {
                card.Root.Offset = new(Inset, old, 0);
                Motion.Glide(card.Root, new(Inset, full, 0));
            }
            full += card.Height + Gap;
        }
        ScrollTo(scroll);
        Hover(mouse);
    }

    Card Draw(Notice n, float top)
    {
        var wide = Size.X - 2 * Inset;
        var root = Gfx.Compositor.CreateContainerVisual();
        root.Offset = new(Inset, top, 0);
        var pin = new Pin(n.App, @"shell:AppsFolder\" + n.AppId, n.AppId, null);
        var left = Pad;
        if (CanOpen(n))
        {
            var icon = Gfx.Compositor.CreateSpriteVisual();
            (icon.Size, icon.Offset, icon.Brush) = (new(Icon), new(Pad, Pad - 2, 0), Icons.Get(pin, Look, Scale));
            root.Children.InsertAtTop(icon);
            left += Icon + 8;
        }
        var time = Write(n.At.Date == DateTime.Today ? n.At.ToString("t", Lang.Culture) : n.At.ToString("d MMM", Lang.Culture), 12, opacity: 0.7f);
        time.Place(wide - Cross - time.Size.X, Pad);
        var app = Write(n.App, 12, opacity: 0.7f, wide: wide - left - Cross - time.Size.X - 12);
        app.Place(left, Pad);
        var cross = Write("\uE711", 10, opacity: 0.8f, icon: true);
        cross.Place(wide - Cross / 2 - cross.Size.X / 2, Pad + (time.Size.Y - cross.Size.Y) / 2);
        var y = Pad + Icon + 6;
        var title = Write(n.Title, 14, bold: true, wide: wide - 2 * Pad, lines: 2);
        title.Place(Pad, y);
        y += title.Size.Y;
        var parts = new List<TextVisual> { time, app, cross, title };
        if (n.Text.Length > 0)
        {
            var body = Write(n.Text, 13, opacity: 0.85f, wide: wide - 2 * Pad, lines: BodyLines);
            body.Place(Pad, y + 2);
            y += body.Size.Y + 2;
            parts.Add(body);
        }
        var height = MathF.Ceiling(y + Pad);
        var plate = Island.Fill(new(wide, height), 14, Gfx.Compositor.CreateColorBrush(Look.Hover));
        plate.Opacity = 0.6f;
        var mark = Mark(new(wide, height), 14);
        root.Children.InsertAtBottom(mark);
        root.Children.InsertAtBottom(plate);
        foreach (var p in parts) root.Children.InsertAtTop(p.Root);
        strip.Children.InsertAtTop(root);
        return new(n, top, height, mark, root);
    }

    // У сообщений самой Windows («Windows.SystemToast...») программы нет: ни значка, ни окна.
    static bool CanOpen(Notice n)
    {
        if (n.AppId.Length == 0) return false;
        if (!Known.TryGetValue(n.AppId, out var known)) Known[n.AppId] = known = Shell.Icon(@"shell:AppsFolder\" + n.AppId, 16) != null;
        return known;
    }

    void ScrollTo(float y)
    {
        scroll = Math.Clamp(y, 0, MathF.Max(0, full - Gap - room));
        Motion.Glide(strip, new(0, -scroll, 0));
    }

    Card? At(Vector2 p) => p.X < Inset || p.X >= Size.X - Inset || p.Y < Head || p.Y >= Head + room ? null
        : cards.Find(c => p.Y - Head + scroll is var y && y >= c.Top && y < c.Top + c.Height);

    bool OnFoot(Vector2 p) => p.X >= 8 && p.X < Size.X - 8 && p.Y >= Size.Y - Foot && p.Y < Size.Y;

    protected override void Hover(Vector2 p)
    {
        mouse = p;
        var over = At(p);
        foreach (var c in cards) c.Mark.Opacity = c == over ? 1 : 0;
        back.Light(back.Has(p));
        clear.Light(clear.Has(p));
        footMark.Opacity = OnFoot(p) ? 1 : 0;
    }

    protected override void Click(Vector2 p)
    {
        if (back.Has(p)) QuickPanel.Open(bar, from, this);
        else if (cards.Count > 0 && clear.Has(p)) Source.Clear();
        else if (OnFoot(p)) { Shell.Open("ms-settings:notifications"); Close(false); }
        else if (At(p) is { } c)
        {
            if (p.X >= Size.X - Inset - Cross && p.Y - Head + scroll < c.Top + Pad + Icon) Throw(c, 1);
            else if (CanOpen(c.Of)) Go(c.Of);
        }
        else if (!Source.Allowed) Later(Source.Request(), may => { if (!may) Shell.Open("ms-settings:privacy-notifications"); });
    }

    protected override void RightClick(Vector2 p)
    {
        if (At(p) is { } c) GlassMenu.Open([new(T("Убрать"), () => Source.Remove(c.Of))], PointAt(p, keep: true));
    }

    // Окно выводим, пока панель ещё впереди: после закрытия Windows уже не даст.
    void Go(Notice n)
    {
        var entry = bar.Services.Apps.Entries.Find(e => e.Pin.AppId == n.AppId && e.Windows.Count > 0);
        if (entry != null) AppActions.Activate(entry.Windows[0]);
        else Shell.Open(@"shell:AppsFolder\" + n.AppId);
        Source.Remove(n);
        Close(false);
    }

    protected override void Scroll(float notches)
    {
        ScrollTo(scroll - notches * Notch);
        Hover(mouse);
    }

    public override void Dispose()
    {
        if (open == this) open = null;
        base.Dispose();
    }
}
