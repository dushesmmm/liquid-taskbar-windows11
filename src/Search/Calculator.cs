using System.Globalization;

namespace WindowsBar.Search;

/// <summary>Счёт в строке поиска: + - * / ^, скобки, проценты, запятая или точка.</summary>
static class Calculator
{
    static CultureInfo Ru => Lang.Culture;

    /// <summary>null - это не пример.</summary>
    public static string? Solve(string text)
    {
        // У нас запятая отделяет дробь, у остальных - тысячи: 1,250.
        if (!Lang.IsRussian) text = System.Text.RegularExpressions.Regex.Replace(text, @"(?<=\d),(?=\d{3}(?!\d))", "");
        var s = text.Replace(" ", "").TrimEnd('=').Replace(',', '.').Replace('х', '*').Replace('x', '*').Replace('×', '*').Replace('÷', '/').Replace(':', '/');
        if (s.Length < 3 || !s.Any(char.IsDigit) || s.IndexOfAny(['+', '-', '*', '/', '^', '%'], 1) < 0) return null;
        return Value(s) is { } v ? Format(v) : null;
    }

    public static string Format(double v) =>
        Math.Abs(v) >= 1e15 ? v.ToString("0.######E+0", Ru) : Math.Round(v, 10).ToString("#,0.##########", Ru).Replace('\u00A0', ' ');

    /// <summary>Посчитать запись с точкой в дробях и знаками + - * / ^ %. null - ошибка или деление на ноль.</summary>
    public static double? Value(string s)
    {
        var i = 0;
        try
        {
            var v = Sum();
            return i != s.Length || double.IsNaN(v) || double.IsInfinity(v) ? null : v;
        }
        catch (FormatException) { return null; }

        char Now() => i < s.Length ? s[i] : '\0';

        double Sum()
        {
            var v = Product(out _);
            while (Now() is '+' or '-')
            {
                var plus = s[i++] == '+';
                var r = Product(out var percent);
                if (percent) r *= v; // 200+10% = 220
                v = plus ? v + r : v - r;
            }
            return v;
        }

        double Product(out bool percent)
        {
            var v = Power(out percent);
            while (Now() is '*' or '/')
            {
                var times = s[i++] == '*';
                var r = Power(out _);
                v = times ? v * r : v / r;
                percent = false;
            }
            return v;
        }

        double Power(out bool percent)
        {
            var minus = false;
            while (Now() is '-' or '+') if (s[i++] == '-') minus = !minus;
            var v = Atom();
            if (Now() == '^') { i++; v = Math.Pow(v, Power(out _)); }
            percent = Now() == '%';
            if (percent) { i++; v /= 100; }
            return minus ? -v : v;
        }

        double Atom()
        {
            if (Now() == '(')
            {
                if (s.Take(i).Count(c => c == '(') > 50) throw new FormatException();
                i++;
                var v = Sum();
                if (Now() != ')') throw new FormatException();
                i++;
                return v;
            }
            var from = i;
            while (char.IsAsciiDigit(Now()) || Now() == '.') i++;
            return double.Parse(s.AsSpan(from, i - from), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture);
        }
    }
}
