using System.Collections.Concurrent;
using System.Numerics;
using Windows.UI.Composition;
using WindowsBar.Graphics;
using WindowsBar.Native;

namespace WindowsBar.Bar;

/// <summary>Где открыть: над какой кнопкой и на каком экране. Точка - середина низа, пиксели экрана.</summary>
/// <param name="Instead">Панель, вместо которой встаёт новая. Закроется, когда новая уже на месте.</param>
sealed record Anchor(Screen Screen, float X, float Bottom, BarItem? Owner, float Zoom = 1, GlassPopup? Parent = null, GlassPopup? Instead = null);

/// <summary>Размытая стеклянная панель над баром. Открыта не больше одной, закрывается по клику мимо и Esc.</summary>
abstract class GlassPopup : GlassWindow
{
    static GlassPopup? current; // самая верхняя
    readonly GlassPopup? parent; // панель, поверх которой открыто меню
    GlassPopup? child;
    readonly BarItem? owner;
    readonly nint previous;
    readonly Anchor anchor;
    float shownHeight, drop, turned;
    Vector3 Rest => new(0, drop, 0);
    bool closed;
    int away;

    static readonly List<GlassPopup> Leaving = [];
    const int LeaveMs = 130;
    bool atOnce;

    const nint WatchTimer = 1;
    const int WatchMs = 60, AwayMs = 260;

    /// <summary>Открыта наведением: фокус не брала, закроется, когда мышь уйдёт.</summary>
    public bool Hovering { get; private set; }
    public static bool AnyOpen => current != null;
    public static bool CurrentHovering => current?.Hovering == true;

    protected static Theme Look => Theme.Current;
    protected Island Panel { get; }
    protected Vector2 Size { get; }
    /// <summary>Окно, у которого взяли фокус.</summary>
    protected nint Previous => previous;

    public static bool Showing<T>() where T : GlassPopup => current is T || current?.parent is T;

    protected static T? Top<T>() where T : GlassPopup => current as T;

    public static BarItem? CurrentOwner => current?.owner ?? current?.parent?.owner;

    public static void CloseCurrent() => CloseAbove(null);

    /// <summary>Закрыть всё, что открыто поверх этой панели.</summary>
    protected static void CloseAbove(GlassPopup? keep)
    {
        while (current != null && current != keep) current.Close(true);
    }

    protected GlassPopup(Vector2 size, Anchor at, string title) : base(0, title, BoundsFor(size, at), at.Screen.Scale, lens: false)
    {
        var instead = at.Instead is { closed: false } old && old == current ? old : null;
        if (instead == null) CloseAbove(at.Parent);
        (Size, owner, anchor, parent) = (size, at.Owner, at, at.Parent);
        shownHeight = size.Y;
        previous = instead?.previous ?? Win32.GetForegroundWindow();
        Panel = new Island(size.Y, Look.Panel, Look, Scale, null);
        Panel.SetRect(new(Metrics.ShadowRoom), size);
        Group.Children.InsertAtTop(Panel.Shadow);
        Group.Children.InsertAtTop(Panel.Root);
    }

    protected static Rect BoundsFor(Vector2 size, Anchor at)
    {
        const float room = Metrics.ShadowRoom;
        var s = at.Screen.Scale;
        int w = (int)MathF.Round((size.X + 2 * room) * s), h = (int)MathF.Round((size.Y + 2 * room) * s);
        var edge = (int)((room - Metrics.Gap) * s); // тени можно за край экрана, стеклу нельзя
        var left = Math.Clamp((int)(at.X - w / 2f), at.Screen.Bounds.Left - edge, at.Screen.Bounds.Right - w + edge);
        var end = (int)(at.Bottom + room * s);
        return new() { Left = left, Top = end - h, Right = left + w, Bottom = end };
    }

    /// <param name="calm">Сразу на месте: встаём вместо такой же панели.</param>
    protected void Open(bool focus = true, bool calm = false)
    {
        current = this;
        if (parent != null) parent.child = this;
        Hovering = !focus;
        Group.Opacity = calm ? 1 : 0;
        Group.Offset = Rest + new Vector3(0, calm ? 0 : 8, 0);
        Show();
        if (calm) { Gfx.Commit(); Win32.DwmFlush(); } // старая уходит, только когда новая уже видна
        if (focus) TakeFocus(); else Win32.SetTimer(Hwnd, WatchTimer, WatchMs, 0);
        if (!calm)
        {
            Motion.Offset(Group, Rest);
            Motion.Fade(Group, 1, 120);
        }
        if (anchor.Instead is not { } old) return;
        old.atOnce = true;
        old.Close(false);
    }

    const uint ReadyMessage = 0x8011;
    readonly ConcurrentQueue<Action> ready = [];

    /// <summary>Выполнить в потоке окна. Окно закрыли - не выполнится.</summary>
    protected void Post(Action act)
    {
        ready.Enqueue(act);
        Win32.PostMessageW(Hwnd, ReadyMessage, 0, 0);
    }

    /// <summary>Ответ придёт из чужого потока, показываем его в своём.</summary>
    protected async void Later<T>(Task<T> job, Action<T> show)
    {
        try
        {
            var result = await job.ConfigureAwait(false);
            Post(() => show(result));
        }
        catch (Exception e) { Log.Error(e); }
    }

    /// <summary>Чтобы закрыться по клику мимо и слушать клавиши.</summary>
    protected void TakeFocus()
    {
        Hovering = false;
        Win32.KillTimer(Hwnd, WatchTimer);
        Win32.SetForegroundWindow(Hwnd);
    }

    // Мышь на панели, на своей кнопке или между ними - остаёмся.
    void Watch()
    {
        if (Sys.Demo.On) return; // курсор на видео нарисованный
        Win32.GetCursorPos(out var p);
        Win32.GetWindowRect(Hwnd, out var r);
        var room = (Metrics.ShadowRoom - Metrics.Gap) * Scale;
        var onPanel = p.X > r.Left + room && p.X < r.Right - room && p.Y > r.Top + room && p.Y <= anchor.Bottom + Metrics.Gap * Scale;
        var half = (owner?.Width ?? 0) / 2 * Scale * anchor.Zoom;
        var onOwner = MathF.Abs(p.X - anchor.X) <= half && p.Y > anchor.Bottom && p.Y <= anchor.Bottom + (Metrics.Gap + Metrics.Height) * Scale * anchor.Zoom;
        away = onPanel || onOwner ? 0 : away + WatchMs;
        if (away >= AwayMs) Close(false);
    }

    /// <param name="giveBack">Вернуть фокус окну, у которого панель его взяла.</param>
    protected void Close(bool giveBack)
    {
        if (closed) return;
        closed = true;
        if (current == this) current = parent is { closed: false } ? parent : null;
        if (parent?.child == this) parent.child = null;
        if (giveBack && current == parent && Win32.GetForegroundWindow() == Hwnd) Win32.SetForegroundWindow(previous);
        Dispose();
    }

    /// <summary>Окна уже нет, картинка дорисована: отпустить то, что было на ней видно.</summary>
    protected virtual void Gone() { }

    /// <summary>Уходим так же плавно, как пришли: тускнеем и съезжаем вниз.</summary>
    public override void Dispose()
    {
        if (atOnce || !Motion.Enabled) { End(); return; }
        Leaving.Add(this);
        Motion.Fade(Group, 0, LeaveMs - 20);
        Motion.Glide(Group, Rest + new Vector3(0, 8, 0));
        LeaveAfter(LeaveMs, End);
    }

    void End()
    {
        Leaving.Remove(this);
        Gone();
        base.Dispose();
    }

    /// <summary>Убрать уходящие панели сразу: сейчас будут снимать экран или бар закрывается.</summary>
    public static void Finish()
    {
        foreach (var p in Leaving.ToArray()) p.End();
    }

    protected virtual void Hover(Vector2 p) { }
    protected virtual void Click(Vector2 p) { }
    /// <summary>Подсветка под строкой или кнопкой, сначала невидимая.</summary>
    public static ShapeVisual Mark(Vector2 size, float radius)
    {
        var v = Island.Fill(size, radius, Gfx.Compositor.CreateColorBrush(Look.Hover));
        v.Opacity = 0;
        return v;
    }

    /// <param name="keep">Меню откроется поверх, а сама панель останется.</param>
    protected Anchor PointAt(Vector2 p, bool keep = false)
    {
        Win32.GetWindowRect(Hwnd, out var r);
        return new(anchor.Screen, r.Left + (p.X + Metrics.ShadowRoom) * Scale, r.Top + (p.Y + drop + Metrics.ShadowRoom) * Scale, null, Parent: keep ? this : null);
    }

    /// <summary>Панель растёт вверх от бара, а не в обе стороны от середины.</summary>
    protected bool Grounded { get; init; }

    /// <summary>Сменить видимую высоту. На месте остаётся середина или низ (Grounded), окно не двигается.</summary>
    protected void Resize(float height)
    {
        if (height == shownHeight) return;
        shownHeight = height;
        drop = MathF.Round((Size.Y - height) / (Grounded ? 1 : 2));
        if (current == this) Motion.Offset(Group, Rest);
        Panel.SetRect(new(Metrics.ShadowRoom), new(Size.X, height));
    }

    protected virtual void RightClick(Vector2 p) => Click(p);
    protected virtual void Char(char c) { }
    protected virtual void Key(nint key) { }
    protected virtual void Escape() => Close(true);
    protected virtual void Wheel(int steps) { }

    /// <param name="notches">Щелчки колеса. Тачпад и плавное колесо шлют десятки мелких долей.</param>
    protected virtual void Scroll(float notches)
    {
        if (notches * turned < 0) turned = 0;
        turned += notches;
        var steps = (int)MathF.Round(turned, 3);
        turned -= steps;
        if (steps != 0) Wheel(steps);
    }

    /// <summary>Где мышь, в точках панели.</summary>
    protected Vector2 PointOf(nint l) =>
        new Vector2((short)(l & 0xFFFF), (short)((l >> 16) & 0xFFFF)) / Scale - new Vector2(Metrics.ShadowRoom, Metrics.ShadowRoom + drop);

    Vector2 PointOnScreen(nint l)
    {
        Win32.GetWindowRect(Hwnd, out var r);
        return new Vector2((short)l - r.Left, (short)(l >> 16) - r.Top) / Scale - new Vector2(Metrics.ShadowRoom, Metrics.ShadowRoom + drop);
    }

    protected override nint? OnMessage(uint msg, nint w, nint l)
    {
        var at = PointOf(l);
        switch (msg)
        {
            case 0x06 when (w & 0xFFFF) == 0: // WM_ACTIVATE: кликнули мимо
                if (child != null) return 0; // фокус взяло своё же меню
                var replaced = parent != null && parent.child != this; // фокус взяло окошко, вставшее на наше место
                Close(false);
                if (!replaced && parent != null && l != parent.Hwnd) parent.Close(false);
                return 0;
            case ReadyMessage:
                while (!closed && ready.TryDequeue(out var act)) act();
                return 0;
            case 0x84 when BarHost.IsOverItem((short)l, (short)(l >> 16)) && PointOnScreen(l).Y >= shownHeight:
                return -1; // WM_NCHITTEST: тень лежит на кнопках бара, мышь должна проходить к ним
            case 0x113 when w == WatchTimer: Watch(); return 0;
            case 0x200: Hover(at); return 0;
            case 0x202 or 0x205:
                if (at.X < 0 || at.Y < 0 || at.X >= Size.X || at.Y >= shownHeight) Close(true); // попали в тень
                else if (msg == 0x205) RightClick(at);
                else Click(at);
                return 0;
            case 0x20A: Scroll((short)(w >> 16) / 120f); return 0;
            case 0x102: Char((char)w); return 0; // WM_CHAR
            case 0x100: // WM_KEYDOWN
                if (w == 0x1B) Escape(); else Key(w);
                return 0;
        }
        return null;
    }
}
