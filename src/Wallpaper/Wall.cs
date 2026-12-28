using System.Diagnostics;
using System.Numerics;
using System.Runtime.InteropServices;
using WindowsBar.Bar;
using WindowsBar.Graphics;
using WindowsBar.Native;
using WindowsBar.Sys;

namespace WindowsBar.Wallpaper;

/// <summary>Живые обои: музыка, цвета и время на все мониторы сразу, сами окна в WallScreen. Живут отдельным процессом: упадут - бар останется.</summary>
sealed partial class Wall : IDisposable
{
    const int SlowTimer = 2, SlowMs = 1000, CoverPixels = 512;
    const uint TrackChanged = 0x8001, LookChanged = 0x8002, Leave = 0x8003, FrameDue = 0x8004, WindowsMoved = 0x8005, WordsCame = 0x8006, QueueCame = 0x8007, Timer = 0x113, Destroyed = 0x2;
    const float Loop = 9000; // дальше у шейдеров кончается точность, время идёт обратно

    readonly WallGpu gpu = new();
    readonly List<Scenery> sceneries = [];
    readonly List<WallScreen> screens;
    readonly WinEventProc onWindow; // держим, иначе сборщик мусора уберёт
    readonly nint[] hooks;
    readonly nint window; // сюда шлём сообщения: окно первого монитора
    readonly Player player;
    readonly Pulse pulse;
    readonly Pace pace;
    readonly Room room;
    readonly LyricClock lyrics, caption; // слова и подпись с названием, когда словам отдан соседний монитор
    readonly Upcoming upcoming;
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
    bool moving, timed, looking;
    WallScene drawn;
    int bare; // секунд ждём обложку
    static bool leaving, asked; // asked - встаём заново по просьбе, а не из-за сбоя

    [DllImport("user32.dll")] static extern bool IsWindow(nint h);

    bool Alive => screens.TrueForAll(s => IsWindow(s.Hwnd));

    Wall(nint parent, List<Rect> places)
    {
        screens = places.ConvertAll(p => new WallScreen(parent, p, gpu, Behind(p), Heard));
        window = screens[0].Hwnd;
        pace = new(gpu);
        pulse = new(() => Win32.PostMessageW(window, FrameDue, 0, 0));
        player = new(() => Win32.PostMessageW(window, TrackChanged, 0, 0), CoverPixels);
        room = new(gpu, CoverPixels);
        lyrics = new(() => Win32.PostMessageW(window, WordsCame, 0, 0));
        caption = new(() => { });
        upcoming = new(player, CoverPixels, () => Win32.PostMessageW(window, QueueCame, 0, 0));
        Arrange();
        (size, round) = (Sample.Size, Sample.Round);
        Frame();
        screens.ForEach(s => s.Show());
        WallLink.Listen(() => Win32.PostMessageW(window, LookChanged, 0, 0), () => Win32.PostMessageW(window, Leave, 0, 0));
        Win32.SetTimer(window, SlowTimer, SlowMs, 0);
        // Окно свернули - стол нужен сразу, а не через секунду: иначе видно, как старый кадр перескакивает на новый.
        onWindow = (_, _, _, _, _, _, _) => { if (!looking) looking = Win32.PostMessageW(window, WindowsMoved, 0, 0); };
        hooks = [.. new uint[] { 0x3, 0xB, 0x16, 0x17 }.Select(e => Win32.SetWinEventHook(e, e, 0, onWindow, 0, 0, 0))]; // FOREGROUND, MOVESIZEEND, MINIMIZESTART, MINIMIZEEND
    }

    // «Все»: у мониторов одного размера картина одинаковая, считаем её один раз. В «Одной картине» части разные.
    Scenery Behind(Rect p)
    {
        if (spread != WallScreens.Joined && sceneries.Find(s => s.Fits(p.Width, p.Height)) is { } same) return same;
        var fresh = new Scenery(gpu, p.Width, p.Height);
        sceneries.Add(fresh);
        return fresh;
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
            case WindowsMoved:
                looking = false;
                Look();
                break;
            case TrackChanged:
                turned = 10;
                Arrange();
                break;
            case QueueCame:
                Plan();
                if (!Covered) Wake();
                break;
            case WordsCame: if (!Covered) Wake(); break;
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
        // Драйвер видеокарты перезапустился: всё, что на ней лежало, пропало. Встаём заново, даже если обои сейчас закрыты окнами.
        if (gpu.Device.DeviceRemovedReason.Failure) { asked = true; Win32.PostQuitMessage(0); return; }
        if (!Places().SequenceEqual(screens.Select(s => s.Area))) { Win32.PostQuitMessage(0); return; }
        foreach (var s in screens)
        {
            s.Settle();
            s.Plate.Tick(DateTime.Now);
        }
        if (bare > 0 && --bare == 0)
        {
            palette.Flow(Palette.Of(Name(player.Track)));
            room.Play(room.CoverOf(Now) ?? CoverArt.Invent(palette.Next, CoverPixels, 0), Now, true);
            Plan();
            Lay(); // запасная картинка - в новых цветах
        }
        // Длину песни плеер часто говорит позже названия.
        if (player.Length > 0 != timed) Arrange();
        // Очередь Spotify дорисовывает не сразу после смены песни.
        // Обложка три секунды та же, что у прошлой песни, - значит, она у них общая.
        if (turned == 7 && player.Track?.Cover is { } common) { room.Play(common, Now, true); Plan(); }
        // Обложки по мегабайту, после смены песни их остаётся целая куча. Сам сборщик мусора за ней не торопится.
        if (turned == 1) GC.Collect(2, GCCollectionMode.Aggressive, true, true);
        if (drawn == WallScene.Beosound && !Covered) upcoming.Ask(turned > 0 ? 1 : 4);
        if (turned > 0) turned--;
        if (Still) Step(); // время идёт и без кадров
        Look();
    }

    void Look()
    {
        var opened = false;
        foreach (var s in screens)
        {
            var was = s.Covered;
            s.Look();
            opened |= was && !s.Covered && s.Stale;
        }
        if (Covered) { Rest(); return; }
        if (opened && moving) Frame(); // не ждём очереди: открылся старый кадр
        Wake();
    }

    int turned = 6; // ещё столько секунд после смены песни спрашиваем очередь чаще

    static string Name(Track? t) => t == null ? "" : t.Title + "\n" + t.Artist;

    void Arrange()
    {
        var (s, t) = (Settings.Current, player.Track);
        timed = player.Length > 0;
        var scene = s.WallScene == WallScene.Auto ? Pick(t) : s.WallScene;
        var fresh = Room.Is(scene) && scene != drawn;
        pace.Use(scene);
        Size(scene);
        if (fresh) Seed();
        room.Use(scene, screens.Max(x => x.Area.Height), Wide);
        lyrics.Want(t, player.Length, s.WallLyrics && !Still, Room.Is(scene) && !Wide);
        caption.Want(Wide ? t : null, player.Length, false, true);
        bare = 0;
        if (t == null) palette.Flow(Palette.Calm());
        else if (t.Cover is { } cover) { palette.Flow(Palette.Of(cover, CoverPixels)); upcoming.Seen(t); room.Play(cover, Upcoming.Key(t.Title, t.Artist)); Plan(); }
        else bare = s.FindCovers ? 4 : 2; // обложка приходит чуть позже названия, цвет зря не дёргаем
        Lay();
        if (!Covered) Wake();
    }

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

    bool Still => motion == WallMotion.Still;
    bool Playing => player.Track is { Playing: true } && !Still;

    bool Drifts => Playing || !Still && Settings.Current.WallIdle;

    // Кадры нужны, пока играет музыка или что-то ещё не доехало до места.
    bool Busy => Drifts || palette.Moving || room.Moving && !Still || lyrics.Moving || caption.Moving || screens.Exists(s => !s.Covered && (s.Stale || s.Scenery.Mixing)) || bass + mid + high > 0.02f || Vector2.Distance(size, Sample.Size) > 0.3f;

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
        var plays = player.Track is { Playing: true };
        room.Step(dt, plays && !Still, player.Position, player.Length);
        lyrics.Step(dt, player.Position, plays);
        caption.Step(dt, player.Position, plays);

        Vector4 Colour(int i) => new(palette[i], 0);
        var frame = new FrameData
        {
            Time = time < Loop ? time : 2 * Loop - time,
            Bass = bass, Mid = mid, High = high, Seed = seed,
            Colour0 = Colour(0), Colour1 = Colour(1), Colour2 = Colour(2), Colour3 = Colour(3), Colour4 = Colour(4),
        };
        frame = room.Fill(frame, player.Track != null && player.Length > 0, player.Position);
        var ink = Vector3.Lerp(Vector3.One, palette[4], 0.30f);
        foreach (var s in screens) if (!s.Covered) s.Lyrics.Set(Wide && !s.Aside ? caption : lyrics, s.Room(size.Y), ink, s.HasPlate || Room.Is(drawn) || Settings.Current.WallPlateOn == WallPlateOn.None);
        foreach (var s in sceneries) s.Step(dt);
        var mixing = sceneries.Exists(s => s.Mixing); // два фона сразу, замер был бы вдвое больше
        if (!mixing) pace.Begin();
        foreach (var same in screens.GroupBy(s => s.Scenery))
        {
            foreach (var s in same) if (s.Covered) s.Skip();
            var open = same.Where(s => !s.Covered).ToList();
            for (var i = 0; i < open.Count; i++)
                open[i].Draw(frame, size, round, open.Count == 1, i > 0, open.Exists(s => s.HasGlass));
        }
        // Замер кончаем до показа: после него отметка ушла бы к видеокарте только со следующим кадром.
        var resize = !mixing && pace.End();
        foreach (var s in screens) if (!s.Covered && !s.Present()) { Win32.PostQuitMessage(0); return; }
        if (resize) Size(drawn);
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
        gone = true;
        WallLink.Deafen();
        lyrics.Dispose();
        caption.Dispose();
        pulse.Dispose();
        pace.Dispose();
        player.Stop();
        spectrum.Dispose();
        foreach (var h in hooks) Win32.UnhookWinEvent(h);
        screens.ForEach(s => s.Dispose());
        sceneries.ForEach(s => s.Dispose());
        room.Dispose();
        gpu.Dispose();
    }
}
