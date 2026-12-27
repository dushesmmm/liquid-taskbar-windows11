using System.Numerics;
using WindowsBar.Apps;
using WindowsBar.Graphics;
using WindowsBar.Native;

namespace WindowsBar.Bar;

/// <summary>Win+Tab: все окна крупно, остаётся на экране, пока не выберешь. Крестик, средний клик и Delete закрывают окно.</summary>
sealed class TaskView : GlassPopup
{
    const float Widest = 400, Narrowest = 170, Shape = 0.6f;
    static TaskView? open;
    readonly AppList apps;
    readonly List<nint> windows;
    readonly WindowCards cards;
    readonly Screen screen;
    int selected;
    Vector2? mouse;

    public static void Toggle(AppList apps)
    {
        if (open != null) { CloseCurrent(); return; }
        CloseCurrent();
        var screens = Screen.All();
        var front = Screen.FrontMonitor;
        Show(apps, screens.Find(s => s.Handle == front) ?? screens[0], apps.Recent(), 0, null);
    }

    /// <summary>Окон стало больше или меньше.</summary>
    public static void Refresh()
    {
        if (open is not { } v) return;
        var now = v.apps.Recent();
        if (now.Count == v.windows.Count && now.TrueForAll(v.windows.Contains)) return;
        // Порядок держим прежний, новые в конец: карточки не должны прыгать под мышью.
        var same = v.windows.Where(now.Contains).ToList();
        same.AddRange(now.Except(same));
        if (same.Count == 0) CloseCurrent();
        else Show(v.apps, v.screen, same, Math.Min(v.selected, same.Count - 1), v);
    }

    static void Show(AppList apps, Screen s, List<nint> windows, int selected, TaskView? instead)
    {
        if (windows.Count == 0) return;
        var room = new Vector2(s.Work.Width, s.Work.Height) / s.Scale * 0.94f;
        // Самые крупные картинки, при которых всё помещается.
        var (columns, wide) = (1, 0f);
        for (var c = 1; c <= windows.Count; c++)
        {
            var rows = (windows.Count + c - 1) / c;
            var chrome = WindowCards.CardFor(default);
            var fit = MathF.Min((room.X - 2 * WindowCards.Inset) / c - chrome.X, ((room.Y - 2 * WindowCards.Inset) / rows - chrome.Y) / Shape);
            if (MathF.Min(fit, Widest) > wide) (columns, wide) = (c, MathF.Min(fit, Widest));
        }
        if (wide < Narrowest) // окон слишком много: берём недавние
        {
            var card = WindowCards.CardFor(new(Narrowest, Narrowest * Shape));
            columns = Math.Max(1, (int)((room.X - 2 * WindowCards.Inset) / card.X));
            windows = windows.Take(columns * Math.Max(1, (int)((room.Y - 2 * WindowCards.Inset) / card.Y))).ToList();
            (wide, selected) = (Narrowest, Math.Min(selected, windows.Count - 1));
        }
        var picture = new Vector2(MathF.Floor(wide), MathF.Floor(wide * Shape));
        var size = WindowCards.SizeOf(windows.Count, columns, picture);
        var at = new Anchor(s, (s.Work.Left + s.Work.Right) / 2f, (s.Work.Top + s.Work.Bottom) / 2f + size.Y / 2 * s.Scale, null, Instead: instead);
        new TaskView(apps, windows, new(windows, columns, picture, crosses: true), s, selected, size, at).Open();
    }

    TaskView(AppList apps, List<nint> windows, WindowCards cards, Screen screen, int selected, Vector2 size, Anchor at) : base(size, at, "Бар: все окна")
    {
        (this.apps, this.windows, this.cards, this.screen, this.selected) = (apps, windows, cards, screen, selected);
        cards.Build(Panel.Content.Children, Hwnd, apps, selected, Scale);
        open = this;
    }

    void Select(int i)
    {
        if (i < 0 || i == selected) return;
        selected = i;
        cards.Select(i);
    }

    void Choose(int i)
    {
        if (i < 0) return;
        AppActions.Activate(windows[i]); // до закрытия: пока фокус у нас, Windows это разрешает
        Close(false);
    }

    protected override void Hover(Vector2 p)
    {
        // Первое сообщение приходит, даже если мышь стоит: окно открылось под ней.
        if (mouse is { } was && Vector2.Distance(was, p) > 1) Select(cards.At(p));
        mouse = p;
    }

    protected override void Click(Vector2 p)
    {
        if (cards.At(p) is not (>= 0 and var i)) return;
        if (cards.OnCross(p, i)) AppActions.Close(windows[i]);
        else Choose(i);
    }

    protected override void RightClick(Vector2 p) { }

    protected override void Key(nint key)
    {
        var shift = SystemKeys.ShiftHeld;
        if (key == 0x0D) Choose(selected);
        else if (key == 0x2E) AppActions.Close(windows[selected]);
        else if (key switch { 0x25 => KeyCommand.Left, 0x26 => KeyCommand.Up, 0x27 => KeyCommand.Right, 0x28 => KeyCommand.Down,
            0x09 => shift ? KeyCommand.Back : KeyCommand.Next, _ => (KeyCommand?)null } is { } to) Select(cards.Step(selected, to));
    }

    protected override nint? OnMessage(uint msg, nint w, nint l)
    {
        if (msg != 0x208 /* MBUTTONUP */) return base.OnMessage(msg, w, l);
        if (cards.At(PointOf(l)) is >= 0 and var i) AppActions.Close(windows[i]);
        return 0;
    }

    public override void Dispose()
    {
        if (open == this) open = null;
        base.Dispose();
    }

    protected override void Gone() => cards.Dispose();
}
