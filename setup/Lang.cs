using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Linq;

// Те же таблицы, что у бара: src\Languages. Язык - прежний выбор или как в Windows, незнакомый - английский.
static class Lang
{
    static Dictionary<string, string> words = new Dictionary<string, string>();
    public static string Code = "ru";

    static Stream Table(string code) { return Assembly.GetExecutingAssembly().GetManifestResourceStream("lang." + code); }

    /// <summary>Код языка и как он называет себя сам.</summary>
    public static IEnumerable<KeyValuePair<string, string>> All
    {
        get
        {
            foreach (var code in Assembly.GetExecutingAssembly().GetManifestResourceNames().Where(n => n.StartsWith("lang.")).Select(n => n.Substring(5)).OrderBy(c => c != "en").ThenBy(c => c))
            {
                string name;
                yield return new KeyValuePair<string, string>(code, Read(code).TryGetValue("Русский", out name) ? name : code);
            }
            yield return new KeyValuePair<string, string>("ru", "Русский");
        }
    }

    /// <param name="saved">Язык из настроек бара, если он уже выбран.</param>
    public static void Start(string saved)
    {
        // LIQUID_LANG - для проверки.
        Use(Environment.GetEnvironmentVariable("LIQUID_LANG") ?? saved ?? CultureInfo.CurrentUICulture.TwoLetterISOLanguageName);
    }

    public static void Use(string want)
    {
        if (want != "ru") using (var s = Table(want)) if (s == null) want = "en";
        Code = want;
        words = Read(want);
    }

    static Dictionary<string, string> Read(string code)
    {
        var found = new Dictionary<string, string>();
        using (var s = Table(code))
        {
            if (s == null) return found;
            string line;
            var text = new StreamReader(s);
            while ((line = text.ReadLine()) != null)
            {
                var at = line.IndexOf(" = ", StringComparison.Ordinal);
                if (at > 0 && line[0] != '#') found[line.Substring(0, at)] = line.Substring(at + 3).Replace("\\n", "\n");
            }
        }
        return found;
    }

    public static string T(string russian) { string t; return words.TryGetValue(russian.Replace("\n", "\\n"), out t) || words.TryGetValue(russian, out t) ? t : russian; }
}
