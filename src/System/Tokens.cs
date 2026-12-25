using System.Text.Json;

namespace WindowsBar.Sys;

sealed record TokenCount(long Input, long Output, long CacheWrite, long CacheRead)
{
    /// <summary>Повторное чтение кэша не считаем: его в десятки раз больше, и число теряет смысл.</summary>
    public long Fresh => Input + Output + CacheWrite;
}

/// <summary>Токены Claude Code за сегодня. Читает его журналы на диске, берёт оттуда только числа.</summary>
sealed class Tokens : IDisposable
{
    const int MaxLine = 512 * 1024; // длиннее только вложения, расхода в них нет
    static readonly string Root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), @".claude\projects");

    readonly Dictionary<string, long> read = [];
    readonly Dictionary<string, TokenCount> messages = [];
    readonly System.Threading.Timer timer;
    DateTime day;

    public volatile TokenCount Today = new(0, 0, 0, 0);

    public Tokens()
    {
        if (Demo.On) Today = Demo.Tokens;
        timer = new(_ =>
        {
            try { Scan(); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Log.Error(e); }
            finally { try { timer!.Change(10_000, Timeout.Infinite); } catch (ObjectDisposedException) { } }
        }, null, Timeout.Infinite, Timeout.Infinite);
        if (!Demo.On) timer.Change(500, Timeout.Infinite);
    }

    void Scan()
    {
        if (day != DateTime.Today)
        {
            day = DateTime.Today;
            read.Clear();
            messages.Clear();
        }
        if (!Directory.Exists(Root)) return;
        foreach (var f in new DirectoryInfo(Root).EnumerateFiles("*.jsonl", SearchOption.AllDirectories))
            if (f.LastWriteTime >= day && read.GetValueOrDefault(f.FullName) != f.Length) ReadNew(f.FullName);
        var all = messages.Values;
        Today = new(all.Sum(m => m.Input), all.Sum(m => m.Output), all.Sum(m => m.CacheWrite), all.Sum(m => m.CacheRead));
    }

    // Только дописанный хвост, до последней целой строки.
    void ReadNew(string path)
    {
        using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 1);
        var from = read.GetValueOrDefault(path);
        if (from > file.Length) from = 0;
        file.Position = from;
        var buf = new byte[MaxLine];
        int have = 0, n;
        var skipping = false;
        while ((n = file.Read(buf, have, buf.Length - have)) > 0)
        {
            var span = buf.AsSpan(0, have + n);
            int end;
            while ((end = span.IndexOf((byte)'\n')) >= 0)
            {
                if (!skipping) Line(span[..end]);
                skipping = false;
                from += end + 1;
                span = span[(end + 1)..];
            }
            if (span.Length == buf.Length || skipping) { from += span.Length; have = 0; skipping = true; }
            else { have = span.Length; span.CopyTo(buf); }
        }
        read[path] = from;
    }

    void Line(ReadOnlySpan<byte> line)
    {
        if (line.IndexOf("\"output_tokens\""u8) < 0) return;
        try
        {
            using var doc = JsonDocument.Parse(line.ToArray());
            var root = doc.RootElement;
            if (!root.TryGetProperty("timestamp", out var time) || !time.TryGetDateTime(out var at) || at.ToLocalTime().Date != day) return;
            if (!root.TryGetProperty("message", out var m) || m.ValueKind != JsonValueKind.Object) return;
            if (!m.TryGetProperty("usage", out var u) || !m.TryGetProperty("id", out var id)) return;
            // Один ответ записан несколькими строками, считаем его один раз.
            messages[id.GetString()!] = new(Num("input_tokens"), Num("output_tokens"), Num("cache_creation_input_tokens"), Num("cache_read_input_tokens"));

            long Num(string name) => u.TryGetProperty(name, out var v) && v.TryGetInt64(out var x) ? x : 0;
        }
        catch (JsonException) { } // строка не в том виде
        catch (InvalidOperationException) { }
    }

    public static string Short(long n) => n switch
    {
        >= 10_000_000 => $"{n / 1_000_000}M",
        >= 1_000_000 => (n / 100_000 / 10.0).ToString("0.0", System.Globalization.CultureInfo.GetCultureInfo("ru-RU")) + "M",
        >= 1000 => $"{n / 1000}K",
        _ => n.ToString(),
    };

    public void Dispose() => timer.Dispose();
}
