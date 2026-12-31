using System.Numerics;
using WindowsBar.Graphics;
using WindowsBar.Native;
using WindowsBar.Sys;

namespace WindowsBar.Wallpaper;

// Что на каком мониторе стоит: размер фона, плашка, комната целиком или со стеной на соседнем.
sealed partial class Wall
{
    // У вертушки стопка сначала пустая и копится сама. В чейнджере лежит то, что заиграет, а куда следующих не хватило - альбомы, которые уже играли.
    async void Seed()
    {
        if (Demo.On || drawn != WallScene.Beosound) return;
        await Task.Delay(5000);
        var covers = await Task.Run(() => player.Recent(Room.Slots + 6));
        if (gone) return;
        played = covers;
        room.Stock(played);
        if (Still) Frame();
    }
    List<byte[]> played = [];
    bool gone;

    // Одной и той же песне всегда достаётся один и тот же фон.
    static WallScene Pick(Track? t)
    {
        var sum = 0;
        foreach (var ch in Name(t)) sum = unchecked(sum * 31 + ch);
        var n = (sum & 0xFFFFFF) % ((int)WallScene.Auto + 1);
        return n == (int)WallScene.Auto ? WallScene.Waves : (WallScene)n; // «Волны» по номеру стоят после комнат
    }

    // Насколько мелко и как часто рисовать: по настройке и по тому, успевает ли видеокарта.
    void Size(WallScene scene)
    {
        drawn = scene;
        var s = Settings.Current;
        var (detail, rate) = WallCost.Of(scene, motion, light);
        var all = s.WallScreens == WallScreens.Joined && screens.Count > 1 && !Room.Is(scene) ? Around() : (Rect?)null;
        // Комнату пополам не режем: вещи целиком на главном, на соседний уходит стена.
        var main = Wide ? screens.Find(x => x.Main) : null;
        foreach (var x in screens)
            x.Use(scene, s.WallGlass, detail * pace.Scale, Holds(x), all, main == null || x == main ? default : new(x.Area.Left < main.Area.Left ? -1 : 1, main.Area.Width / (2f * main.Area.Height)));
        pulse.Rate = Demo.On && !GlassCost.Pretend ? 1000 : pace.Even(rate); // в съёмке - каждая развёртка: 48 кадров обоев в записи на 60 дрожат
    }

    /// <summary>Комната одной картиной на все мониторы.</summary>
    bool Wide => Room.Is(drawn) && spread == WallScreens.Joined && screens.Count > 1 && screens.Exists(x => x.Main);

    bool Covered => screens.TrueForAll(s => s.Covered);

    /// <summary>Лежит ли на этом мониторе плашка. Второй монитор отключили - она переезжает на оставшийся.</summary>
    bool Holds(WallScreen x) => !Room.Is(drawn) && Settings.Current.WallPlateOn switch
    {
        WallPlateOn.None => false,
        WallPlateOn.All => true,
        WallPlateOn.Main => x.Main,
        _ => !x.Main || screens.Count == 1,
    };

    // Слова на каждом мониторе: где стоят и как выглядят.
    void Words(Vector3 ink)
    {
        var set = Settings.Current;
        foreach (var s in screens) if (!s.Covered)
        {
            var words = Wide && !s.Aside ? caption : lyrics;
            // Под названием всегда стоит исполнитель: одной строкой или столбцом они не читаются.
            var layout = words.Titled ? LyricLayout.Pair : set.WallLyricLayout;
            s.Lyrics.Set(words, s.Room(Sample.Size, size.Y, layout, words == caption ? LyricWhere.Auto : set.WallLyricWhere), new(layout, set.WallLyricFill, set.WallLyricGlass, set.WallLyricRest), ink, s.HasPlate || Room.Is(drawn) || set.WallPlateOn == WallPlateOn.None);
        }
    }

    /// <summary>Рамка вокруг всех мониторов.</summary>
    Rect Around() => new()
    {
        Left = screens.Min(s => s.Area.Left), Top = screens.Min(s => s.Area.Top),
        Right = screens.Max(s => s.Area.Right), Bottom = screens.Max(s => s.Area.Bottom),
    };

    string Now => player.Track is { } t ? Upcoming.Key(t.Title, t.Artist) : "";

    void Plan()
    {
        if (!room.Plays(Now)) return; // название приходит раньше обложки: диск этой песни ещё не под кареткой
        // Проверка: ни у одной песни в очереди нет обложки, дисков всё равно должно быть пять.
        if (Demo.On && Environment.GetEnvironmentVariable("WINDOWSBAR_DEMO_BLANK") != null) { room.Plan([.. "абвгд".Select(c => new NextDisc(CoverArt.Invent(c + "\nбез обложки", CoverPixels), [], true))]); return; }
        if (Demo.On) { room.Plan(DemoSong.Covers(CoverPixels).Select(c => new NextDisc(c, [])).ToList()); return; }
        if ((upcoming.After(Now) ?? (upcoming.For == Now ? upcoming.Ready : null)) is { } next) { room.Plan(next); room.Stock(played); }
    }

    static float Average(ReadOnlySpan<float> levels, int from, int to)
    {
        var sum = 0f;
        for (var i = from; i < to; i++) sum += levels[i];
        return sum / (to - from);
    }

    static void Follow(ref float value, float to, float dt) => value += (to - value) * (1 - MathF.Exp(-dt * (to > value ? 3.5f : 1.6f)));
}
