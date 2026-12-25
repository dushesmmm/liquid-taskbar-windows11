using System.Text.Json;
using Microsoft.Win32;

namespace WindowsBar.Search;

/// <summary>Что запускают чаще. Начальные числа берём у Windows, дальше считаем свои запуски. Сами запросы не храним.</summary>
sealed class Usage
{
    const string Assist = @"Software\Microsoft\Windows\CurrentVersion\Explorer\UserAssist\{CEBFF5CD-ACE2-4F4F-9178-9926F41749EA}\Count";
    static readonly string FilePath = Path.Combine(Settings.Folder, "launches.json");
    readonly Dictionary<string, int> windows = new(StringComparer.OrdinalIgnoreCase);
    readonly Dictionary<string, int> own;

    public Usage()
    {
        own = Load();
        using var key = Registry.CurrentUser.OpenSubKey(Assist);
        foreach (var name in key?.GetValueNames() ?? [])
            if (key!.GetValue(name) is byte[] { Length: >= 8 } b) windows[Rot13(name)] = BitConverter.ToInt32(b, 4);
    }

    static Dictionary<string, int> Load()
    {
        try
        {
            if (File.Exists(FilePath)) return new(JsonSerializer.Deserialize(File.ReadAllText(FilePath), Json.Default.DictionaryStringInt32) ?? [], StringComparer.OrdinalIgnoreCase);
        }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException) { Log.Error(e); }
        return new(StringComparer.OrdinalIgnoreCase);
    }

    public int Count(string launch, string? id) =>
        3 * own.GetValueOrDefault(launch) + (id == null ? 0 : windows.GetValueOrDefault(id));

    /// <summary>Прибавка к похожести: частое выше, но не выше точного совпадения.</summary>
    public int Bonus(string launch, string? id) => (int)Math.Min(22, 4 * Math.Log2(1 + Count(launch, id)));

    public void Add(string launch)
    {
        own[launch] = own.GetValueOrDefault(launch) + 1;
        try
        {
            Directory.CreateDirectory(Settings.Folder);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(own, Json.Default.DictionaryStringInt32));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Log.Error(e); }
    }

    static string Rot13(string s) => string.Concat(s.Select(c => c switch
    {
        >= 'a' and <= 'z' => (char)((c - 'a' + 13) % 26 + 'a'),
        >= 'A' and <= 'Z' => (char)((c - 'A' + 13) % 26 + 'A'),
        _ => c,
    }));
}
