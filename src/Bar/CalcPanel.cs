using System.Numerics;
using Vortice.DirectWrite;
using Windows.UI.Composition;
using WindowsBar.Apps;
using WindowsBar.Graphics;
using WindowsBar.Native;
using WindowsBar.Search;

namespace WindowsBar.Bar;

/// <summary>Стеклянный калькулятор вместо родного. Считает сразу, пока набираешь, понимает клавиатуру.</summary>
sealed class CalcPanel : GlassPopup
{
    const float Inset = 18, Gap = 8, Screen0 = 112, Wide = 4 * CalcKey.Size + 3 * Gap;
    const float Big = 42, Least = 18, Small = 15;
    static CalcInput? kept;

    // Знаки - из шрифта значков Windows: у букв «+» и «×» разная толщина.
    static readonly (char Code, string Face, bool Icon, CalcTone Tone)[] Keys =
    [
        ('C', "C", false, CalcTone.Sign), ('p', "( )", false, CalcTone.Sign), ('%', "%", false, CalcTone.Sign), ('/', "\uE94A", true, CalcTone.Sign),
        ('7', "7", false, 0), ('8', "8", false, 0), ('9', "9", false, 0), ('*', "\uE947", true, CalcTone.Sign),
        ('4', "4", false, 0), ('5', "5", false, 0), ('6', "6", false, 0), ('-', "\uE949", true, CalcTone.Sign),
        ('1', "1", false, 0), ('2', "2", false, 0), ('3', "3", false, 0), ('+', "\uE948", true, CalcTone.Sign),
        ('0', "0", false, 0), ('.', "", false, 0), ('\b', "\uE94F", true, 0), ('=', "\uE94E", true, CalcTone.Equals),
    ];

    readonly CalcInput input;
    readonly List<CalcKey> keys = [];
    readonly ContainerVisual pad = Gfx.Compositor.CreateContainerVisual();
    readonly CalcHistory history;
    readonly StartButton clock, clear;
    bool past; // вместо клавиш показана история
    readonly ContainerVisual screen = Gfx.Compositor.CreateContainerVisual();
    string big = "", small = "";

    /// <summary>Это калькулятор Windows, и вместо него просили наш.</summary>
    public static bool Replaces(string? launch) =>
        Settings.Current.OwnCalculator && launch?.Contains("Microsoft.WindowsCalculator_", StringComparison.OrdinalIgnoreCase) == true;

    public static void Open(Anchor at) => new CalcPanel(at).Open();

    /// <summary>Из «Пуска»: по центру над баром.</summary>
    public static void Open(BarWindow bar)
    {
        var s = bar.Screen;
        var o = Settings.Current;
        Open(new Anchor(s, (s.Bounds.Left + s.Bounds.Right) / 2f, s.Floor - (o.BarHeight + o.BarGap + Metrics.Gap) * s.Scale, null));
    }

    CalcPanel(Anchor at) : base(new(Wide + 2 * Inset, Screen0 + 5 * CalcKey.Size + 4 * Gap + Inset), at, "Бар: калькулятор")
    {
        if (kept == null) CalcHistory.Load(kept = new());
        input = kept;
        screen.Size = new(Size.X, Screen0);
        screen.Clip = Gfx.Compositor.CreateInsetClip();
        Panel.Content.Children.InsertAtTop(screen);
        for (var i = 0; i < Keys.Length; i++)
        {
            var (code, face, icon, tone) = Keys[i];
            if (code == '.') face = Lang.Culture.NumberFormat.NumberDecimalSeparator;
            var k = new CalcKey(code, face, icon, tone, new(Inset + i % 4 * (CalcKey.Size + Gap), Screen0 + i / 4 * (CalcKey.Size + Gap)), Look, Scale);
            pad.Children.InsertAtTop(k.Root);
            keys.Add(k);
        }
        pad.Size = Size;
        pad.CenterPoint = new(Size.X / 2, (Size.Y + Screen0) / 2, 0);
        history = new(input, new(Inset - 4, Screen0), new(Wide + 8, Size.Y - Screen0 - Inset + 4), Look, Scale);
        history.Root.Opacity = 0;
        clock = new("\uE81C", new(Inset - 8, 10), Look, Scale);
        clear = new("\uE74D", new(Inset - 8 + StartButton.Size + 2, 10), Look, Scale);
        clear.Root.Opacity = 0;
        foreach (var v in new Visual[] { pad, history.Root, clock.Root, clear.Root }) Panel.Content.Children.InsertAtTop(v);
        Draw(jump: false);
    }

    /// <param name="jump">Показать ответ с подскоком: нажали «=».</param>
    void Draw(bool jump)
    {
        var answer = input.Answer;
        var solved = answer is { } v ? Calculator.Format(v) : T("Не считается");
        var text = input.Text.Length == 0 ? "0" : CalcInput.Pretty(input.Text);
        var (nowBig, nowSmall) = input.Done ? (solved, input.IsSum ? text + " =" : "")
            : (text, input.IsSum && answer != null ? "= " + solved : "");
        // Набрали целиком, а числа нет: поделили на ноль.
        if (!input.Done && input.IsSum && answer == null && char.IsAsciiDigit(input.Text[^1])) nowSmall = solved;
        if (nowBig == big && nowSmall == small) return;
        (big, small) = (nowBig, nowSmall);
        screen.Children.RemoveAll();

        var size = Big;
        while (size > Least && TextVisual.Measure(big, size) > Wide - 8) size -= 2;
        var top = Write(Tail(small, Small, Wide - 80), Small, 28);
        top.Root.Opacity = 0.65f;
        var main = Write(Tail(big, size, Wide - 8), size, 76);
        if (!jump || !Motion.Enabled) return;
        var rest = main.Root.Offset;
        main.Root.Offset = rest + new Vector3(0, 16, 0);
        main.Root.Opacity = 0;
        Motion.Offset(main.Root, rest);
        Motion.Fade(main.Root, 1, 160);
    }

    // Строка прижата вправо, middle - её середина по высоте.
    TextVisual Write(string s, float size, float middle)
    {
        var t = new TextVisual(size, size > 24 ? FontWeight.Light : FontWeight.Normal, Look.Text, Scale, font: size > 24 ? "Segoe UI Variable Display" : "Segoe UI Variable Text");
        t.Set(s);
        t.Place(Size.X - Inset - 6 - t.Size.X, middle - t.Size.Y / 2);
        screen.Children.InsertAtTop(t.Root);
        return t;
    }

    // Не влезло - видно конец, туда и печатают.
    static string Tail(string s, float size, float room)
    {
        if (TextVisual.Measure(s, size) <= room) return s;
        while (s.Length > 1 && TextVisual.Measure("…" + s, size) > room) s = s[1..];
        return "…" + s;
    }

    void Press(char c)
    {
        var was = input.Done;
        if (!input.Press(c)) return;
        if (past) Turn(false);
        Draw(jump: input.Done && !was);
        if (input.Done && !was && input.IsSum) CalcHistory.Save(input);
    }

    /// <summary>Клавиши уходят вглубь, на их место встаёт история, и обратно.</summary>
    void Turn(bool on)
    {
        past = on;
        if (on) history.Fill();
        Motion.Fade(pad, on ? 0 : 1, 140);
        Motion.Scale(pad, new Vector2(on ? 0.94f : 1));
        Motion.Fade(history.Root, on ? 1 : 0, 140);
        Motion.Fade(clear.Root, on && input.History.Count > 0 ? 1 : 0, 140);
    }

    protected override void Hover(Vector2 p)
    {
        clock.Light(clock.Has(p));
        clear.Light(past && clear.Has(p));
        if (past) history.Hover(p); else keys.ForEach(k => k.Light(k.Has(p)));
    }

    protected override void Scroll(float notches) { if (past) history.Scroll(notches); }

    protected override void Click(Vector2 p)
    {
        if (clock.Has(p)) Turn(!past);
        else if (past && clear.Has(p)) { input.History.Clear(); CalcHistory.Save(input); Turn(false); }
        else if (past) { if (history.At(p) is >= 0 and var i) Recall(i, solve: true); }
        else if (keys.Find(k => k.Has(p)) is { } key) { key.Press(); Press(key.Code); }
    }

    protected override void RightClick(Vector2 p) =>
        GlassMenu.Open([new(T("Скопировать ответ"), Copy), new(T("Вставить"), Paste)], PointAt(p, keep: true));

    /// <param name="solve">Сразу с ответом, иначе пример можно править.</param>
    void Recall(int i, bool solve)
    {
        input.Recall(input.History[i].Text, solve);
        if (past) Turn(false);
        Draw(jump: solve);
    }

    void Copy()
    {
        if (input.Answer is { } v) Clipboard.Write(Hwnd, Calculator.Format(v));
    }

    void Paste()
    {
        input.Paste(Clipboard.Read(Hwnd) ?? "");
        Draw(jump: false);
    }

    protected override void Char(char c)
    {
        switch (c)
        {
            case '\x03': Copy(); return;  // Ctrl+C
            case '\x16': Paste(); return; // Ctrl+V
            case 'C' or 'p': return;      // так внутри зовутся кнопки «C» и скобки
        }
        var code = c switch { ',' => '.', '\r' => '=', 'x' or 'X' or 'х' or 'Х' => '*', '(' or ')' => 'p', _ => c };
        keys.Find(k => k.Code == code)?.Press();
        Press(c);
    }

    protected override void Key(nint key)
    {
        if (key == 0x2E) { keys[0].Press(); Press('C'); } // Delete
        else if (key == 0x26 && input.History.Count > 0) // вверх: прошлые примеры по очереди
            Recall((input.History.FindIndex(h => h.Text == input.Text) + 1) % input.History.Count, solve: false);
    }

    // Из истории Esc возвращает к клавишам.
    protected override void Escape() { if (past) Turn(false); else base.Escape(); }
}
