using System.Text.RegularExpressions;

namespace WindowsBar.Search;

/// <summary>Как программы называют в жизни: ds, дс, тг, вскод. Слова лежат в `NicknameList`, первые буквы понимаем для любых программ.</summary>
static partial class Nicknames
{
    const int Exact = 100, Begun = 84, Initials = 84, HeardInitials = 74;

    static readonly Dictionary<string, string[]> ByName = NicknameList.Apps
        .SelectMany(a => a.Names.Split('|').Select(n => (Name: n, Words: a.Words.Split(' '))))
        .GroupBy(a => a.Name).ToDictionary(g => g.Key, g => g.SelectMany(a => a.Words).ToArray());

    /// <summary>0 - не сокращение этой программы.</summary>
    public static int Score(string name, Matcher m)
    {
        var (q, swapped) = (Join(m.Query), Join(m.Swapped));
        if (q.Length < 2) return 0;
        var bare = Bare(name);
        var best = 0;
        foreach (var word in ByName.GetValueOrDefault(bare) ?? [])
        {
            if (word == q) return Exact;
            if (word == swapped) best = Exact - 2;
            else if (q.Length > 2 && word.Length > 3 && (word.StartsWith(q) || word.StartsWith(swapped))) best = Math.Max(best, Begun);
        }
        if (best > 0) return best;
        // WebStorm - ws и «вс», Epic Games Launcher - egl.
        var words = Words().Matches(name).Select(w => w.Value).ToList();
        if (words.Count < 2) return 0;
        var letters = string.Concat(words.Select(w => char.ToLowerInvariant(w[0])));
        if (letters == q) return Initials;
        if (letters == swapped) return Initials - 3;
        return string.Concat(words.Select(w => Matcher.Sound(w.ToLowerInvariant())).Where(w => w.Length > 0).Select(w => w[0])) == m.Heard ? HeardInitials : 0;
    }

    /// <summary>Сайт по точному сокращению: вк, ют, гх.</summary>
    public static (string Title, string Address)? Site(Matcher m)
    {
        var (q, swapped) = (Join(m.Query), Join(m.Swapped));
        if (q.Length < 2) return null;
        foreach (var query in new[] { q, swapped })
            foreach (var (title, address, words) in NicknameList.Sites)
                if (words.Split(' ').Contains(query)) return (title, address);
        return null;
    }

    static string Join(string s) => s.Replace(" ", "").Replace("-", "");

    /// <summary>Имя без издателя, версии и скобок: «Adobe Photoshop 2025» - photoshop.</summary>
    static string Bare(string name)
    {
        var s = Extra().Replace(name.ToLowerInvariant().Replace('ё', 'е'), " ").Trim();
        s = Maker().Replace(s, "");
        return Version().Replace(s, "").Trim();
    }

    [GeneratedRegex(@"\(.*?\)|[®™]|\s+")] private static partial Regex Extra();
    [GeneratedRegex(@"^(adobe|microsoft|jetbrains|autodesk|blackmagic) ")] private static partial Regex Maker();
    [GeneratedRegex(@"( (v?\d[\d.]*|cc|x64|desktop|community|professional|ultimate|edition))+$")] private static partial Regex Version();
    // Слово начинается после пробела или с большой буквы: WebStorm - два слова. Цифры не считаем.
    [GeneratedRegex(@"\p{Lu}+(?!\p{Ll})|\p{Lu}?\p{Ll}+")] private static partial Regex Words();
}
