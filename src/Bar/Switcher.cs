using System.Numerics;
using WindowsBar.Apps;
using WindowsBar.Graphics;
using WindowsBar.Native;

namespace WindowsBar.Bar;

/// <summary>Alt+Tab: живые картинки окон на стекле. Быстрое нажатие переключает сразу, без показа.</summary>
sealed class Switcher : GlassWindow
{
    static readonly Vector2 Picture = new(236, 140);
    const nint ShowTimer = 1, WatchTimer = 2;
    const int ShowMs = 110;

    static Switcher? current;
    readonly AppList apps;
    readonly List<nint> windows;
    readonly WindowCards cards;
    readonly Vector2 size;
    int selected;
    Point mouse;

    public static void Do(KeyCommand command, AppList apps)
    {
        if (current == null)
        {
            if (command is not (KeyCommand.Next or KeyCommand.Back)) return;
            GlassPopup.CloseCurrent();
            var windows = apps.Recent();
            if (windows.Count == 0) { SystemKeys.Release(); return; }
            var screens = Screen.All();
            var front = Screen.FrontMonitor;
            var screen = screens.Find(s => s.Handle == front) ?? screens[0];
            var room = new Vector2(screen.Work.Width, screen.Work.Height) / screen.Scale * 0.92f - new Vector2(2 * WindowCards.Inset);
            var card = WindowCards.CardFor(Picture);
            var fit = Math.Max(1, (int)(room.X / card.X));
            windows = windows.Take(fit * Math.Max(1, (int)(room.Y / card.Y))).ToList();
            current = new(apps, windows, screen, Math.Min(fit, windows.Count));
        }
        current.Take(command);
    }

    Switcher(AppList apps, List<nint> windows, Screen screen, int columns)
        : base(ExNoActivate, "Бар: переключатель", BoundsOn(screen, WindowCards.SizeOf(windows.Count, columns, Picture)), screen.Scale, lens: false)
    {
        (this.apps, this.windows, size) = (apps, windows, WindowCards.SizeOf(windows.Count, columns, Picture));
        cards = new(windows, columns, Picture, crosses: false);
        Win32.GetCursorPos(out mouse);
        Win32.SetTimer(Hwnd, ShowTimer, ShowMs, 0);
        Win32.SetTimer(Hwnd, WatchTimer, 60, 0);
    }

    static Rect BoundsOn(Screen s, Vector2 size)
    {
        int w = (int)((size.X + 2 * Metrics.ShadowRoom) * s.Scale), h = (int)((size.Y + 2 * Metrics.ShadowRoom) * s.Scale);
        int x = (s.Bounds.Left + s.Bounds.Right - w) / 2, y = (s.Bounds.Top + s.Bounds.Bottom - h) / 2;
        return new() { Left = x, Top = y, Right = x + w, Bottom = y + h };
    }

    void Take(KeyCommand command)
    {
        if (command == KeyCommand.Choose) Choose();
        else if (command == KeyCommand.Cancel) Dispose();
        else Select(cards.Step(selected, command));
    }

    void Choose()
    {
        SystemKeys.Release();
        AppActions.Activate(windows[selected]);
        Dispose();
    }

    void Select(int i)
    {
        selected = i;
        cards.Select(i);
    }

    void Build()
    {
        var look = Theme.Current;
        var panel = new Island(size.Y, look.Panel, look, Scale, null);
        panel.SetRect(new(Metrics.ShadowRoom), size);
        Group.Children.InsertAtTop(panel.Shadow);
        Group.Children.InsertAtTop(panel.Root);
        cards.Build(panel.Content.Children, Hwnd, apps, selected, Scale);
        Group.Opacity = 0;
        Show();
        Motion.Fade(Group, 1, 90);
    }

    int At(nint l) =>
        cards.At(new Vector2((short)(l & 0xFFFF), (short)((l >> 16) & 0xFFFF)) / Scale - new Vector2(Metrics.ShadowRoom));

    protected override nint? OnMessage(uint msg, nint w, nint l)
    {
        switch (msg)
        {
            case 0x113 when w == ShowTimer:
                Win32.KillTimer(Hwnd, ShowTimer);
                Build();
                return 0;
            case 0x113: // отпускание Alt могли не увидеть: его забрал запрос прав или блокировка
                if (!SystemKeys.AltHeld && !Sys.Demo.On) Choose();
                return 0;
            case 0x21: return 3; // MOUSEACTIVATE: фокус не берём
            case 0x200:
                Win32.GetCursorPos(out var now);
                if (now.X == mouse.X && now.Y == mouse.Y) return 0; // мышь стоит, это окно открылось под ней
                if (At(l) is >= 0 and var over && over != selected) Select(over);
                return 0;
            case 0x202:
                if (At(l) is >= 0 and var i) { selected = i; Choose(); }
                return 0;
        }
        return null;
    }

    public override void Dispose()
    {
        if (current != this) return;
        current = null;
        SystemKeys.Release();
        cards.Dispose();
        base.Dispose();
    }
}
