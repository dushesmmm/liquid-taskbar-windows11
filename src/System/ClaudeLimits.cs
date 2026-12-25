using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace WindowsBar.Sys;

/// <summary>Один лимит: сколько процентов потрачено и когда он обнулится (секунды Unix).</summary>
sealed record Limit(double Used, long Reset)
{
    /// <summary>Потрачено, 0..1. Срок вышел - снова ноль.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public double Spent => DateTimeOffset.UtcNow.ToUnixTimeSeconds() >= Reset ? 0 : Math.Clamp(Used / 100, 0, 1);
}

sealed record Limits(Limit? Hours, Limit? Week);

/// <summary>Сколько потрачено из лимита Claude. Его знает только строка состояния Claude Code: она запускает нас с --claude-status и отдаёт числа.</summary>
sealed class ClaudeLimits
{
    const string Flag = "--claude-status";
    static readonly string FilePath = Path.Combine(Settings.Folder, "claude-limits.json");
    static readonly string ClaudeSettings = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), @".claude\settings.json");
    static readonly JsonSerializerOptions Pretty = new() { WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    DateTime seen;
    public Limits? Now { get; private set; }

    /// <summary>Перечитать, если Claude Code прислал новое.</summary>
    public void Refresh()
    {
        if (Demo.On) { Now = Demo.Limits; return; }
        try
        {
            var time = File.GetLastWriteTimeUtc(FilePath);
            if (time == seen) return;
            seen = time;
            Now = File.Exists(FilePath) ? JsonSerializer.Deserialize(File.ReadAllText(FilePath), Json.Default.Limits) : null;
        }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException) { Log.Error(e); }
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
