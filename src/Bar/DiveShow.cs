using System.Numerics;
using Windows.UI.Composition;
using WindowsBar.Apps;
using WindowsBar.Graphics;
using WindowsBar.Native;

namespace WindowsBar.Bar;

/// <summary>Один полёт окна в стекло или обратно. Над баром летит живая картинка на своём слое, под линзой бара - её копия, поэтому стекло гнёт окно само.</summary>
sealed class DiveShow : GlassWindow
{
    const float Settle = 0.9f; // столько бар ещё качается

    readonly BarWindow bar;
    readonly IslandGroup group;
    readonly BarItem item;
    readonly DivePath path;
    readonly Rect screen, seen; // seen - где окно встанет, без невидимой рамки
    readonly DwmThumbnail picture, sunk;
    readonly ContainerVisual? glass;
    readonly ContainerVisual whole; // копия под стеклом
    readonly ContainerVisual flying;
    readonly SpriteVisual? shade; // системная тень пропадает вместе с окном, поэтому на полёт своя
    const float Shade = 0.4f; // по замеру такая же, как у окна впереди
    const float Near = 0.004f; // до места меньше точки, глаз остатка пути не видит
    readonly InsetClip edge;
    readonly float cut;
    readonly Vector2 full;
    const float Paint = 0.13f; // столько ждём, пока программа себя нарисует: Spotify надо до 0,1
    SpriteVisual? still, stillUnder;
    CompositionDrawingSurface? frozen;
    int landed;
    float p, u, sinceHit = -1, waited, ready;
    bool shown, gone, left;

    public nint Target { get; }
    public bool Down { get; private set; }
    public bool Over { get; private set; }

    DiveShow(nint window, Rect from, Rect seen, BarWindow bar, IslandGroup group, BarItem item, bool down, Rect screen, DwmThumbnail sunk, bool wait)
        : base(ExNoActivate | ExLayered | ExTransparent, "Бар: погружение", screen, 1, lens: false)
    {
        (Target, this.bar, this.group, this.item, Down, this.screen, this.sunk) = (window, bar, group, item, down, screen, sunk);
        var island = bar.PlaceOf(group);
        this.seen = seen;
        path = new(from, island, bar.CenterOf(group, item), Edge.Now);
        full = new(from.Width, from.Height);
        var c = Gfx.Compositor;

        // Слой лежит под баром. Когда окно тонет, слой кончается на кромке стекла.
        Group.Size = new(screen.Width, screen.Height);
        cut = Edge.Now switch { BarEdge.Left => island.Right - screen.Left, BarEdge.Right => screen.Right - island.Left, _ => screen.Bottom - island.Top };
        Group.Clip = edge = c.CreateInsetClip();
        picture = DwmThumbnail.TryCreate(Hwnd, window, from, Gfx.Device) ?? throw new InvalidOperationException("нет картинки окна");
        picture.FitSource();
        // Невидимая рамка на картинке серая и с прямыми углами. Оставляем то, что внутри неё.
        var (inner, at, filled) = (new Vector2(seen.Width, seen.Height), new Vector2(seen.Left - from.Left, seen.Top - from.Top), seen.Width >= screen.Width);
        flying = c.CreateContainerVisual();
        flying.Size = full;
        if (!filled)
        {
            var shadow = c.CreateDropShadow();
            (shadow.BlurRadius, shadow.Offset, shadow.Color) = (56 * bar.Screen.Scale, new(0, 20 * bar.Screen.Scale, 0), Windows.UI.Color.FromArgb(255, 0, 0, 0));
            shade = c.CreateSpriteVisual();
            (shade.Size, shade.Offset, shade.Shadow) = (inner, new(at, 0), shadow);
            flying.Children.InsertAtBottom(shade);
        }
        var cutout = c.CreateContainerVisual();
        cutout.Size = full;
        var shape = Island.Rounded(inner, filled ? 0 : 8 * bar.Screen.Scale);
        shape.Offset = at;
        cutout.Clip = c.CreateGeometricClip(shape);
        cutout.Children.InsertAtTop(picture.Visual);
        flying.Children.InsertAtTop(cutout);
        Group.Children.InsertAtTop(flying);

        sunk.FitSource();
        // Прямо живая картинка, без промежуточных поверхностей: линза рисует всё под собой заново на каждый свой слой.
        whole = c.CreateContainerVisual();
        whole.Size = full;
        // Под линзой хватает прямой обрезки: скруглённая стоила бы лишней поверхности на каждый её слой.
        whole.Clip = c.CreateInsetClip(at.X, at.Y, full.X - at.X - inner.X, full.Y - at.Y - inner.Y);
        whole.Children.InsertAtTop(sunk.Visual);
        glass = bar.UnderGlass;

        u = down ? 0 : DivePath.Start;
        p = down ? 0 : DivePath.Find(u, false);
        Put();
        if (!wait) { Go(); return; }
        if (shade != null) shade.Opacity = Shade / 2; // у окна тень пока своя, но в кадр, когда его уберут, без тени будет мигание
        // Обычно - сразу под окном. Но, убрав окно, Windows в тот же кадр поднимает следующее, и развёрнутое закрыло бы картинку.
        // Поэтому у развёрнутого она лежит сверху, под баром: точка в точку то же самое, и мышь её не замечает.
        Win32.SetWindowPos(Hwnd, filled ? bar.Hwnd : window, 0, 0, 0, 0, 0x0053);
    }

    /// <summary>Полетели.</summary>
    public void Go()
    {
        glass?.Children.InsertAtTop(whole);
        Put();
        Appear();
    }

    /// <returns>null - картинки нет или лететь некуда, сворачиваем обычно.</returns>
    public static DiveShow? Start(nint window, Rect from, Rect seen, BarWindow bar, bool down, bool wait = false)
    {
        if (from.Width < 50 || from.Height < 50 || bar.Find(window) is not var (group, item)) return null;
        if (DwmThumbnail.TryCreate(bar.Hwnd, window, from, Gfx.Device) is not { } sunk) return null;
        try { return new(window, from, seen, bar, group, item, down, bar.Screen.Bounds, sunk, wait); }
        catch (InvalidOperationException) { sunk.Dispose(); return null; }
    }

    /// <summary>Развернуться с того же места. false - настоящее окно уже на экране, нужен новый полёт.</summary>
    public bool Turn(bool down)
    {
        if (shown) return false;
        if (Down == down) return true;
        Thaw();
        landed = 0;
        Down = down;
        if (!down) u = MathF.Min(u, DivePath.Start);
        p = DivePath.Find(u, down);
        sinceHit = -1;
        Put();
        Appear(); // окно утонуло, бар ещё качается: слой уже спрятан
        return true;
    }

    public void Step(float dt)
    {
        dt = MathF.Min(dt, 0.05f);
        if (p < 1)
        {
            var before = u;
            p = MathF.Min(1, p + dt / (Down ? DivePath.DownSeconds : DivePath.UpSeconds));
            u = DivePath.Ease(p, Down);
            if (!Down && u < Near) (p, u) = (1, 0);
            if (Down && before < DivePath.Hit && u >= DivePath.Hit || !Down && before > DivePath.Out && u <= DivePath.Out) sinceHit = 0;
            if (Down && before < 0.93f && u >= 0.93f) item.Pulse();
            Put();
        }
        else if (!Down) Land(dt);
        else Hide();

        if (sinceHit >= 0) sinceHit += dt;
        group.Island.Dip(sinceHit < 0 || sinceHit > Settle ? Vector2.Zero : Edge.Out * (Down ? 3 : -2) * MathF.Sin(MathF.Tau * 2.3f * sinceHit) * MathF.Exp(-6 * sinceHit));
        Over = p >= 1 && (Down || gone) && (sinceHit < 0 || sinceHit > Settle);
    }

    // Программы рисуют себя не сразу: Spotify и WebStorm первые 20-100 мс пустые, и живая картинка показала бы эту пустоту.
    // Поэтому снимаем долетевшую картинку с экрана и держим снимок, пока настоящее окно под ним рисуется.
    void Land(float dt)
    {
        if (gone) return;
        if (++landed < 2) return; // последний кадр полёта должен дойти до экрана
        if (landed == 2) { Freeze(); return; }
        if (!shown) { shown = true; AppActions.Show(Target); Bare(); return; }
        waited += dt;
        if (!Win32.IsIconic(Target)) ready += dt;
        Bare();
        if (ready < Paint && waited < 0.8f) return;
        Group.Opacity = MathF.Max(0, Group.Opacity - dt / 0.06f);
        if (Group.Opacity > 0) return;
        Hide();
        Leave();
        gone = true;
    }

    // У настоящего окна своя тень, вдвоём они темнее.
    void Bare()
    {
        if (shade != null && !Win32.IsIconic(Target)) shade.Opacity = 0;
    }

    // Под стеклом уже настоящее окно, оно выглядит так же.
    void Leave()
    {
        if (left) return;
        left = true;
        if (stillUnder != null) glass?.Children.Remove(stillUnder);
        stillUnder = null;
        if (whole.Parent != null) glass?.Children.Remove(whole);
    }

    void Freeze()
    {
        // Со своего слоя снимок чище: на нём нет бара, и он годится под стекло.
        var clean = ScreenPixels.Read(Hwnd, screen.Width, screen.Height);
        if ((clean ?? ScreenPixels.Read(screen)) is not { } pixels) return;
        frozen = Gfx.FromPixels(pixels, screen.Width, screen.Height);
        still = Sheet(Vector2.Zero);
        Group.Children.InsertAtTop(still);
        if (clean == null || glass == null) return;
        stillUnder = Sheet(new(screen.Left, screen.Top));
        glass.Children.InsertAtTop(stillUnder);

        SpriteVisual Sheet(Vector2 at)
        {
            var v = Gfx.Compositor.CreateSpriteVisual();
            v.Size = new(screen.Width, screen.Height);
            v.Offset = new(at, 0);
            v.Brush = Gfx.Compositor.CreateSurfaceBrush(frozen);
            // Снимок чёрный там, где слой прозрачный. Оставляем только само окно, иначе на миг чернеет весь рабочий стол.
            var shape = Island.Rounded(new(seen.Width, seen.Height), seen.Width >= screen.Width ? 0 : 8 * bar.Screen.Scale);
            shape.Offset = new(seen.Left - screen.Left, seen.Top - screen.Top);
            v.Clip = Gfx.Compositor.CreateGeometricClip(shape);
            return v;
        }
    }

    void Thaw()
    {
        if (still != null) Group.Children.Remove(still);
        if (stillUnder != null) glass?.Children.Remove(stillUnder);
        frozen?.Dispose();
        (still, stillUnder, frozen) = (null, null, null);
    }

    // Обычный Show поднял бы слой над баром.
    void Appear() => Win32.SetWindowPos(Hwnd, bar.Hwnd, 0, 0, 0, 0, 0x0053 /* NOSIZE, NOMOVE, NOACTIVATE, SHOWWINDOW */);

    void Put()
    {
        var (x, y, scale, opacity) = path[u];
        var size = full * scale;
        var corner = new Vector2(x, y) - size / 2;
        if (shade != null) shade.Opacity = Shade * MathF.Max(0, 1 - u / DivePath.Brink);
        flying.Scale = new(scale, scale, 1);
        flying.Offset = new(corner - new Vector2(screen.Left, screen.Top), 0);

        var hidden = u > DivePath.Brink ? cut : 0;
        if (Edge.Now == BarEdge.Left) edge.LeftInset = hidden;
        else if (Edge.Now == BarEdge.Right) edge.RightInset = hidden;
        else edge.BottomInset = hidden;
        whole.Scale = new(scale, scale, 1);
        whole.Offset = new(corner, 0);
        whole.Opacity = opacity;
    }

    public override void Dispose()
    {
        group.Island.Dip(Vector2.Zero);
        Thaw();
        Leave();
        Group.Children.RemoveAll();
        flying.Children.RemoveAll();
        picture.Dispose();
        sunk.Dispose();
        base.Dispose();
    }
}
