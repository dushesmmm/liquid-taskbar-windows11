using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace WindowsBar.Sys;

/// <summary>Один лимит: сколько процентов потрачено и когда он обнулится (секунды Unix, 0 - неизвестно).</summary>
sealed record Limit(double Used, long Reset)
{
    /// <summary>Когда это число было верным, секунды Unix.</summary>
    [JsonIgnore] public long At { get; init; }
    /// <summary>Число из приложения Claude, а не из Claude Code.</summary>
    [JsonIgnore] public bool FromApp { get; init; }
    /// <summary>Потрачено, 0..1. Срок вышел - снова ноль.</summary>
    [JsonIgnore] public double Spent => Reset != 0 && DateTimeOffset.UtcNow.ToUnixTimeSeconds() >= Reset ? 0 : Math.Clamp(Used / 100, 0, 1);
}

sealed record Limits(Limit? Hours, Limit? Week)
{
    [JsonIgnore] public long At => Math.Max(Hours?.At ?? 0, Week?.At ?? 0);
}

/// <summary>Сколько потрачено из лимита Claude. Числа даёт строка состояния Claude Code (запускает нас с --claude-status) и приложение Claude (<see cref="ClaudeApp"/>), берём те, что свежее.</summary>
sealed class ClaudeLimits
{
    const string Flag = "--claude-status";
    static readonly string FilePath = Path.Combine(Settings.Folder, "claude-limits.json");
    static readonly string ClaudeSettings = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), @".claude\settings.json");
    static readonly JsonSerializerOptions Pretty = new() { WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    const long HoursLong = 5 * 3600, WeekLong = 7 * 24 * 3600;

    /// <summary>Claude Code на этом компьютере есть: без него подключать нечего.</summary>
    public static bool HasCode => Demo.On || Directory.Exists(Path.GetDirectoryName(ClaudeSettings));

    readonly ClaudeApp app = new();
    Limits? code;
    DateTime seen;
    public Limits? Now { get; private set; }

    /// <summary>Перечитать, если появилось новое.</summary>
    public void Refresh()
    {
        if (Demo.On) { Now = Environment.GetEnvironmentVariable("WINDOWSBAR_DEMO_BLANK") != null ? null : Demo.Limits; return; }
        ReadCode();
        Now = Merge(code, app.Latest(), DateTimeOffset.UtcNow.ToUnixTimeSeconds());
    }

    void ReadCode()
    {
        try
        {
            var time = File.GetLastWriteTimeUtc(FilePath);
            if (time == seen) return;
            seen = time;
            code = File.Exists(FilePath) ? JsonSerializer.Deserialize(File.ReadAllText(FilePath), Json.Default.Limits) : null;
            var at = new DateTimeOffset(time).ToUnixTimeSeconds();
            if (code != null) code = new(code.Hours is { } h ? h with { At = at } : null, code.Week is { } w ? w with { At = at } : null);
        }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException) { Log.Error(e); }
    }

    /// <summary>По каждому лимиту - число свежее. null - верных чисел нет.</summary>
    public static Limits? Merge(Limits? code, Limits? app, long now)
    {
        var both = new Limits(Pick(code?.Hours, app?.Hours, HoursLong, now), Pick(code?.Week, app?.Week, WeekLong, now));
        return both.Hours == null && both.Week == null ? null : both;
    }

    static Limit? Pick(Limit? code, Limit? app, long length, long now)
    {
        if (app == null || code != null && code.At >= app.At) return code;
        // Claude Code назвал время сброса, и запись приложения сделана до него: срок тот же. Стало меньше - это другой аккаунт.
        if (code != null && code.Reset > app.At && app.Used >= code.Used - 1) return app with { Reset = code.Reset };
        // Когда сброс, приложение не говорит. Но дольше самого срока число верным быть не может.
        return now - app.At < length ? app : code;
    }

    /// <summary>Режим --claude-status: из присланного сохраняем только лимиты, остальное не читаем.</summary>
    public static void Receive(Stream input)
    {
        using var doc = JsonDocument.Parse(input);
        if (!doc.RootElement.TryGetProperty("rate_limits", out var r) || r.ValueKind != JsonValueKind.Object) return;
        var limits = new Limits(One("five_hour"), One("seven_day"));
        if (limits.Hours == null && limits.Week == null) return;
        Directory.CreateDirectory(Settings.Folder);
        var temp = $"{FilePath}.{Environment.ProcessId}"; // сессий может быть несколько сразу
        File.WriteAllText(temp, JsonSerializer.Serialize(limits, Json.Default.Limits));
        File.Move(temp, FilePath, true);

        Limit? One(string name) =>
            r.TryGetProperty(name, out var l) && l.ValueKind == JsonValueKind.Object
            && l.TryGetProperty("used_percentage", out var used) && l.TryGetProperty("resets_at", out var reset)
                ? new(used.GetDouble(), (long)reset.GetDouble()) : null;
    }

    /// <summary>null - в настройках Claude Code уже чужая строка состояния, её не трогаем.</summary>
    public static bool? Connected
    {
        get
        {
            if (Demo.On) return true;
            try { return Read()["statusLine"] is not { } line ? false : line.ToJsonString().Contains(Flag) ? true : null; }
            catch (Exception e) when (e is IOException or JsonException or InvalidOperationException) { return null; }
        }
    }

    /// <summary>Только по нажатию пользователя. Прежние настройки остаются рядом, в settings.json.windows-bar-backup.</summary>
    public static void Connect(bool on)
    {
        try
        {
            if (Connected != !on) return;
            var root = Read();
            if (on)
                root["statusLine"] = new JsonObject
                {
                    ["type"] = "command",
                    ["command"] = $"\"{Environment.ProcessPath!.Replace('\\', '/')}\" {Flag}",
                };
            else root.Remove("statusLine");
            if (File.Exists(ClaudeSettings)) File.Copy(ClaudeSettings, ClaudeSettings + ".windows-bar-backup", true);
            File.WriteAllText(ClaudeSettings + ".new", root.ToJsonString(Pretty));
            File.Move(ClaudeSettings + ".new", ClaudeSettings, true);
        }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException) { Log.Error(e); }
    }

    /// <summary>При удалении: убрать строку, только если она ведёт на этот самый файл, а не на другую копию бара.</summary>
    public static void Forget()
    {
        try
        {
            var command = Read()["statusLine"]?["command"]?.ToString() ?? "";
            if (command.Contains(Environment.ProcessPath!.Replace('\\', '/'), StringComparison.OrdinalIgnoreCase)) Connect(false);
        }
        catch (Exception e) when (e is IOException or JsonException or InvalidOperationException) { Log.Error(e); }
    }

    static JsonObject Read() => File.Exists(ClaudeSettings) ? JsonNode.Parse(File.ReadAllText(ClaudeSettings))!.AsObject() : [];
}
