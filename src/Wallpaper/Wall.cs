using System.Diagnostics;
using System.Numerics;
using System.Runtime.InteropServices;
using WindowsBar.Bar;
using WindowsBar.Graphics;
using WindowsBar.Native;
using WindowsBar.Sys;

namespace WindowsBar.Wallpaper;

/// <summary>Живые обои: музыка, цвета и время на все мониторы сразу, сами окна в WallScreen. Живут отдельным процессом: упадут - бар останется.</summary>
sealed class Wall : IDisposable
{
    const int SlowTimer = 2, SlowMs = 1000, CoverPixels = 256;
    const uint TrackChanged = 0x8001, LookChanged = 0x8002, Leave = 0x8003, FrameDue = 0x8004, Timer = 0x113, Destroyed = 0x2;
    const float Loop = 9000; // дальше у шейдеров кончается точность, время идёт обратно

    readonly List<WallScreen> screens;
    readonly nint window; // сюда шлём сообщения: окно первого монитора
    readonly Player player;
    readonly Pulse pulse;
    readonly Palette palette = new();
    readonly Spectrum spectrum = new(48);
    // Слабой видеокарте фон считаем мельче и реже: он плавный, разницу почти не видно.
    readonly bool light = Light;
    readonly WallMotion motion = Settings.Current.WallMotion;
    readonly WallScreens spread = Settings.Current.WallScreens;
    static bool Light => Gfx.Weak; // «Лёгкое стекло» - про бар, обоям своё «Движение»
    readonly float seed = Random.Shared.Next(1, 40);
    float time = 12, bass, mid, high, round;
    Vector2 size;
    long last;
    bool moving, timed;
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
            if (desktop == 0 || Places() is not { Count: > 0 } places) { tries++; Thread.Sleep(1000); continue; }
            var started = Environment.TickCount64;
            using (var wall = new Wall(desktop, places))
            {
                Gfx.Commit();
                while (Win32.GetMessageW(out var m, 0, 0, 0) > 0 && wall.Alive)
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

    /// <summary>Мониторы под обои, слева направо.</summary>
    static List<Rect> Places() => Screen.All().Select(s => s.Bounds)
        .Where(b => Settings.Current.WallScreens != WallScreens.Main || b is { Left: 0, Top: 0 }).ToList();

    bool Alive => screens.TrueForAll(s => IsWindow(s.Hwnd));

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

    Wall(nint parent, List<Rect> places)
    {
        screens = places.ConvertAll(p => new WallScreen(parent, p, Heard));
        window = screens[0].Hwnd;
        pulse = new(() => Win32.PostMessageW(window, FrameDue, 0, 0));
        player = new(() => Win32.PostMessageW(window, TrackChanged, 0, 0), CoverPixels);
        Arrange();
        (size, round) = (Sample.Size, Sample.Round);
        Frame();
        screens.ForEach(s => s.Show());
        WallLink.Listen(() => Win32.PostMessageW(window, LookChanged, 0, 0), () => Win32.PostMessageW(window, Leave, 0, 0));
        Win32.SetTimer(window, SlowTimer, SlowMs, 0);
    }

    // Плашки одинаковые, размер берём у любой.
    Plate Sample => (screens.Find(s => s.HasPlate) ?? screens[0]).Plate;

    bool Heard(uint msg, nint w)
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
                if (Light != light || Settings.Current.WallMotion != motion || Settings.Current.WallScreens != spread) { asked = true; Win32.PostQuitMessage(0); } // другие холсты, проще встать заново
                else Arrange();
                break;
            case Leave:
                leaving = true;
                Win32.PostQuitMessage(0);
                break;
            case Destroyed: Win32.PostQuitMessage(0); break; // проводник перезапустился и унёс окно с собой
            default: return false;
        }
        return true;
    }

    void Second()
    {
        if (!Places().SequenceEqual(screens.Select(s => s.Area))) { Win32.PostQuitMessage(0); return; }
        foreach (var s in screens) s.Plate.Tick(DateTime.Now);
        if (bare > 0 && --bare == 0)
        {
            palette.Flow(Palette.Of(Name(player.Track)));
            Lay(); // запасная картинка - в новых цветах
        }
        // Длину песни плеер часто говорит позже названия.
        if (player.Length > 0 != timed) Arrange();
        foreach (var s in screens) s.Look();
        if (Still) Step(); // время идёт и без кадров
        if (Covered) Rest();
        else Wake();
    }

    static string Name(Track? t) => t == null ? "" : t.Title + "\n" + t.Artist;

    void Arrange()
    {
        var (s, t) = (Settings.Current, player.Track);
        timed = player.Length > 0;
        var scene = s.WallScene == WallScene.Auto ? Pick(t) : s.WallScene;
        var (detail, rate) = WallCost.Of(scene, motion, light);
        var all = s.WallScreens == WallScreens.Joined && screens.Count > 1 ? Around() : (Rect?)null;
        foreach (var x in screens) x.Use(scene, s.WallGlass, detail, Holds(x), all);
        pulse.Rate = Demo.On ? 1000 : rate; // в съёмке - каждая развёртка: 48 кадров обоев в записи на 60 дрожат
        bare = 0;
        if (t == null) palette.Flow(Palette.Calm());
        else if (t.Cover is { } cover) palette.Flow(Palette.Of(cover, CoverPixels));
        else bare = s.FindCovers ? 4 : 2; // обложка приходит чуть позже названия, цвет зря не дёргаем
        Lay();
        if (!Covered) Wake();
    }

    bool Covered => screens.TrueForAll(s => s.Covered);

    /// <summary>Лежит ли на этом мониторе плашка. Второй монитор отключили - она переезжает на оставшийся.</summary>
    bool Holds(WallScreen x) => Settings.Current.WallPlateOn switch
    {
        WallPlateOn.None => false,
        WallPlateOn.All => true,
        WallPlateOn.Main => x.Main,
        _ => !x.Main || screens.Count == 1,
    };

    /// <summary>Рамка вокруг всех мониторов.</summary>
    Rect Around() => new()
    {
        Left = screens.Min(s => s.Area.Left), Top = screens.Min(s => s.Area.Top),
        Right = screens.Max(s => s.Area.Right), Bottom = screens.Max(s => s.Area.Bottom),
    };

    void Lay()
    {
        var s = Settings.Current;
        // Столбикам нужны кадры, без движения вместо них время.
        foreach (var x in screens.Where(x => x.HasPlate)) x.Plate.Show(s.WallPlate, Still && s.WallTrack == WallTrack.Bars ? WallTrack.Time : s.WallTrack, player.Track, CoverPixels, palette.Next, player.Length);
        Step();
    }

    void Step()
    {
        foreach (var x in screens) if (x is { HasPlate: true, Covered: false }) x.Plate.Step(spectrum.Levels, player.Position, player.Length);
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
    bool Busy => Drifts || palette.Moving || screens.Exists(s => !s.Covered && (s.Stale || s.Mixing)) || bass + mid + high > 0.02f || Vector2.Distance(size, Sample.Size) > 0.3f;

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
        size = Vector2.Lerp(size, Sample.Size, k);
        round += (Sample.Round - round) * k;
        Step();

        Vector4 Colour(int i) => new(palette[i], 0);
        var frame = new FrameData
        {
            Time = time < Loop ? time : 2 * Loop - time,
            Bass = bass, Mid = mid, High = high, Seed = seed,
            Colour0 = Colour(0), Colour1 = Colour(1), Colour2 = Colour(2), Colour3 = Colour(3), Colour4 = Colour(4),
        };
        foreach (var s in screens) if (!s.Draw(frame, size, round, dt)) { Win32.PostQuitMessage(0); return; }
        if (!Busy) Rest();
    }

    static float Average(ReadOnlySpan<float> levels, int from, int to)
    {
        var sum = 0f;
        for (var i = from; i < to; i++) sum += levels[i];
        return sum / (to - from);
    }

    static void Follow(ref float value, float to, float dt) => value += (to - value) * (1 - MathF.Exp(-dt * (to > value ? 3.5f : 1.6f)));

    public void Dispose()
    {
        WallLink.Deafen();
        pulse.Dispose();
        player.Stop();
        spectrum.Dispose();
        screens.ForEach(s => s.Dispose());
    }
}
