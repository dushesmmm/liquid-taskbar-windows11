using System.Globalization;
using System.Text;

namespace WindowsBar.Search;

/// <summary>Что набрано в калькуляторе. Живёт, пока работает бар: закрыл окошко, открыл - пример на месте.</summary>
sealed class CalcInput
{
    const int MaxLength = 60;
    public const int MaxHistory = 50;
    const string Signs = "+-*/^";

    /// <summary>Пример как есть: точка в дробях, * и /.</summary>
    public string Text { get; private set; } = "";
    /// <summary>Нажали «=»: на экране ответ, следующая цифра начнёт новый пример.</summary>
    public bool Done { get; private set; }
    /// <summary>Сначала свежие.</summary>
    public List<(string Text, double Answer)> History { get; } = [];

    char Last => Text.Length > 0 ? Text[^1] : '\0';
    bool AfterValue => char.IsAsciiDigit(Last) || Last is ')' or '%' or '.';

    /// <summary>Ответ по тому, что уже набрано. null - считать пока нечего.</summary>
    public double? Answer
    {
        get
        {
            var t = Text.TrimEnd('+', '-', '*', '/', '^', '(');
            return t.Length == 0 ? null : Calculator.Value(t + new string(')', Math.Max(0, Open(t))));
        }
    }

    /// <summary>Есть что считать, а не одно число.</summary>
    public bool IsSum => Text.IndexOfAny([.. Signs, '%'], Math.Min(1, Text.Length)) > 0;

    static int Open(string t) => t.Count(c => c == '(') - t.Count(c => c == ')');

    /// <returns>false - такая клавиша калькулятору не нужна.</returns>
    public bool Press(char c)
    {
        c = c switch { ',' => '.', '×' or 'x' or 'X' or 'х' or 'Х' => '*', '÷' or ':' => '/', '−' => '-', '\r' => '=', _ => c };
        switch (c)
        {
            case '=': Solve(); return true;
            case 'C': (Text, Done) = ("", false); return true;
            case '\b':
                Text = Done || Text.Length == 0 ? "" : Text[..^1];
                Done = false;
                return true;
            case >= '0' and <= '9' or '.' or '(' or ')' or 'p' or '%': break;
            default:
                if (!Signs.Contains(c)) return false;
                break;
        }
        if (Done) // со знака продолжаем ответ, с цифры начинаем заново
        {
            Text = (Signs.Contains(c) || c == '%') && Answer is { } was ? Raw(was) : "";
            Done = false;
        }
        if (c == 'p') c = Open(Text) > 0 && AfterValue ? ')' : '(';
        if (Text.Length < MaxLength) Add(c);
        return true;
    }

    void Add(char c)
    {
        switch (c)
        {
            case '.':
                var number = Text[(Text.LastIndexOfAny([.. Signs, '(', ')', '%']) + 1)..];
                if (number.Contains('.')) return;
                if (number.Length == 0) Text += Last is ')' or '%' ? "*0" : "0";
                break;
            case '(':
                if (AfterValue) Text += '*';
                break;
            case ')' when !AfterValue || Open(Text) <= 0:
            case '%' when !AfterValue || Last == '%':
                return;
            case >= '0' and <= '9':
                if (Last is ')' or '%') Text += '*';
                else if (Last == '0' && (Text.Length == 1 || !char.IsAsciiDigit(Text[^2]) && Text[^2] != '.')) Text = Text[..^1]; // 05 - это 5
                break;
            case '-' when Last is '*' or '/' or '^' or '(' or '\0': break; // минус у числа
            default:
                if (!Signs.Contains(c)) break;
                Text = Text.TrimEnd(Signs.ToCharArray()); // передумали со знаком
                if (!AfterValue) return;
                break;
        }
        Text += c;
    }

    void Solve()
    {
        if (Done || Answer is not { } answer) return;
        var t = Text.TrimEnd('+', '-', '*', '/', '^', '(');
        Text = t + new string(')', Math.Max(0, Open(t))); // «(2+3» записываем как «(2+3)»
        Done = true;
        if (!IsSum) return;
        History.RemoveAll(h => h.Text == Text);
        History.Insert(0, (Text, answer));
        if (History.Count > MaxHistory) History.RemoveAt(MaxHistory);
    }

    /// <summary>Вернуть старый пример.</summary>
    /// <param name="done">Сразу с ответом.</param>
    public void Recall(string text, bool done) => (Text, Done) = (text, done);

    /// <summary>Вставить из буфера: число или целый пример, лишнее пропускаем.</summary>
    public void Paste(string text)
    {
        // В «1 250,50 ₽» нужны только цифры. В русской записи точка и запятая - дробь, в других запятая делит тысячи.
        if (!Lang.IsRussian) text = System.Text.RegularExpressions.Regex.Replace(text, @"(?<=\d),(?=\d{3}(?!\d))", "");
        foreach (var c in text.Trim().Take(MaxLength)) if (c is not ('=' or '\r' or '\n' or 'C' or 'p' or '\b')) Press(c);
    }

    static string Raw(double v)
    {
        if (v != 0 && Math.Abs(v) >= 1e15)
        {
            var e = v.ToString("0.######E+0", CultureInfo.InvariantCulture).Split("E+");
            return $"{e[0]}*10^{e[1]}";
        }
        return Math.Round(v, 10).ToString("0.##########", CultureInfo.InvariantCulture);
    }

    /// <summary>Для глаз: 1250*12.5 - это «1 250 × 12,5».</summary>
    public static string Pretty(string text)
    {
        var o = new StringBuilder();
        for (var i = 0; i < text.Length;)
        {
            if (char.IsAsciiDigit(text[i]))
            {
                var from = i;
                while (i < text.Length && char.IsAsciiDigit(text[i])) i++;
                var fraction = from > 0 && text[from - 1] == '.';
                o.Append(fraction ? text[from..i] : Group(text[from..i]));
                continue;
            }
            var c = text[i++];
            var unary = c == '-' && (i == 1 || "+-*/^(".Contains(text[i - 2]));
            o.Append(c switch
            {
                '.' => Lang.Culture.NumberFormat.NumberDecimalSeparator,
                '*' => " × ", '/' => " ÷ ", '+' => " + ",
                '-' => unary ? "−" : " − ",
                _ => c.ToString(),
            });
        }
        return o.ToString();
    }

    static string Group(string digits)
    {
        var space = Lang.Culture.NumberFormat.NumberGroupSeparator.Replace('\u202F', '\u00A0');
        for (var i = digits.Length - 3; i > 0; i -= 3) digits = digits.Insert(i, space);
        return digits;
    }
}
