using System.Numerics;
using Vortice.DirectWrite;
using Windows.UI.Composition;
using WindowsBar.Graphics;

namespace WindowsBar.Bar;

/// <summary>Строка настроек: слева название и пояснение, справа то, чем меняют.</summary>
abstract class SettingsRow
{
    public const float Height = 48, Pad = 14;
    protected readonly float Width, Scale;
    protected readonly Theme Look;
    protected readonly Vector2 At;
    readonly ShapeVisual mark;

    public ContainerVisual Root { get; } = Gfx.Compositor.CreateContainerVisual();

    protected SettingsRow(string title, string note, Vector2 at, float width, float room, Theme look, float scale)
    {
        (At, Width, Look, Scale) = (at, width, look, scale);
        Root.Offset = new(at, 0);
        mark = GlassPopup.Mark(new(width, Height), 14);
        Root.Children.InsertAtTop(mark);
        var max = width - room - 2 * Pad;
        var name = Write(title, 14, max);
        if (note.Length == 0) { name.Place(Pad, (Height - name.Size.Y) / 2); return; }
        var small = Write(note, 11.5f, max);
        small.Root.Opacity = 0.65f;
        var top = (Height - name.Size.Y - small.Size.Y) / 2;
        name.Place(Pad, top);
        small.Place(Pad, top + name.Size.Y);
    }

    protected TextVisual Write(string s, float size, float max = 1000, bool icon = false, Windows.UI.Color? color = null)
    {
        var t = new TextVisual(size, FontWeight.Normal, color ?? Look.Text, Scale, icon);
        t.Set(s, max);
        Root.Children.InsertAtTop(t.Root);
        return t;
    }

    public bool Has(Vector2 p) => p.X >= At.X && p.X < At.X + Width && p.Y >= At.Y && p.Y < At.Y + Height;
    public void Light(bool on) => Motion.Fade(mark, on ? 0.6f : 0, 80);

    /// <param name="x">Куда нажали, от левого края строки. С клавиатуры - меньше нуля.</param>
    public virtual void Press(float x) { }
    /// <summary>Стрелки влево и вправо, колесо.</summary>
    public virtual void Shift(int by) { }
}

/// <summary>Переключатель. Нажимается вся строка.</summary>
sealed class ToggleRow : SettingsRow
{
    const float Long = 42, Tall = 24, Knob = 18;
    readonly Func<bool> get;
    readonly Action flip;
    readonly ShapeVisual on, knobOff, knobOn;

    public ToggleRow(string title, string note, Func<bool> get, Action flip, Vector2 at, float width, Theme look, float scale) : base(title, note, at, width, Long + Pad, look, scale)
    {
        (this.get, this.flip) = (get, flip);
        var c = Gfx.Compositor;
        var pill = c.CreateContainerVisual();
        pill.Offset = new(width - Pad - Long, (Height - Tall) / 2, 0);
        var off = Island.Fill(new(Long, Tall), Tall / 2, c.CreateColorBrush(look.Hover));
        on = Island.Fill(new(Long, Tall), Tall / 2, c.CreateColorBrush(look.Text));
        knobOff = Island.Fill(new(Knob), Knob / 2, c.CreateColorBrush(look.Text));
        knobOn = Island.Fill(new(Knob), Knob / 2, c.CreateColorBrush(look.Ink));
        foreach (var v in new[] { off, on, knobOff, knobOn }) pill.Children.InsertAtTop(v);
        Root.Children.InsertAtTop(pill);
        var now = get();
        knobOff.Offset = knobOn.Offset = Place(now);
        (on.Opacity, knobOn.Opacity, knobOff.Opacity) = now ? (0.9f, 1f, 0f) : (0f, 0f, 0.8f);
    }

    static Vector3 Place(bool now) => new(now ? Long - Knob - 3 : 3, (Tall - Knob) / 2, 0);

    public override void Press(float x)
    {
        flip();
        var now = get();
        Motion.Offset(knobOff, Place(now));
        Motion.Offset(knobOn, Place(now));
        Motion.Fade(on, now ? 0.9f : 0);
        Motion.Fade(knobOn, now ? 1 : 0);
        Motion.Fade(knobOff, now ? 0 : 0.8f);
    }

    public override void Shift(int by)
    {
        if (get() != by > 0) Press(-1);
    }
}

/// <summary>Выбор одного из нескольких, все варианты на виду.</summary>
sealed class ChoiceRow : SettingsRow
{
    const float Tall = 30, Side = 12;
    readonly Action<int> set;
    readonly List<(float Left, float Right)> spots = [];
    readonly int now;

    public ChoiceRow(string title, string[] options, int now, Action<int> set, Vector2 at, float width, Theme look, float scale) : base(title, "", at, width, width / 2, look, scale)
    {
        (this.set, this.now) = (set, now);
        var widths = Array.ConvertAll(options, o => MathF.Ceiling(TextVisual.Measure(o, 13)) + 2 * Side);
        float all = widths.Sum(), x = width - Pad - all, top = (Height - Tall) / 2;
        var track = Island.Fill(new(all, Tall), Tall / 2, Gfx.Compositor.CreateColorBrush(look.Hover));
        track.Offset = new(x, top, 0);
        Root.Children.InsertAtTop(track);
        for (var i = 0; i < options.Length; i++)
        {
            if (i == now)
            {
                var chosen = Island.Fill(new(widths[i], Tall), Tall / 2, Gfx.Compositor.CreateColorBrush(look.Text));
                chosen.Opacity = 0.9f;
                chosen.Offset = new(x, top, 0);
                Root.Children.InsertAtTop(chosen);
            }
            var t = Write(options[i], 13, color: i == now ? look.Ink : look.Text);
            t.Place(x + (widths[i] - t.Size.X) / 2, (Height - t.Size.Y) / 2);
            spots.Add((x, x += widths[i]));
        }
    }

    public override void Press(float x)
    {
        var i = x < 0 ? (now + 1) % spots.Count : spots.FindIndex(s => x >= s.Left && x < s.Right);
        if (i >= 0 && i != now) set(i);
    }

    public override void Shift(int by)
    {
        var i = Math.Clamp(now + by, 0, spots.Count - 1);
        if (i != now) set(i);
    }
}

/// <summary>Выбор из многих: видно один вариант, стрелки по бокам листают по кругу.</summary>
sealed class PickRow : SettingsRow
{
    const float Side = 30, Name = 150;
    readonly Action<int> set;
    readonly int now, count;

    public PickRow(string title, string note, string[] options, int now, Action<int> set, Vector2 at, float width, Theme look, float scale) : base(title, note, at, width, Name + 2 * Side, look, scale)
    {
        (this.set, this.now, count) = (set, now, options.Length);
        var left = width - Pad - Name - 2 * Side;
        foreach (var (glyph, x) in new[] { ("\uE76B", left), ("\uE76C", left + Side + Name) })
        {
            var g = Write(glyph, 12, icon: true);
            g.Root.Opacity = 0.7f;
            g.Place(x + (Side - g.Size.X) / 2, (Height - g.Size.Y) / 2);
        }
        var t = Write(options[now], 13, Name);
        t.Place(left + Side + (Name - t.Size.X) / 2, (Height - t.Size.Y) / 2);
    }

    public override void Press(float x) => Shift(x >= 0 && x < Width - Pad - Side - Name && x >= Width - Pad - Name - 2 * Side ? -1 : 1);
    public override void Shift(int by) => set((now + by + count) % count);
}

/// <summary>Открывает что-то ещё.</summary>
sealed class LinkRow : SettingsRow
{
    readonly Action go;

    public LinkRow(string title, string note, string glyph, Action go, Vector2 at, float width, Theme look, float scale) : base(title, note, at, width, 30, look, scale)
    {
        this.go = go;
        var g = Write(glyph, 12, icon: true);
        g.Root.Opacity = 0.7f;
        g.Place(width - Pad - g.Size.X, (Height - g.Size.Y) / 2);
    }

    public override void Press(float x) => go();
}

/// <summary>Ползунок с числом. Меняет сразу, пока тянешь.</summary>
sealed class SliderRow : SettingsRow
{
    const float Long = 190, Tall = 22, Number = 54;
    readonly TextVisual number;
    readonly string unit;
    readonly int step;

    public Slider Slider { get; }

    public SliderRow(string title, string unit, int min, int max, int value, int step, Action<int> changed, Vector2 at, float width, Theme look, float scale) : base(title, "", at, width, Long + Number, look, scale)
    {
        (this.unit, this.step) = (unit, step);
        number = Write("", 13);
        // Место ползунка - в точках всей панели, по нему панель ловит мышь.
        Slider = new(at + new Vector2(width - Pad - Number - Long, (Height - Tall) / 2), Long, Tall, min, max, value, look, scale, v => { changed(v); Show(); });
        Show();
    }

    void Show()
    {
        number.Set(Slider.Value + unit);
        number.Place(Width - Pad - number.Size.X, (Height - number.Size.Y) / 2);
    }

    public void Set(int value) => Slider.Set(value);

    public override void Shift(int by)
    {
        Slider.Set(Slider.Value + by * step);
        Settings.Current.Save();
    }
}
