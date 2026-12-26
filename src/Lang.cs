global using static WindowsBar.Lang;
using System.Globalization;
using System.Reflection;

namespace WindowsBar;

/// <summary>Надписи. В коде они по-русски, переводы лежат в Languages: файл на язык, строка «по-русски = перевод».
/// Язык берём из Windows, другой можно выбрать в меню бара.</summary>
static class Lang
{
    static string? loaded;
    static Dictionary<string, string> words = [];

    /// <summary>Код и название на самом языке. Новый язык появляется здесь сам, как только лёг файл.</summary>
    public static List<(string Code, string Name)> All =>
        [("ru", "Русский"), .. Assembly.GetExecutingAssembly().GetManifestResourceNames().Where(n => n.StartsWith("lang.")).Order()
            .Select(n => (n[5..], Read(n[5..]).GetValueOrDefault("Русский", n[5..])))];

    public static string Code
    {
        get
        {
            var want = Settings.Current.Language ?? CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
            return want == "ru" || Assembly.GetExecutingAssembly().GetManifestResourceInfo("lang." + want) != null ? want : "en";
        }
    }

    public static bool IsRussian => Code == "ru";

    /// <summary>Даты и числа под язык надписей.</summary>
    public static CultureInfo Culture => CultureInfo.GetCultureInfo(Code switch { "ru" => "ru-RU", "en" => "en-US", "zh" => "zh-CN", var other => other });

    /// <summary>Перевод. Нет его - остаётся русский текст.</summary>
    public static string T(string russian)
    {
        var code = Code;
        if (code == "ru") return russian;
        if (loaded != code) (words, loaded) = (Read(code), code);
        return words.GetValueOrDefault(russian, russian);
    }

    public static string T(string russian, params object[] values) => string.Format(Culture, T(russian), values);

    static Dictionary<string, string> Read(string code)
    {
        var found = new Dictionary<string, string>();
        using var file = Assembly.GetExecutingAssembly().GetManifestResourceStream("lang." + code);
        if (file == null) return found;
        using var text = new StreamReader(file);
        while (text.ReadLine() is { } line)
            if (!line.StartsWith('#') && line.IndexOf(" = ", StringComparison.Ordinal) is > 0 and var at) found[line[..at]] = line[(at + 3)..];
        return found;
    }
}
