using System.Numerics;
using Vortice.DirectWrite;
using Windows.UI.Composition;
using WindowsBar.Graphics;
using WindowsBar.Native;
using WindowsBar.Search;

namespace WindowsBar.Bar;

/// <summary>Поле ввода внутри списка, справа стрелка «готово». Секретное прячет буквы, рядом глаз.</summary>
sealed class InputRow(string hint, bool secret = false, string text = "", string glyph = "\uE72A")
{
    const float Left = 8, Button = 40, Inside = 14;
    readonly InputLine line = Start(text);
    bool open;

    public string Text => line.Text;

    static InputLine Start(string text)
    {
        var l = new InputLine();
        l.Insert(text);
        return l;
    }

    public void Draw(ContainerVisual row, Vector2 size, Theme look, float scale)
    {
        var (wide, high) = (size.X - 2 * Left, size.Y - 10);
        var box = Island.Fill(new(wide, high), 12, Gfx.Compositor.CreateColorBrush(look.Hover));
        box.Offset = new(Left, 3, 0);
        row.Children.InsertAtTop(box);
        void Glyph(string s, float middle)
        {
            var g = new TextVisual(15, FontWeight.Normal, look.Text, scale, icon: true);
            g.Set(s);
            g.Place(middle - g.Size.X / 2, 3 + (high - g.Size.Y) / 2);
            row.Children.InsertAtTop(g.Root);
        }
        if (secret) Glyph(open ? "\uED1A" : "\uE7B3", size.X - Left - 1.5f * Button);
        Glyph(glyph, size.X - Left - Button / 2);
        var room = wide - (secret ? 2 : 1) * Button - Inside;
        string Seen(string s) => open || !secret ? s : new('•', s.Length);
        // Длинный текст показываем с хвоста, до курсора.
        var from = 0;
        while (from < line.Caret && TextVisual.Measure(Seen(line.Text[from..line.Caret]), 14) > room - 4) from++;
        var t = new TextVisual(14, FontWeight.Normal, look.Text, scale);
        t.Set(line.Text.Length == 0 ? hint : Seen(line.Text[from..]), room);
        if (line.Text.Length == 0) t.Root.Opacity = 0.5f;
        t.Place(Left + Inside, 3 + (high - t.Size.Y) / 2);
        row.Children.InsertAtTop(t.Root);
        var caret = Gfx.Compositor.CreateSpriteVisual();
        caret.Brush = Gfx.Compositor.CreateColorBrush(look.Text);
        caret.Size = new(1.5f, 18);
        caret.Offset = new(MathF.Round(Left + Inside + TextVisual.Measure(Seen(line.Text[from..line.Caret]), 14)), 3 + (high - 18) / 2, 0);
        row.Children.InsertAtTop(caret);
    }

    /// <summary>true - нажали стрелку «готово».</summary>
    public bool Click(float x, float width)
    {
        if (x >= width - Left - Button) return true;
        if (secret && x >= width - Left - 2 * Button) open = !open;
        return false;
    }

    /// <summary>false - символ не наш.</summary>
    public bool Char(char c, nint owner)
    {
        switch (c)
        {
            case '\b': line.Backspace(false); break;
            case '\x7F': line.Backspace(true); break;
            case '\x16': line.Insert(Clipboard.Read(owner) ?? ""); break;
            case '\x01': line.SelectAll(); break;
            case >= ' ': line.Insert(c.ToString()); break;
            default: return false;
        }
        return true;
    }

    public bool Key(nint key)
    {
        switch (key)
        {
            case 0x2E: line.Delete(); break;
            case 0x25: line.MoveTo(line.Caret - 1); break;
            case 0x27: line.MoveTo(line.Caret + 1); break;
            case 0x24: line.MoveTo(0); break;
            case 0x23: line.MoveTo(line.Text.Length); break;
            default: return false;
        }
        return true;
    }
}
