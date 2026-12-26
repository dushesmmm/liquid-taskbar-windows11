using System.Diagnostics;
using System.Numerics;
using System.Runtime.InteropServices;
using Windows.UI.Composition.Desktop;
using WindowsBar.Bar;
using WindowsBar.Graphics;
using WindowsBar.Native;
using WindowsBar.Sys;

namespace WindowsBar.Wallpaper;

/// <summary>Живые обои на главном мониторе: окно под значками рабочего стола. Живут отдельным процессом: упадут - бар останется.</summary>
sealed class Wall : Window
{
    const int SlowTimer = 2, SlowMs = 1000, CoverPixels = 256;
    const uint TrackChanged = 0x8001, LookChanged = 0x8002, Leave = 0x8003, FrameDue = 0x8004, Timer = 0x113, Destroyed = 0x2;
    const float Loop = 9000; // дальше у шейдеров кончается точность, время идёт обратно

    readonly DesktopWindowTarget target;
    readonly Rect place;
    readonly float unit;
    readonly Canvas canvas;
    readonly Plate plate;
    readonly Player player;
    readonly Pulse pulse;
    readonly Palette palette = new();
    readonly Spectrum spectrum = new(48);
    // Слабой видеокарте фон считаем мельче и реже: он плавный, разницу почти не видно.
    readonly bool light = Light;
    readonly WallMotion motion = Settings.Current.WallMotion;
    static bool Light => Gfx.Weak; // «Лёгкое стекло» - про бар, обоям своё «Движение»
    readonly float seed = Random.Shared.Next(1, 40);
    float time = 12, bass, mid, high, round;
    Vector2 size;
    long last;
    bool moving, covered, timed;
    int bare; // секунд ждём обложку
    static bool leaving, asked; // asked - встаём заново по просьбе, а не из-за сбоя

    [DllImport("user32.dll")] static extern bool IsWindow(nint h);
    [DllImport("user32.dll")] static extern nint SendMessageTimeoutW(nint h, uint m, nint w, nint l, uint flags, uint ms, out nint result);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern nint FindWindowExW(nint parent, nint after, string cls, string? title);

    /// <summary>Работает, пока не попросят выйти. Перезапустился проводник, сменилось разрешение, сбросилась видеокарта - встаёт заново.</summary>
    public static int Run()
    {
        using var single = new Mutex(true, WallLink.Single, out var first);
        if (!first) return 1;
        Settings.Load();
        Motion.Refresh();
        Gfx.WarmFonts();
        Gfx.Init(false);
        // Таймер потока, а не окна: проводник, падая, уносит окно молча, и будить цикл больше некому.
        Win32.SetTimer(0, 0, SlowMs, 0);
        for (var tries = 0; !leaving && tries < 60;)
        {
            var desktop = Behind();
            if (desktop == 0 || Primary() is not { } screen) { tries++; Thread.Sleep(1000); continue; }
            var started = Environment.TickCount64;
            using (var wall = new Wall(desktop, screen))
            {
                Gfx.Commit();
                while (Win32.GetMessageW(out var m, 0, 0, 0) > 0 && IsWindow(wall.Hwnd))
                {
                    Win32.TranslateMessage(ref m);
                    Win32.DispatchMessageW(ref m);
                    Gfx.Commit();
                }
            }
            // Падает сразу после старта - не долбим рабочий стол без конца.
            tries = !asked && Environment.TickCount64 - started < 10_000 ? tries + 10 : 0;
            asked = false;
            if (!leaving) Thread.Sleep(500);
        }
        return 0;
    }

    static Screen? Primary() => Screen.All().Find(s => s.Bounds is { Left: 0, Top: 0 });

    /// <summary>Слой между картинкой рабочего стола и значками. Проводник создаёт его по просьбе, это сообщение шлют все программы с живыми обоями.</summary>
    static nint Behind()
    {
        if (Demo.On && Demo.Wall != 0) return Demo.Wall;
        var desktop = Win32.FindWindowW("Progman", null);
        if (desktop == 0) return 0;
        if (FindWindowExW(desktop, 0, "WorkerW", null) is var ready and not 0) return ready;
        SendMessageTimeoutW(desktop, 0x052C, 0xD, 1, 0, 1000, out _);
        return FindWindowExW(desktop, 0, "WorkerW", null);
    }

    Wall(nint parent, Screen screen) : base(ExNoRedirect | ExNoActivate, "WindowsBar.Wallpaper", parent)
    {
        place = screen.Bounds;
        unit = place.Height / 1080f;
        Win32.GetWindowRect(parent, out var p);
        Win32.SetWindowPos(Hwnd, 0, place.Left - p.Left, place.Top - p.Top, place.Width, place.Height, 0x0010 /* NOACTIVATE */);

        var c = Gfx.Compositor;
        c.Interop<ICompositorDesktopInterop>().CreateDesktopWindowTarget(Hwnd, false, out var raw);
        target = DesktopWindowTarget.FromAbi(raw);
        Marshal.Release(raw);
        var root = c.CreateContainerVisual();
        target.Root = root;
        var screenSize = new Vector2(place.Width, place.Height);
        canvas = new(place.Width, place.Height);
        var sheet = c.CreateSpriteVisual();
        (sheet.Brush, sheet.Size) = (canvas.Brush, screenSize);
        plate = new(screenSize, unit);
        root.Children.InsertAtTop(sheet);
        root.Children.InsertAtTop(plate.Root);

        pulse = new(() => Win32.PostMessageW(Hwnd, FrameDue, 0, 0));
        player = new(() => Win32.PostMessageW(Hwnd, TrackChanged, 0, 0), CoverPixels);
        Arrange();
        (size, round) = (plate.Size, plate.Round);
        Frame();
        Show();
        WallLink.Listen(() => Win32.PostMessageW(Hwnd, LookChanged, 0, 0), () => Win32.PostMessageW(Hwnd, Leave, 0, 0));
        Win32.SetTimer(Hwnd, SlowTimer, SlowMs, 0);
    }

    protected override nint? OnMessage(uint msg, nint w, nint l)
    {
        switch (msg)
        {
            case FrameDue:
                if (moving) Frame();
                pulse.Done();
                break;
            case Timer when w == SlowTimer: Second(); break;
            case TrackChanged: Arrange(); break;
            case LookChanged:
                Settings.Load();
                if (Light != light || Settings.Current.WallMotion != motion) { asked = true; Win32.PostQuitMessage(0); } // холст другого размера, проще встать заново
                else Arrange();
                break;
            case Leave:
                leaving = true;
                Win32.PostQuitMessage(0);
                break;
            case Destroyed: Win32.PostQuitMessage(0); break; // проводник перезапустился и унёс окно с собой
            default: return null;
        }
        return 0;
    }

    void Second()
    {
        if (Primary()?.Bounds is not { } b || b.Width != place.Width || b.Height != place.Height) { Win32.PostQuitMessage(0); return; }
        plate.Tick(DateTime.Now);
        if (bare > 0 && --bare == 0)
        {
            palette.Flow(Palette.Of(Name(player.Track)));
            Lay(); // запасная картинка - в новых цветах
        }
        // Длину песни плеер часто говорит позже названия.
        if (player.Length > 0 != timed) Arrange();
        covered = Covered();
        if (Still && !covered) plate.Step(spectrum.Levels, player.Position, player.Length); // время идёт и без кадров
        if (covered) Rest();
        else Wake();
    }

    static string Name(Track? t) => t == null ? "" : t.Title + "\n" + t.Artist;

    void Arrange()
    {
        var (s, t) = (Settings.Current, player.Track);
        timed = player.Length > 0;
        var scene = s.WallScene == WallScene.Auto ? Pick(t) : s.WallScene;
        var (detail, rate) = WallCost.Of(scene, motion, light);
        canvas.Use(scene, s.WallGlass, detail);
        pulse.Rate = Demo.On ? 1000 : rate; // в съёмке - каждая развёртка: 48 кадров обоев в записи на 60 дрожат
        bare = 0;
        if (t == null) palette.Flow(Palette.Calm());
        else if (t.Cover is { } cover) palette.Flow(Palette.Of(cover, CoverPixels));
        else bare = s.FindCovers ? 4 : 2; // обложка приходит чуть позже названия, цвет зря не дёргаем
        Lay();
        if (!covered) Wake();
    }

    void Lay()
    {
        var s = Settings.Current;
        // Столбикам нужны кадры, без движения вместо них время.
        plate.Show(s.WallPlate, Still && s.WallTrack == WallTrack.Bars ? WallTrack.Time : s.WallTrack, player.Track, CoverPixels, palette.Next, player.Length);
        plate.Step(spectrum.Levels, player.Position, player.Length);
    }

    // Одной и той же песне всегда достаётся один и тот же фон.
    static WallScene Pick(Track? t)
    {
        var sum = 0;
        foreach (var ch in Name(t)) sum = unchecked(sum * 31 + ch);
        return (WallScene)((sum & 0xFFFFFF) % (int)WallScene.Auto);
    }

    bool Still => motion == WallMotion.Still;
    bool Playing => player.Track is { Playing: true } && !Still;

    bool Drifts => Playing || !Still && Settings.Current.WallIdle;

    // Кадры нужны, пока играет музыка или что-то ещё не доехало до места.
    bool Busy => Drifts || palette.Moving || canvas.Mixing || bass + mid + high > 0.02f || Vector2.Distance(size, plate.Size) > 0.3f;

    void Wake()
    {
        if (moving) return;
        if (!Busy) return;
        moving = true;
        last = 0;
        pulse.Start();
    }

    // Двигаться нечему или обои закрыты окном - кадров нет, и видеокарта свободна.
    void Rest()
    {
        if (!moving) return;
        moving = false;
        pulse.Stop();
        spectrum.Close();
    }

    void Frame()
    {
        var now = Stopwatch.GetTimestamp();
        var dt = last == 0 ? 0.02f : MathF.Min(0.1f, (float)Stopwatch.GetElapsedTime(last, now).TotalSeconds);
        last = now;
        if (Drifts) time = (time + dt * (1 + 0.4f * bass)) % (2 * Loop); // громче бас - быстрее всё движется
        if (Playing) spectrum.Step(); else spectrum.Fall();
        var levels = spectrum.Levels;
        // Музыку подхватываем мягко: фон дышит, а не мигает в такт.
        Follow(ref bass, Average(levels, 0, 5), dt);
        Follow(ref mid, Average(levels, 14, 28), dt);
        Follow(ref high, Average(levels, 34, 46), dt);
        palette.Step(dt);
        var k = Motion.Enabled ? 1 - MathF.Exp(-dt * 9) : 1;
        size = Vector2.Lerp(size, plate.Size, k);
        round += (plate.Round - round) * k;
        plate.Step(levels, player.Position, player.Length);

        Vector4 Colour(int i) => new(palette[i], 0);
        var frame = new FrameData
        {
            Size = new(place.Width, place.Height), Time = time < Loop ? time : 2 * Loop - time,
            Bass = bass, Mid = mid, High = high, Seed = seed, Unit = unit,
            Plate = new(MathF.Round(place.Width / 2f), MathF.Round(place.Height / 2f), size.X / 2, size.Y / 2), Round = MathF.Min(round, size.Y / 2),
            Colour0 = Colour(0), Colour1 = Colour(1), Colour2 = Colour(2), Colour3 = Colour(3), Colour4 = Colour(4),
        };
        if (!canvas.Draw(frame, dt)) { Win32.PostQuitMessage(0); return; }
        if (!Busy) Rest();
    }

    static float Average(ReadOnlySpan<float> levels, int from, int to)
    {
        var sum = 0f;
        for (var i = from; i < to; i++) sum += levels[i];
        return sum / (to - from);
    }

    static void Follow(ref float value, float to, float dt) => value += (to - value) * (1 - MathF.Exp(-dt * (to > value ? 3.5f : 1.6f)));

    bool Covered()
    {
        if (Demo.On) return false;
        var covered = false;
        Win32.EnumWindows((h, _) =>
        {
            if (!Win32.IsWindowVisible(h) || Win32.IsIconic(h) || (Win32.GetWindowLongPtrW(h, -20) & (nint)(ExTransparent | ExLayered)) != 0) return true;
            if (!Win32.GetWindowRect(h, out var r) || Win32.ClassOf(h) is ClassName or "Progman") return true;
            const int bar = 90; // развёрнутое окно может не доставать до низа, там бар
            if (r.Left > place.Left || r.Top > place.Top || r.Right < place.Right || r.Bottom < place.Bottom - bar) return true;
            if (Win32.DwmGetWindowAttribute(h, 14 /* CLOAKED */, out var cloaked, 4) == 0 && cloaked != 0) return true;
            covered = true;
            return false;
        }, 0);
        return covered;
    }

    public override void Dispose()
    {
        WallLink.Deafen();
        pulse.Dispose();
        player.Stop();
        spectrum.Dispose();
        target.Dispose();
        canvas.Dispose();
        base.Dispose();
    }
}
