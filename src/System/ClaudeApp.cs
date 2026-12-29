using System.Text.Json;

namespace WindowsBar.Sys;

/// <summary>Расход, который записало у себя приложение Claude (не Claude Code). Время сброса оно туда не пишет.
/// Читаем один файл с процентами, входа и переписки не касаемся.</summary>
/// <param name="local">Другая папка вместо %LOCALAPPDATA%, для проверки.</param>
sealed class ClaudeApp(string? local = null)
{
    const string FileName = "plan-usage-history.json";
    const int LookMs = 15_000, MaxSize = 4 * 1024 * 1024;

    /// <summary>Обычная папка приложения, та, куда её уводит Windows у версии из магазина, и Claude-Data\claude_* у новых версий из магазина.</summary>
    static IEnumerable<string> Folders(string? local)
    {
        if (local == null) yield return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Claude");
        local ??= Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        foreach (var p in Inside("Packages", "Claude_*")) yield return Path.Combine(p, @"LocalCache\Roaming\Claude");
        foreach (var p in Inside("Claude-Data", "*")) yield return p;

        string[] Inside(string name, string mask) => Path.Combine(local, name) is var f && Directory.Exists(f) ? Directory.GetDirectories(f, mask) : [];
    }

    /// <summary>Приложение Claude на этом компьютере есть.</summary>
    public static bool Installed
    {
        get
        {
            try { return Folders(null).Any(Directory.Exists); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return false; }
        }
    }

    readonly Dictionary<string, (DateTime Time, Limits? Found)> read = [];
    long looked = long.MinValue / 2;
    Limits? last;

    /// <summary>Самая свежая запись. Файл меняется раз в 10 минут и реже, поэтому на диск ходим раз в 15 секунд.</summary>
    public Limits? Latest()
    {
        if (Environment.TickCount64 - looked < LookMs) return last;
        looked = Environment.TickCount64;
        try { last = Folders(local).Select(f => Look(Path.Combine(f, FileName))).OfType<Limits>().MaxBy(l => l.At); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { } // приложения нет или оно ставится
        return last;
    }

    Limits? Look(string path)
    {
        var known = read.GetValueOrDefault(path);
        try
        {
            if (!File.Exists(path)) { read.Remove(path); return null; }
            var time = File.GetLastWriteTimeUtc(path);
            if (time == known.Time) return known.Found;
            known = (time, Read(path));
            read[path] = known;
        }
        catch (JsonException) { } // застали на середине записи: остаётся прежнее, потом прочитаем ещё раз
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        return known.Found;
    }

    /// <summary>Последняя запись файла. null - записей нет или формат стал другим.</summary>
    public static Limits? Read(string path)
    {
        using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        if (file.Length > MaxSize) return null;
        using var doc = JsonDocument.Parse(file);
        if (doc.RootElement.ValueKind != JsonValueKind.Object || !doc.RootElement.TryGetProperty("samples", out var samples) || samples.ValueKind != JsonValueKind.Array) return null;
        var future = DateTimeOffset.UtcNow.ToUnixTimeSeconds() + 300;
        Limits? best = null;
        // Аккаунтов может быть несколько вперемешку: берём запись новее всех, чья бы она ни была.
        foreach (var s in samples.EnumerateArray())
        {
            if (s.ValueKind != JsonValueKind.Object || Number(s, "t") is not { } ms || !s.TryGetProperty("u", out var u) || u.ValueKind != JsonValueKind.Object) continue;
            var at = (long)(ms / 1000);
            if (at <= 0 || at > future || at <= best?.At) continue;
            var (hours, week) = (One("fh"), One("sd"));
            if (hours != null || week != null) best = new(hours, week);

            Limit? One(string name) => Number(u, name) is >= 0 and var used ? new Limit(used, 0) { At = at, FromApp = true } : null;
        }
        return best;
    }

    static double? Number(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number && v.TryGetDouble(out var x) && double.IsFinite(x) ? x : null;
}
