using System.Numerics;
using Vortice.DirectWrite;
using WindowsBar.Graphics;

namespace WindowsBar.Bar;

/// <summary>Размер бара и прозрачность стекла. Всё меняется сразу, пока тянешь.</summary>
sealed class LookPopup : SliderPopup
{
    const float Inset = 18, Wide = 280, Head = 48, Row = 62;
    readonly StartButton reset;
    readonly List<(TextVisual Name, TextVisual Number, string Unit)> labels = [];
    int selected;

    public static void Open(BarWindow bar, BarItem? from)
    {
        CloseCurrent();
        // Выше самого высокого бара, чтобы он не заехал на ползунки.
        var s = bar.Screen;
        var bottom = s.Floor - (Settings.MaxHeight + Settings.MaxBottom + 2 * Metrics.Gap) * s.Scale;
        new LookPopup(bar.AnchorOf(from) with { Bottom = bottom, Owner = null }).Open();
    }

    LookPopup(Anchor at) : base(new(Wide + 2 * Inset, Head + 2 * Row + 26 + 26 + Inset), at, "Бар: вид")
    {
        var s = Settings.Current;
        Add(T("Высота бара"), " px", Settings.MinHeight, Settings.MaxHeight, s.BarHeight, v => { s.BarHeight = v; BarHost.Resized(); });
        Add(WindowsBar.Native.Taskbar.Replaced ? T("Отступ сверху и снизу") : T("Отступ от низа экрана"), " px", 0, Settings.MaxBottom, s.BarBottom, v => { s.BarBottom = v; BarHost.Resized(); });
        Add(T("Прозрачность стекла"), "%", 0, 100, s.GlassClear, v => { s.GlassClear = v; Panel.Tint(Look.Panel); BarHost.Retint(); });

        var title = new TextVisual(15, FontWeight.SemiBold, Look.Text, Scale);
        title.Set(T("Вид бара"));
        title.Place(Inset, (Head - title.Size.Y) / 2 + 2);
        reset = new("\uE7A7", new(Size.X - Inset - StartButton.Size + 8, (Head - StartButton.Size) / 2 + 2), Look, Scale);
        Panel.Content.Children.InsertAtTop(title.Root);
        Panel.Content.Children.InsertAtTop(reset.Root);
        Select(0);
    }

    void Add(string name, string unit, int min, int max, int value, Action<int> changed)
    {
        var i = Sliders.Count;
        var y = Head + i * Row;
        TextVisual title = new(13, FontWeight.Normal, Look.Text, Scale), number = new(13, FontWeight.SemiBold, Look.Text, Scale);
        title.Set(name);
        title.Place(Inset, y);
        labels.Add((title, number, unit));
        var slider = new Slider(new(Inset, y + 26), Wide, 26, min, max, value, Look, Scale, v => { changed(v); Number(i); });
        Sliders.Add(slider);
        foreach (var v in new[] { title.Root, number.Root, slider.Root }) Panel.Content.Children.InsertAtTop(v);
        Number(i);
    }

    void Number(int i)
    {
        var (_, number, unit) = labels[i];
        number.Set(Sliders[i].Value + unit);
        number.Place(Inset + Wide - number.Size.X, Head + i * Row);
    }

    void Select(int i)
    {
        selected = Math.Clamp(i, 0, Sliders.Count - 1);
        for (var n = 0; n < labels.Count; n++) labels[n].Name.Root.Opacity = n == selected ? 1 : 0.75f;
    }

    protected override void Grabbed(Slider s) => Select(Sliders.IndexOf(s));
    protected override void Released() => Settings.Current.Save();
    protected override void Hover(Vector2 p) => reset.Light(reset.Has(p));

    protected override void Click(Vector2 p)
    {
        if (!reset.Has(p)) return;
        var usual = new Settings();
        Sliders[0].Set(usual.BarHeight);
        Sliders[1].Set(usual.BarBottom);
        Sliders[2].Set(usual.GlassClear);
        Settings.Current.Save();
    }

    protected override void Wheel(int steps) => Nudge(steps);

    protected override void Key(nint key)
    {
        if (key is 0x26 or 0x28) Select(selected + (key == 0x26 ? -1 : 1));
        else if (key is 0x25 or 0x27) Nudge(key == 0x25 ? -1 : 1);
    }

    void Nudge(int by)
    {
        Sliders[selected].Set(Sliders[selected].Value + by * (selected == 2 ? 5 : 1));
        Settings.Current.Save();
    }
}
