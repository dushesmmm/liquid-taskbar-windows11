using WindowsBar.Sys;

namespace WindowsBar.Wallpaper;

/// <summary>Обложка альбома, который заиграет, и песни оттуда.</summary>
/// <param name="Drawn">Настоящей обложки нет, нарисовали свою. Из какого альбома песня, тогда неизвестно, и с другими на один диск её класть нельзя.</param>
sealed record NextDisc(byte[] Cover, List<string> Songs, bool Drawn = false);

/// <summary>Следующие альбомы для комнат: очередь читает SpotifyQueue, обложки - из уже виденных или из сети, если поиск обложек включён.</summary>
sealed class Upcoming(Player player, int pixels, Action came)
{
    const int Songs = 80, Discs = Room.Slots + 1; // песни одного альбома делят один диск; два диска про запас, чтобы при смене песни новый встал сразу
    readonly Dictionary<string, byte[]?> covers = []; // null - искали и не нашли
    readonly QueueMemory memory = new();
    Task asking = Task.CompletedTask;
    long asked;

    public volatile List<NextDisc> Ready = [];
    /// <summary>При какой песне этот ряд читали.</summary>
    public volatile string For = "";
    public static string Key(string title, string artist) => QueueMemory.Key(title, artist);

    /// <summary>Песня заиграла: запомним, как выглядит её обложка, вдруг она вернётся в очередь.</summary>
    public void Seen(Track t)
    {
        if (t.Cover != null) lock (covers) covers[Key(t.Title, t.Artist)] = t.Cover;
    }

    /// <param name="after">Сколько секунд должно пройти с прошлого вопроса.</param>
    public void Ask(int after)
    {
        if (Demo.On || !asking.IsCompleted || Environment.TickCount64 - asked < after * 1000 || player.Track is not { FromSpotify: true } now) return;
        asked = Environment.TickCount64;
        asking = Task.Run(async () =>
        {
            try { await Read(Key(now.Title, now.Artist)); }
            catch (Exception e) { Log.Error(e); }
        });
    }

    async Task Read(string now)
    {
        var next = new List<NextDisc>();
        foreach (var song in memory.After(SpotifyQueue.Read(Songs, now, player.Able.Shuffle == false), now))
        {
            var key = Key(song.Title, song.Artist);
            // Не нашли обложку - рисуем свою. Пропустить песню нельзя: в гнезде окажется не то, что заиграет.
            var real = await Cover(key, song);
            var cover = real ?? Drawn(key);
            if (real != null && next.Find(d => !d.Drawn && Covers.Same(d.Cover, cover)) is { } same) same.Songs.Add(key);
            else if (next.Count == Discs) break;
            else next.Add(new(cover, [key], real == null));
        }
        // Пока искали обложки, песню могли переключить: старый ряд не показываем.
        if (player.Track is not { } still || Key(still.Title, still.Artist) != now) return;
        (Ready, For) = (next, now);
        came();
    }

    byte[] Drawn(string key)
    {
        lock (drawn)
        {
            if (drawn.Count > 12) drawn.Clear();
            return drawn.TryGetValue(key, out var d) ? d : drawn[key] = CoverArt.Invent(key, pixels);
        }
    }
    readonly Dictionary<string, byte[]> drawn = [];

    /// <summary>Диски после того, где лежит эта песня. Песни в списке нет - null: сами не гадаем, ждём очередь.</summary>
    public List<NextDisc>? After(string song)
    {
        var ready = Ready;
        var at = ready.FindIndex(d => d.Songs.Contains(song));
        return at < 0 ? null : ready[(at + 1)..];
    }

    async Task<byte[]?> Cover(string key, NextSong song)
    {
        lock (covers) if (covers.TryGetValue(key, out var known)) return known;
        try
        {
            // Песню уже играли - берём её настоящую обложку. В сети бывает другой релиз с другой картинкой.
            var saved = CoverStore.OfSong(key);
            if (saved == null && !Settings.Current.FindCovers) return null;
            var cover = (saved ?? await CoverSearch.Find(song.Title, song.Artist, "")) is { } file ? await player.Decode(file) : null;
            lock (covers)
            {
                if (covers.Count > 24) covers.Clear(); // по мегабайту каждая
                covers[key] = cover;
            }
            return cover;
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or System.Runtime.InteropServices.COMException) { return null; }
    }
}
