using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace WindowsBar.Sys;

/// <param name="At">Секунда, когда слово начинают петь.</param>
sealed record LyricWord(string Text, float At, float End);
/// <summary>Строка песни. Exact - время каждого слова настоящее, а не прикинутое.</summary>
sealed record LyricLine(string Text, float At, float End, LyricWord[] Words, bool Exact);

/// <summary>Текст песни по времени с lrclib.net. Спрашивает, только если включено в настройках: наружу уходят название и исполнитель. Найденное лежит в папке настроек.</summary>
static partial class LyricSearch
{
    const int Most = 400;
    static readonly HttpClient http = New();
    static string Folder => Path.Combine(Settings.Folder, "lyrics");

    static HttpClient New()
    {
        var h = new HttpClient { Timeout = TimeSpan.FromSeconds(20) };
        h.DefaultRequestHeaders.UserAgent.ParseAdd("liquid-taskbar"); // сервис просит назваться
        return h;
    }

    [GeneratedRegex(@"\s*[\(\[][^\)\]]*[\)\]]|\s+-\s+.*$")] private static partial Regex Extra();
    [GeneratedRegex(@"\[(\d+):(\d+(?:\.\d+)?)\]")] private static partial Regex Stamp();
    [GeneratedRegex(@"^(\s*)(?:- )?(\w+):\s*(.*)$")] private static partial Regex Pair();

    /// <summary>null - текста нет. Нет сети - бросает.</summary>
    public static async Task<LyricLine[]?> Find(string title, string artist, float length)
    {
        var file = Path.Combine(Folder, Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"{title}\n{artist}\n{(int)length}")))[..24]);
        if (File.Exists(file)) try { return JsonSerializer.Deserialize<LyricLine[]>(File.ReadAllText(file)); } catch (Exception e) when (e is IOException or JsonException) { }
        var name = Extra().Replace(title, "");
        if (name.Trim() == "") name = title;
        var first = artist.Split(',')[0];
        var lines = await Ask(title, first, length) ?? (name == title ? null : await Ask(name, first, length));
        if (lines != null) Save(file, lines);
        return lines;
    }

    static void Save(string file, LyricLine[] lines)
    {
        try
        {
            Directory.CreateDirectory(Folder);
            File.WriteAllText(file, JsonSerializer.Serialize(lines));
            foreach (var old in new DirectoryInfo(Folder).GetFiles().OrderByDescending(f => f.LastWriteTimeUtc).Skip(Most)) old.Delete();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }

    static async Task<LyricLine[]?> Ask(string title, string artist, float length)
    {
        using var doc = JsonDocument.Parse(await http.GetStringAsync($"https://lrclib.net/api/search?track_name={Uri.EscapeDataString(title)}&artist_name={Uri.EscapeDataString(artist)}"));
        // Другая длина - другая запись: клип, концерт, ремикс. Там всё поётся в другое время.
        var found = doc.RootElement.EnumerateArray()
            .Where(r => r.TryGetProperty("duration", out var d) && d.ValueKind == JsonValueKind.Number) // у некоторых записей длины нет
            .Select(r => (Off: (float)r.GetProperty("duration").GetDouble() - length, Lines: Read(r)))
            .Where(x => x.Lines is { Length: > 1 }).ToList();
        // Spotify, сводя песни, подрезает хвост: в плейлисте 3:54, играет 3:51. Верим чуть более длинной записи, только если на ней сошлись трое.
        var longer = found.Where(x => x.Off is > 2.6f and < 6).GroupBy(x => MathF.Round(x.Off)).MaxBy(g => g.Count());
        found = found.Where(x => MathF.Abs(x.Off) <= 2.6f).ToList();
        if (found.Count == 0 && longer?.Count() >= 3) found = [.. longer];
        if (found.Count == 0) return null;
        // Разметку делают люди, бывает сдвинутая. Сверяем все варианты между собой: берём тот, что ближе к общему мнению, пословному - фора.
        var said = found.SelectMany(x => x.Lines!.GroupBy(l => Plain(l.Text)).Select(g => (g.Key, g.First().At))).GroupBy(x => x.Key).Where(g => g.Count() > 1)
            .ToDictionary(g => g.Key, g => Middle(g.Select(x => x.At)));
        return found.MinBy(x =>
        {
            var shifts = x.Lines!.GroupBy(l => Plain(l.Text)).Where(g => said.ContainsKey(g.Key)).Select(g => MathF.Abs(g.First().At - said[g.Key])).ToList();
            return (shifts.Count == 0 ? 0.6f : Middle(shifts)) + MathF.Abs(x.Off) * 0.1f - (x.Lines![0].Exact ? 0.35f : 0);
        }).Lines;
    }

    static float Middle(IEnumerable<float> all) { var s = all.Order().ToList(); return s[s.Count / 2]; }
    static string Plain(string s) => string.Concat(s.Where(char.IsLetterOrDigit)).ToLowerInvariant();

    static LyricLine[]? Read(JsonElement r)
    {
        static string? Text(JsonElement r, string f) => r.TryGetProperty(f, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
        if (r.TryGetProperty("hasWordSync", out var w) && w.ValueKind == JsonValueKind.True && Text(r, "lyricsfile") is { } file && Words(file) is { Length: > 1 } exact) return exact;
        return Text(r, "syncedLyrics") is { } lrc ? Lines(lrc) : null;
    }

    /// <summary>Пословная разметка: YAML с полями lines, words, text, start_ms, end_ms. Берём только слова, строка складывается из них.</summary>
    internal static LyricLine[] Words(string yaml)
    {
        var lines = new List<(float At, float End, List<(string Text, float At, float End)> Words)>();
        var inWords = false;
        var on = false;
        var depth = 0;
        foreach (var raw in yaml.Split('\n'))
        {
            var row = raw.TrimEnd('\r');
            if (Pair().Match(row) is not { Success: true } m) continue;
            var (indent, key, value) = (m.Groups[1].Length, m.Groups[2].Value, m.Groups[3].Value);
            if (indent == 0 && !row.StartsWith('-')) { on = key == "lines"; inWords = false; continue; }
            if (!on) continue;
            var starts = row.TrimStart().StartsWith("- ");
            if (key == "words") { (inWords, depth) = (true, indent); continue; }
            if (starts && (!inWords || indent < depth)) { inWords = false; lines.Add((0, 0, [])); }
            if (lines.Count == 0) continue;
            var line = lines[^1];
            if (inWords)
            {
                if (starts) line.Words.Add(("", 0, 0));
                if (line.Words.Count == 0) continue;
                var x = line.Words[^1];
                line.Words[^1] = key switch { "text" => x with { Text = Scalar(value) }, "start_ms" => x with { At = Ms(value) }, "end_ms" => x with { End = Ms(value) }, _ => x };
            }
            else lines[^1] = key switch { "start_ms" => line with { At = Ms(value) }, "end_ms" => line with { End = Ms(value) }, _ => line };
        }
        var done = new List<LyricLine>();
        for (var i = 0; i < lines.Count; i++)
        {
            var (at, end, words) = lines[i];
            var text = string.Concat(words.Select(x => x.Text)).Trim();
            if (text == "") continue;
            var last = i + 1 < lines.Count ? lines[i + 1].At : float.MaxValue;
            if (end <= at) end = MathF.Min(last, words[^1].At + 0.8f);
            var parts = words.Select((x, k) => new LyricWord(x.Text, x.At, x.End > x.At ? x.End : k + 1 < words.Count ? words[k + 1].At : MathF.Max(end, x.At + 0.12f))).ToArray();
            done.Add(new(text, MathF.Min(at, parts[0].At), MathF.Max(end, parts[^1].End), parts, true));
        }
        return [.. done];
    }

    static float Ms(string s) => float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v / 1000 : 0;
    static string Scalar(string s) => s.Length > 1 && s[0] == '\'' && s[^1] == '\'' ? s[1..^1].Replace("''", "'")
        : s.Length > 1 && s[0] == '"' && s[^1] == '"' ? (JsonSerializer.Deserialize<string>(s) ?? "") : s;

    /// <summary>Обычная разметка: известно только начало строки. Время слов прикидываем по длине слов.</summary>
    internal static LyricLine[] Lines(string lrc)
    {
        var marks = new List<(float At, string Text)>();
        foreach (var row in lrc.Split('\n'))
        {
            var stamps = Stamp().Matches(row);
            if (stamps.Count == 0) continue;
            var text = Stamp().Replace(row, "").Trim();
            foreach (Match s in stamps) marks.Add((int.Parse(s.Groups[1].Value) * 60 + float.Parse(s.Groups[2].Value, CultureInfo.InvariantCulture), text));
        }
        marks = [.. marks.OrderBy(m => m.At)];
        var done = new List<LyricLine>();
        for (var i = 0; i < marks.Count; i++)
        {
            var (at, text) = marks[i];
            if (!text.Any(char.IsLetterOrDigit)) continue; // пустая строка и нота - это проигрыш
            var room = (i + 1 < marks.Count ? marks[i + 1].At : at + 6) - at;
            done.Add(Guess(text, at, room));
        }
        return [.. done];
    }

    /// <param name="room">Сколько секунд до следующей строки.</param>
    internal static LyricLine Guess(string text, float at, float room)
    {
        var words = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        // Слог поют примерно одинаково долго, после запятой вдыхают, последнее слово тянут.
        var weights = words.Select((w, i) => 0.35f + MathF.Max(1, w.Count(c => "aeiouyаеёиоуыэюяіїє".Contains(char.ToLowerInvariant(c)) || c > 0x2E80)) + (w[^1] is ',' or '.' or '!' or '?' or ';' ? 0.6f : 0) + (i == words.Length - 1 ? 0.8f : 0)).ToArray();
        var all = weights.Sum();
        var sung = MathF.Min(room * 0.92f, MathF.Max(1, all * 0.34f)); // длинный хвост до следующей строки - уже не слова
        var t = at;
        var parts = words.Select((w, i) => { var from = t; t += sung * weights[i] / all; return new LyricWord(w + (i + 1 < words.Length ? " " : ""), from, t); }).ToArray();
        return new(string.Join(' ', words), at, t, parts, false);
    }
}
