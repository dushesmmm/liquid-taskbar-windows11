using System.Text;

namespace WindowsBar.Search;

/// <summary>Насколько запрос похож на название, 0..100. Понимает чужую раскладку, русское написание и опечатки.</summary>
sealed class Matcher
{
    const string En = "`qwertyuiop[]asdfghjkl;'zxcvbnm,.", Ru = "ёйцукенгшщзхъфывапролджэячсмитьбю";
    static readonly Dictionary<char, string> Latin = new()
    {
        ['а'] = "a", ['б'] = "b", ['в'] = "v", ['г'] = "g", ['д'] = "d", ['е'] = "e", ['ё'] = "e", ['ж'] = "zh", ['з'] = "z", ['и'] = "i",
        ['й'] = "i", ['к'] = "k", ['л'] = "l", ['м'] = "m", ['н'] = "n", ['о'] = "o", ['п'] = "p", ['р'] = "r", ['с'] = "s", ['т'] = "t",
        ['у'] = "u", ['ф'] = "f", ['х'] = "h", ['ц'] = "ts", ['ч'] = "ch", ['ш'] = "sh", ['щ'] = "sh", ['ъ'] = "", ['ы'] = "i", ['ь'] = "",
        ['э'] = "e", ['ю'] = "iu", ['я'] = "ia",
    };
    // Как слышится: chrome и «хром» становятся hrom(e).
    static readonly (string From, string To)[] Sounds =
        [("sch", "sh"), ("ck", "k"), ("ch", "h"), ("ph", "f"), ("ea", "i"), ("ee", "i"), ("oo", "u"), ("x", "ks"), ("w", "v"), ("y", "i"), ("c", "k"), ("q", "k")];

    public string Query { get; }
    /// <summary>То же самое, набранное в другой раскладке.</summary>
    public string Swapped { get; }
    readonly string sound;
    /// <summary>Запрос, как он слышится.</summary>
    public string Heard => sound;

    public Matcher(string query)
    {
        Query = Clean(query);
        Swapped = Swap(Query);
        sound = Sound(Query);
    }

    static string Clean(string s) => s.Trim().ToLowerInvariant().Replace('ё', 'е');

    static string Swap(string s)
    {
        var (from, to) = s.Any(c => c is >= 'а' and <= 'я') ? (Ru, En) : (En, Ru);
        return string.Concat(s.Select(c => from.IndexOf(c) is >= 0 and var i ? to[i] : c)).Replace('ё', 'е');
    }

    public static string Sound(string s)
    {
        var b = new StringBuilder();
        foreach (var c in s) b.Append(Latin.TryGetValue(c, out var l) ? l : c.ToString());
        foreach (var (from, to) in Sounds) b.Replace(from, to);
        for (var i = b.Length - 1; i > 0; i--) if (b[i] == b[i - 1]) b.Remove(i, 1);
        return b.ToString();
    }

    public int Score(string name)
    {
        if (Query.Length == 0) return 0;
        var n = Clean(name);
        var best = Direct(Query, n);
        if (best < 90) best = Math.Max(best, Direct(Swapped, n) - 3);
        if (best < 70 && sound.Length > 1) best = Math.Max(best, Direct(sound, Sound(n)) - 6);
        return best;
    }

    static int Direct(string q, string name)
    {
        if (q.Length == 0) return 0;
        if (name == q) return 100;
        var tail = Math.Min(8, Math.Abs(name.Length - q.Length) / 6);
        if (name.StartsWith(q)) return 92 - tail;
        var words = name.Split([' ', '-', '_', '.', '(', ')', ',', '&', '+', ':', '«', '»'], StringSplitOptions.RemoveEmptyEntries);
        if (words.Any(w => w.StartsWith(q))) return 82 - tail;
        var parts = q.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length > 1 && parts.All(p => words.Any(w => w.StartsWith(p)))) return 80 - tail;
        if (q.Length > 1 && string.Concat(words.Select(w => w[0])).StartsWith(q)) return 66 - tail;
        if (q.Length > 2 && name.Contains(q)) return 58 - tail;
        if (q.Length < 4) return 0;
        var allowed = q.Length >= 7 ? 2 : 1;
        var typos = words.Append(name).Min(w => PrefixDistance(q, w));
        return typos <= allowed ? 54 - 5 * typos - tail : 0;
    }

    // Сколько правок нужно, чтобы запрос стал началом слова. Первую букву обычно набирают верно.
    static int PrefixDistance(string q, string word)
    {
        if (word.Length < 3 || word[0] != q[0]) return 99;
        var row = new int[word.Length + 1];
        for (var j = 0; j < row.Length; j++) row[j] = j;
        for (var i = 1; i <= q.Length; i++)
        {
            var corner = row[0];
            row[0] = i;
            for (var j = 1; j <= word.Length; j++)
            {
                var next = Math.Min(Math.Min(row[j], row[j - 1]) + 1, corner + (q[i - 1] == word[j - 1] ? 0 : 1));
                (corner, row[j]) = (row[j], next);
            }
        }
        return row.Min();
    }
}
