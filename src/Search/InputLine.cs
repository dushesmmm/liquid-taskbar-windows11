namespace WindowsBar.Search;

/// <summary>Строка ввода: текст и курсор. Живёт, пока открыт «Пуск», никуда не пишется.</summary>
sealed class InputLine
{
    const int Max = 100;

    public string Text { get; private set; } = "";
    public int Caret { get; private set; }
    /// <summary>После Ctrl+A: следующий символ заменит всё.</summary>
    public bool AllSelected { get; private set; }

    public void SelectAll() => AllSelected = Text.Length > 0;

    public void Insert(string s)
    {
        DropSelected();
        s = string.Concat(s.Where(c => !char.IsControl(c)));
        s = s[..Math.Min(s.Length, Max - Text.Length)];
        Text = Text.Insert(Caret, s);
        Caret += s.Length;
    }

    public void Backspace(bool word)
    {
        if (DropSelected() || Caret == 0) return;
        var from = Caret - 1;
        if (word) while (from > 0 && !(Text[from - 1] == ' ' && Text[from] != ' ')) from--;
        Text = Text.Remove(from, Caret - from);
        Caret = from;
    }

    public void Delete()
    {
        if (!DropSelected() && Caret < Text.Length) Text = Text.Remove(Caret, 1);
    }

    public void MoveTo(int caret)
    {
        AllSelected = false;
        Caret = Math.Clamp(caret, 0, Text.Length);
    }

    bool DropSelected()
    {
        if (!AllSelected) return false;
        (Text, Caret, AllSelected) = ("", 0, false);
        return true;
    }
}
