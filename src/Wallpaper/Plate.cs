using System.Numerics;
using Vortice.DirectWrite;
using Windows.UI;
using Windows.UI.Composition;
using WindowsBar.Graphics;
using WindowsBar.Sys;

namespace WindowsBar.Wallpaper;

/// <summary>Содержимое плашки: дата, часы и песня. Само стекло рисует Canvas, отсюда берёт размер. Точки - как на экране 1080p, ноль в середине экрана.</summary>
sealed class Plate
{
    /// <summary>Высота заглавной буквы в долях кегля: строки ставим по ней.</summary>
    public const float Cap = 0.7f;
    static readonly Color White = Color.FromArgb(255, 255, 255, 255), Soft = Color.FromArgb(218, 255, 255, 255);

    readonly float unit;
    readonly ContainerVisual root = Gfx.Compositor.CreateContainerVisual();
    ContainerVisual? face, song;
    ClockFace? clock;
    TextVisual? date;
    Action place = () => { };
    TrackBlock? block;
    object? shape; // от чего зависит место часов
    (WallPlate, WallTrack, string?, string?, int)? shown; // что лежит сейчас
    float lasts;
    byte[]? cover;
    int coverSize;
    Vector3[] colours = [];

    public ContainerVisual Root => root;
    public Vector2 Size { get; private set; }
    public float Round { get; private set; }

    /// <param name="unit">Пикселей в точке.</param>
    public Plate(Vector2 screen, float unit)
    {
        this.unit = unit;
        root.Offset = new(MathF.Round(screen.X / 2), MathF.Round(screen.Y / 2), 0);
        root.Scale = new(unit, unit, 1);
    }

    /// <param name="top">Верх заглавных букв.</param>
    public static void Put(TextVisual t, float x, float top, float size) => t.Place(x, top + Cap * size - t.Baseline);

    /// <summary>Разложить заново: сменились песня, вид или блок под ней.</summary>
    /// <param name="length">Длина песни, 0 - плеер её не говорит, тогда вместо времени столбики.</param>
    public void Show(WallPlate kind, WallTrack mode, Track? track, int coverPixels, Vector3[] palette, float length)
    {
        // На паузе плеер иногда забывает длину той же песни.
        if (length <= 0 && shown is var (_, _, title, artist, _) && track != null && (title, artist) == (track.Title, track.Artist)) length = lasts;
        lasts = length;
        if (length <= 0 && mode is WallTrack.Time or WallTrack.Wave) mode = WallTrack.Bars;
        if (track == null && kind == WallPlate.Cover) kind = WallPlate.Classic; // без обложки показывать нечего
        // Плей и пауза песню не меняют: трогать нечего, иначе она мигнёт.
        var same = track?.Cover is { } art ? cover != null && art.AsSpan().SequenceEqual(cover) : cover == null && (track == null || colours.AsSpan().SequenceEqual(palette));
        var next = (kind, mode, track?.Title, track?.Artist, (int)length);
        if (same && shown.Equals(next)) return;
        shown = next;
        (cover, coverSize, colours) = (track?.Cover, coverPixels, palette);
        var (oldFace, oldSong) = (face, song);
        face = Gfx.Compositor.CreateContainerVisual();
        song = Gfx.Compositor.CreateContainerVisual();
        block = null;
        date = null;
        var tall = mode is WallTrack.Bars or WallTrack.Wave;
        switch (kind)
        {
            case WallPlate.Classic: Classic(mode, tall, track, length); break;
            case WallPlate.Cover: Cover(mode, track!, length); break;
            case WallPlate.Slim: Slim(mode, tall, track, length); break;
            default: Clock(mode, tall, track, length); break;
        }
        foreach (var v in new[] { face, song })
        {
            v.Offset = new(MathF.Round(-Size.X / 2 * unit) / unit, MathF.Round(-Size.Y / 2 * unit) / unit, 0);
            root.Children.InsertAtTop(v);
        }
        Tick(DateTime.Now);
        // Часы на том же месте подменяем молча, песня перетекает.
        var now = (kind, mode, track == null, Size);
        if (oldFace != null) Leave(oldFace, now.Equals(shape));
        if (!now.Equals(shape)) Enter(face);
        if (oldSong != null) Leave(oldSong, false);
        Enter(song);
        shape = now;
    }

    static void Enter(Visual v)
    {
        v.Opacity = 0;
        Motion.Fade(v, 1, 520, wait: 160); // сначала уходит старое, иначе тексты просвечивают друг через друга
    }

    void Leave(Visual v, bool atOnce)
    {
        if (atOnce) { root.Children.Remove(v); v.Dispose(); return; }
        var batch = Gfx.Compositor.CreateScopedBatch(CompositionBatchTypes.Animation);
        Motion.Fade(v, 0, 200);
        batch.Completed += (_, _) => { root.Children.Remove(v); v.Dispose(); batch.Dispose(); };
        batch.End();
    }

    public void Tick(DateTime now)
    {
        if (date == null || clock == null) return;
        var day = now.ToString(Lang.Culture.TwoLetterISOLanguageName == "zh" ? "M月d日 dddd" : "dddd, d MMMM", Lang.Culture);
        date.Set(char.ToUpper(day[0], Lang.Culture) + day[1..]);
        var pattern = Lang.Culture.DateTimeFormat.ShortTimePattern;
        clock.Set(now.ToString(pattern.Contains("HH") ? "HH" : pattern.Contains('H') ? "%H" : "%h"), now.ToString("mm"));
        place();
    }

    public void Step(ReadOnlySpan<float> levels, float at, float length)
    {
        if (block is TimeBlock && length <= 0) return;
        block?.Step(levels, at, length);
    }

    TextVisual Write(ContainerVisual on, string s, float x, float top, float width, float size, FontWeight weight, Color color)
    {
        var t = new TextVisual(size, weight, color, unit);
        if (s.Length > 0) t.Set(s, width);
        Put(t, x, top, size);
        on.Children.InsertAtTop(t.Root);
        return t;
    }

    /// <summary>Часы и дата. align: 0 - от левого края, 0.5 - по середине полосы.</summary>
    void Face(float dateTop, float dateSize, float clockTop, float clockSize, FontWeight weight, float x, float width, float align)
    {
        var d = date = Write(face!, "", x, dateTop, width, dateSize, FontWeight.SemiBold, Soft);
        var c = clock = new(clockSize, weight, White, unit);
        face!.Children.InsertAtTop(c.Root);
        place = () =>
        {
            Put(d, x + (width - d.Size.X) * align, dateTop, dateSize);
            c.Place(x + (width - c.Width) * align - (align == 0 ? clockSize * 0.045f : 0), clockTop);
        };
    }

    void Art(float x, float y, float size, float radius)
    {
        var n = (int)MathF.Round(size * unit);
        var pixels = cover != null ? CoverArt.Fit(cover, coverSize, n, radius * unit) : CoverArt.Invent(colours, n, radius * unit);
        var v = Gfx.Compositor.CreateSpriteVisual();
        v.Brush = Gfx.Compositor.CreateSurfaceBrush(Gfx.FromPixels(pixels, n, n));
        v.Size = new(n / unit);
        v.Offset = new(MathF.Round(x * unit) / unit, MathF.Round(y * unit) / unit, 0);
        song!.Children.InsertAtTop(v);
    }

    void Block(WallTrack mode, Track t, float x, float y, float width, float tall, float length, float text = 14, float wide = 5, float gap = 4)
    {
        block = mode switch
        {
            WallTrack.Bars => new BarsBlock(x, y, width, tall, wide, gap),
            WallTrack.Time => new TimeBlock(x, y, width, 0, text, t.Title, length, unit),
            WallTrack.Wave => new TimeBlock(x, y, width, tall, text, t.Title, length, unit),
            _ => null,
        };
        if (block != null) song!.Children.InsertAtTop(block.Root);
    }

    void Classic(WallTrack mode, bool tall, Track? t, float length)
    {
        const float pad = 28, inner = 428, w = inner + 2 * pad, row = 188, art = 56, x = pad + art + 16;
        Round = 44;
        Face(32, 20, 70, 126, FontWeight.SemiBold, pad, inner, 0.5f);
        if (t == null) { Size = new(w, 192); return; }
        var th = tall ? 36 : 10;
        var h = row + art + (mode == WallTrack.None ? 0 : (tall ? 20 : 26) + th) + pad;
        Size = new(w, h);
        var room = w - x - pad;
        var title = Write(song!, t.Title, x, row + 11, room, 18, FontWeight.SemiBold, White);
        var artist = Write(song!, t.Artist, x, row + 35, room, 15, FontWeight.Medium, Soft);
        // Под песней ничего нет - ставим её по середине, как часы.
        var shift = mode == WallTrack.None ? MathF.Round((room - MathF.Max(title.Size.X, artist.Size.X)) / 2) : 0;
        Put(title, x + shift, row + 11, 18);
        Put(artist, x + shift, row + 35, 15);
        Art(pad + shift, row, art, Round - pad);
        Block(mode, t, pad, h - pad - th / 2f, inner, th, length);
    }

    void Cover(WallTrack mode, Track t, float length)
    {
        const float pad = 24, art = 184, x = pad + art + 28, inner = 302;
        Round = 48;
        Size = new(x + inner + 32, art + 2 * pad);
        // Колонка справа всегда ровно в высоту обложки: чем ниже блок под песней, тем крупнее часы.
        var (size, above, below, th) = mode switch { WallTrack.Time => (84f, 19f, 27f, 10f), WallTrack.None => (104f, 20f, 43f, 0f), _ => (72f, 17f, 22f, 28f) };
        var top = pad + 11 + above;
        Face(pad, 16, top, size, FontWeight.SemiBold, x, inner, 0);
        top += size * Cap + below;
        Write(song!, t.Title, x, top, inner, 20, FontWeight.SemiBold, White);
        Write(song!, t.Artist, x, top + 26, inner, 16, FontWeight.Medium, Soft);
        Art(pad, pad, art, Round - pad);
        Block(mode, t, x, pad + art - th / 2, inner, th, length);
    }

    void Slim(WallTrack mode, bool tall, Track? t, float length)
    {
        const float h = 120, art = 84, edge = (h - art) / 2, left = 40, first = 172, x = left + first + 30, most = 285;
        Round = h / 2;
        Face(83, 15, 26, 62, FontWeight.SemiBold, left, first, 0);
        if (t == null) { Size = new(left + first + 28, h); return; }
        var none = mode == WallTrack.None;
        var th = tall ? 22 : 10;
        var all = none ? 36 : 36 + (tall ? 13 : 18) + th;
        var top = (h - all) / 2;
        var title = Write(song!, t.Title, x, top, most, 18, FontWeight.SemiBold, White);
        var artist = Write(song!, t.Artist, x, top + 25, most, 15, FontWeight.Medium, Soft);
        var inner = none ? Math.Clamp(MathF.Ceiling(MathF.Max(title.Size.X, artist.Size.X)), 120, most) : most;
        Size = new(x + inner + 26 + art + edge, h);
        Art(x + inner + 26, edge, art, art / 2);
        Block(mode, t, x, top + all - th / 2f, inner, th, length, 13, 3, 3);
    }

    void Clock(WallTrack mode, bool tall, Track? t, float length)
    {
        const float w = 580, row = 260, art = 28, most = 428;
        Round = 56;
        Face(38, 22, 84, 204, FontWeight.Light, 0, w, 0.5f);
        if (t == null) { Size = new(w, 268); return; }
        var th = tall ? 32 : 10;
        var h = row + art + (mode == WallTrack.None ? 0 : (tall ? 20 : 24) + th) + 34;
        Size = new(w, h);
        // Одна строка: значок, песня, исполнитель. Исполнителю не больше 45%, остальное песне.
        const float top = row + 14 - 16 * Cap / 2;
        var artist = Write(song!, t.Artist, 0, top, most * 0.45f, 16, FontWeight.Medium, Soft);
        var title = Write(song!, t.Title, 0, top, most - art - 12 - 10 - artist.Size.X, 16, FontWeight.SemiBold, White);
        var x = (w - art - 12 - title.Size.X - 10 - artist.Size.X) / 2;
        Art(x, row, art, 8);
        Put(title, x + art + 12, top, 16);
        Put(artist, x + art + 22 + title.Size.X, top, 16);
        var inner = mode == WallTrack.Time ? 360 : most;
        Block(mode, t, (w - inner) / 2, h - 34 - th / 2f, inner, th, length);
    }
}

/// <summary>Крупные часы. Двоеточие поднято к середине цифр, цифры стоят чуть теснее обычного.</summary>
sealed class ClockFace
{
    const string Font = "Segoe UI Variable Display";
    readonly float size;
    readonly TextVisual hours, colon, minutes;

    public ContainerVisual Root { get; } = Gfx.Compositor.CreateContainerVisual();
    public float Width { get; private set; }

    public ClockFace(float size, FontWeight weight, Color color, float unit)
    {
        this.size = size;
        TextVisual New() => new(size, weight, color, unit, font: Font);
        (hours, colon, minutes) = (New(), New(), New());
        colon.Set(":");
        foreach (var t in new[] { hours, colon, minutes }) Root.Children.InsertAtTop(t.Root);
    }

    public void Set(string h, string m)
    {
        hours.Set(h);
        minutes.Set(m);
        Width = hours.Size.X + colon.Size.X + minutes.Size.X - 2 * Tight;
    }

    float Tight => size * 0.025f;

    /// <param name="top">Верх цифр.</param>
    public void Place(float x, float top)
    {
        Plate.Put(hours, x, top, size);
        Plate.Put(colon, x += hours.Size.X - Tight, top - size * 0.085f, size);
        Plate.Put(minutes, x + colon.Size.X - Tight, top, size);
    }
}
