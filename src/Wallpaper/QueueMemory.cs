using WindowsBar.Sys;

namespace WindowsBar.Wallpaper;

/// <summary>Что заиграет дальше, если Spotify показывает очередь не всю, с опозданием или вообще не показывает.</summary>
sealed class QueueMemory
{
    List<NextSong> known = []; // что шло после песни last, когда видели в последний раз
    string last = "";
    List<string> before = [], shown = []; // что стояло в панели при прошлой песне и при этой

    public static string Key(string title, string artist) => title.Trim() + "\n" + artist.Split(',')[0].Trim();
    static string Of(NextSong s) => Key(s.Title, s.Artist);

    /// <param name="seen">Что показал Spotify: открытая очередь начинается с играющей песни, экран «Сейчас играет» даёт одну следующую.</param>
    /// <param name="now">Что играет по словам Windows.</param>
    public List<NextSong> After(List<NextSong> seen, string now)
    {
        if (now != last) before = shown;
        // Сначала то, что помним: песня сдвинулась по списку, значит, и список сдвигается.
        var at = known.FindIndex(s => Of(s) == now);
        var rest = at >= 0 ? known[(at + 1)..] : now == last ? known : [];
        var fresh = Fresh(seen, now);
        // Видно меньше, чем помним, и одно с другим сходится - помним дальше.
        if (fresh == null || fresh.Count < rest.Count && fresh.Select(Of).SequenceEqual(rest.Take(fresh.Count).Select(Of))) fresh = rest;
        last = now;
        shown = [.. seen.Select(Of)];
        return known = fresh;
    }

    // null - панель показывает прошлое или закрыта, верить нечему.
    List<NextSong>? Fresh(List<NextSong> seen, string now)
    {
        if (seen.Count == 0) return null;
        // Свёрнутый Spotify панель не перерисовывает, а открытый - на секунду-две позже, чем меняет песню: играющая тогда стоит не первой.
        var at = seen.FindIndex(s => Of(s) == now);
        if (at >= 0) return seen.Count == 1 ? null : seen[(at + 1)..];
        // Играющей в списке нет. Он тот же, что при прошлой песне, - значит, застыл. Другой - Spotify живой, просто пишет название иначе.
        var same = seen.Select(Of).SequenceEqual(before);
        return same || before.Count == 0 && seen.Count > 1 ? null : seen.Count == 1 ? seen : seen[1..];
    }
}
