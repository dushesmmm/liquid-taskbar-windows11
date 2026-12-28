using System.Text.Json;
using System.Text.RegularExpressions;

namespace WindowsBar.Sys;

/// <summary>Обложка, которую Spotify не смог скачать сам: ищем в Deezer, потом в iTunes по артисту и названию. Работает, только если включено в настройках - название песни уходит в сеть.</summary>
static partial class CoverSearch
{
    static readonly HttpClient http = new() { Timeout = TimeSpan.FromSeconds(8) };

    [GeneratedRegex(@"\s*[\(\[][^\)\]]*[\)\]]|\s+-\s+.*$")] private static partial Regex Extra();

    /// <summary>Файл картинки или null, если такой песни нет. Нет сети - бросает.</summary>
    public static async Task<byte[]?> Find(string title, string artist, string album)
    {
        var name = Extra().Replace(title, ""); // «(feat. ...)», «- Remastered 2011» поиску мешают
        if (Plain(name) == "") name = title;
        var first = artist.Split(',')[0];
        // «АК-47» в Spotify кириллицей, в Deezer латиницей, и сам он их не сводит.
        if (Latin(first) is { } twin && await Deezer(twin, name, album) is { } same) return same;
        // Песни нет - сойдёт её альбом, обложка та же.
        return await Deezer(first, name, album) ?? await ITunes(first, name, album)
            ?? (Plain(album) == "" ? null : await Deezer(first, null, album) ?? await ITunes(first, null, album));
    }

    /// <param name="name">null - ищем сам альбом.</param>
    static async Task<byte[]?> Deezer(string artist, string? name, string album)
    {
        var where = name == null ? "search/album" : "search";
        using var doc = JsonDocument.Parse(await http.GetStringAsync($"https://api.deezer.com/{where}?limit=10&q=" + Uri.EscapeDataString(artist + " " + (name ?? album))));
        if (!doc.RootElement.TryGetProperty("data", out var data)) return null;
        var songs = data.EnumerateArray().Select(r =>
        {
            var disc = name == null ? r : r.GetProperty("album");
            return new Song(Text(r.GetProperty("artist"), "name"), Text(r, "title"), Text(disc, "title"), Text(disc, "cover_big"));
        });
        return await Load(Best(songs, artist, name, album)?.Link, ".dzcdn.net");
    }

    static async Task<byte[]?> ITunes(string artist, string? name, string album)
    {
        var what = name == null ? "album" : "song";
        using var doc = JsonDocument.Parse(await http.GetStringAsync($"https://itunes.apple.com/search?entity={what}&limit=10&term=" + Uri.EscapeDataString(artist + " " + (name ?? album))));
        if (!doc.RootElement.TryGetProperty("results", out var data)) return null;
        var songs = data.EnumerateArray().Select(r => new Song(Text(r, "artistName"), Text(r, "trackName"), Text(r, "collectionName"), Text(r, "artworkUrl100")));
        return await Load(Best(songs, artist, name, album)?.Link?.Replace("100x100bb", "400x400bb"), ".mzstatic.com");
    }

    static string? Text(JsonElement r, string field) => r.TryGetProperty(field, out var v) ? v.GetString() : null;

    sealed record Song(string? Artist, string? Name, string? Album, string? Link);

    // Чужая обложка хуже, чем никакой: артист и название должны совпасть. Лучше всего - тот же альбом.
    static Song? Best(IEnumerable<Song> songs, string artist, string? name, string album) =>
        songs.Where(s => Same(s.Artist, artist) && (name == null ? Same(s.Album, album) : Same(s.Name, name))).OrderByDescending(s => Same(s.Album, album)).FirstOrDefault();

    static async Task<byte[]?> Load(string? link, string host) =>
        link != null && new Uri(link) is { Scheme: "https" } at && at.Host.EndsWith(host) ? await http.GetByteArrayAsync(at) : null;

    static bool Same(string? a, string b)
    {
        var (x, y) = (Plain(a ?? ""), Plain(b));
        return x != "" && y != "" && (x.Contains(y) || y.Contains(x));
    }

    const string Cyrillic = "авекмнорстух", Alike = "abekmhopctyx";

    // Имя целиком из букв, у которых есть латинский двойник, - латиницей. Иначе null.
    static string? Latin(string s)
    {
        var o = Twin(s.ToLowerInvariant());
        return o != s.ToLowerInvariant() && o.All(c => c < 128) ? o.ToUpperInvariant() : null;
    }

    static string Twin(string s) => string.Concat(s.Select(c => Cyrillic.IndexOf(c) is >= 0 and var i ? Alike[i] : c));
    static string Plain(string s) => Twin(string.Concat(s.Where(char.IsLetterOrDigit)).ToLowerInvariant());
}
