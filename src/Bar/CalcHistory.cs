using System.Numerics;
using Vortice.DirectWrite;
using Windows.UI.Composition;
using WindowsBar.Graphics;
using WindowsBar.Search;

namespace WindowsBar.Bar;

/// <summary>Прошлые примеры калькулятора: встают на место клавиш, листаются колесом.</summary>
sealed class CalcHistory
{
    const float Row = 54;
    static readonly string FilePath = Path.Combine(Settings.Folder, "calc-history.txt");

    readonly CalcInput input;
    readonly Vector2 at, size;
    readonly Theme look;
    readonly float scale;
    readonly ContainerVisual list = Gfx.Compositor.CreateContainerVisual();
    readonly ShapeVisual mark;
    float scrolled;

    public ContainerVisual Root { get; } = Gfx.Compositor.CreateContainerVisual();

    public CalcHistory(CalcInput input, Vector2 at, Vector2 size, Theme look, float scale)
    {
        (this.input, this.at, this.size, this.look, this.scale) = (input, at, size, look, scale);
        Root.Offset = new(at, 0);
        Root.Size = size;
        Root.Clip = Gfx.Compositor.CreateInsetClip();
        mark = GlassPopup.Mark(new(size.X, Row), Metrics.Radius - 8);
        Root.Children.InsertAtTop(list);
    }

    public void Fill()
    {
        scrolled = 0;
        list.StopAnimation("Offset");
        list.Offset = default;
        list.Children.RemoveAll();
        mark.Opacity = 0;
        list.Children.InsertAtTop(mark);
        if (input.History.Count == 0)
        {
            var empty = Write(T("Пока пусто"), 14, 0.6f);
            empty.Place((size.X - empty.Size.X) / 2, (size.Y - empty.Size.Y) / 2);
        }
        for (var i = 0; i < input.History.Count; i++)
        {
            var (text, answer) = input.History[i];
            var small = Write(CalcInput.Pretty(text), 12, 0.65f);
            small.Place(size.X - 10 - small.Size.X, i * Row + 7);
            var big = Write(Calculator.Format(answer), 19, 1);
            big.Place(size.X - 10 - big.Size.X, i * Row + 23);
        }
    }

    TextVisual Write(string s, float height, float opacity)
    {
        var t = new TextVisual(height, FontWeight.Normal, look.Text, scale);
        t.Set(s, size.X - 20);
        t.Root.Opacity = opacity;
        list.Children.InsertAtTop(t.Root);
        return t;
    }

    /// <returns>Номер примера под мышью, -1 - мимо.</returns>
    public int At(Vector2 p)
    {
        p -= at;
        if (p.X < 0 || p.X >= size.X || p.Y < 0 || p.Y >= size.Y) return -1;
        var i = (int)((p.Y + scrolled) / Row);
        return i < input.History.Count ? i : -1;
    }

    public void Hover(Vector2 p)
    {
        var i = At(p);
        mark.Opacity = i >= 0 ? 1 : 0;
        if (i >= 0) mark.Offset = new(0, i * Row, 0);
    }

    public void Scroll(float notches)
    {
        scrolled = Math.Clamp(scrolled - notches * Row, 0, MathF.Max(0, input.History.Count * Row - size.Y));
        Motion.Glide(list, new(0, -scrolled, 0));
    }

    /// <summary>В файле только сами примеры, ответы считаем заново.</summary>
    public static void Load(CalcInput input)
    {
        try
        {
            if (!File.Exists(FilePath)) return;
            foreach (var line in File.ReadLines(FilePath).Take(CalcInput.MaxHistory))
                if (Calculator.Value(line) is { } answer) input.History.Add((line, answer));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Log.Error(e); }
    }

    public static void Save(CalcInput input)
    {
        try { File.WriteAllLines(FilePath, input.History.Select(h => h.Text)); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Log.Error(e); }
    }
}
