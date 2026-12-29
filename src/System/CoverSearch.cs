using System.Text.Json;
using System.Text.RegularExpressions;

namespace WindowsBar.Sys;

/// <summary>Обложка, которую Spotify не смог скачать сам: ищем в Deezer, потом в iTunes по артисту и названию. Работает, только если включено в настройках - название песни уходит в сеть.</summary>
static partial class CoverSearch
{
    static readonly HttpClient http = new() { Timeout = TimeSpan.FromSeconds(8) };

    // Скобка внутри слова - часть названия: «Number (N)ine».
    [GeneratedRegex(@"\s+[\(\[][^\)\]]*[\)\]](?=\s|$)|\s+-\s+.*$")] private static partial Regex Extra();

    /// <summary>Файл картинки или null, если такой песни нет. Нет сети - бросает.</summary>
    public static async Task<byte[]?> Find(string title, string artist, string album)
    {
        var name = Extra().Replace(title, ""); // «(feat. ...)», «- Remastered 2011» поиску мешают
        if (Plain(name) == "") name = title;
        // Первого в каталоге может не быть: песня бывает записана на второго исполнителя.
        foreach (var who in artist.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).Take(2))
        {
            // «АК-47» в Spotify кириллицей, в Deezer латиницей, и сам он их не сводит.
            if (Latin(who) is { } twin && await Deezer(twin, name, album) is { } same) return same;
            // Песни нет - сойдёт её альбом, обложка та же.
            var found = await Deezer(who, name, album) ?? await ITunes(who, name, album)
                ?? (Plain(album) == "" ? null : await Deezer(who, null, album) ?? await ITunes(who, null, album));
            if (found != null) return found;
        }
        return null;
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
        songs.Where(s => By(s.Artist, artist) && (name == null ? Same(s.Album, album) : Same(s.Name, name)))
            .OrderByDescending(s => Same(s.Album, album)).ThenByDescending(s => name != null && Plain(Extra().Replace(s.Name ?? "", "")) == Plain(name)).FirstOrDefault();

    [GeneratedRegex(@"\s*[,&;]\s*|\s+(?:feat\.?|featuring|ft\.?|with|x|and)\s+", RegexOptions.IgnoreCase)] private static partial Regex Between();

    // Имя целиком, а не кусок: «Lil B» и «Lil b jay» - разные люди. В списке через запятую хватит одного из них.
    static bool By(string? all, string artist) =>
        all != null && Plain(artist) != "" && Between().Split(all).Append(all).Any(a => Name(a) == Name(artist));

    static string Name(string s) => Plain(s) is var p && p.StartsWith("the") && p.Length > 5 ? p[3..] : Plain(s);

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
    // Знаки валют в именах - это буквы: «¥$», «A$AP Rocky», «Ty Dolla $ign».
    static string Plain(string s) => Twin(string.Concat(s.Replace('$', 's').Replace('¥', 'y').Replace('€', 'e').Replace('£', 'l').Where(char.IsLetterOrDigit)).ToLowerInvariant());
}
