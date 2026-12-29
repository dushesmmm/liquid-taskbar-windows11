using System.Globalization;
using Vortice.DirectWrite;
using WindowsBar.Graphics;
using WindowsBar.Native;
using WindowsBar.Sys;

namespace WindowsBar.Bar;

/// <summary>Время и дата в две строки.</summary>
sealed class ClockItem : BarItem
{
    static CultureInfo Ru => Lang.Culture;
    // Двенадцать часов с AM и PM - если так настроено в Windows. По-русски так не пишут.
    static bool Half => !Lang.IsRussian && CultureInfo.CurrentCulture.DateTimeFormat.ShortTimePattern.Contains('t');
    readonly TextVisual time, extra, date; // extra - секунды и AM, когда бар сбоку и в строку они не влезают

    protected override float Grow => 1.04f;

    public ClockItem(Theme theme, float scale)
    {
        time = new(13, FontWeight.SemiBold, theme.Text, scale);
        date = new(11, FontWeight.Normal, theme.TextDim, scale);
        Face.Children.InsertAtTop(time.Root);
        extra = new(11, FontWeight.Normal, theme.TextDim, scale);
        Face.Children.InsertAtTop(date.Root);
        Face.Children.InsertAtTop(extra.Root);
        Update();
    }

    public void Update()
    {
        var now = DateTime.Now;
        var o = Settings.Current;
        if (Edge.Upright) { Stack(now, o); return; }
        time.Set(now.ToString((Half ? "h:mm" : "HH:mm") + (o.ClockSeconds ? ":ss" : "") + (Half ? " tt" : ""), Ru));
        // С днём недели хватает числа: «Пт 25». Без него нужен месяц.
        var format = (o.ClockWeekday, o.ClockDate) switch { (true, true) => "ddd d", (true, false) => "dddd", (false, true) => "d MMM", _ => "" };
        date.Root.IsVisible = format.Length > 0;
        if (format.Length > 0) date.Set(now.ToString(format, Ru).TrimEnd('.'));
        Width = MathF.Ceiling(MathF.Max(time.Size.X, format.Length > 0 ? date.Size.X : 0)) + 2 * Metrics.TextPad;
        FitFace();
        // Две строки стоят посередине как одно целое.
        var top = (Metrics.Height - time.Size.Y - (format.Length > 0 ? date.Size.Y : 0)) / 2;
        time.Place((Width - time.Size.X) / 2, top);
        date.Place((Width - date.Size.X) / 2, top + time.Size.Y);
    }

    // Бар сбоку: строки столбиком, каждая не шире бара.
    void Stack(DateTime now, Settings o)
    {
        time.Set(now.ToString(Half ? "h:mm" : "HH:mm", Ru));
        var small = string.Join(' ', new[] { o.ClockSeconds ? now.ToString("ss") : "", Half ? now.ToString("tt", Ru) : "" }.Where(s => s.Length > 0));
        var day = (o.ClockWeekday, o.ClockDate) switch { (true, true) => "ddd d", (true, false) => "ddd", (false, true) => "d MMM", _ => "" };
        var lines = new List<TextVisual> { time };
        if (extra.Root.IsVisible = small.Length > 0) { extra.Set(small); lines.Add(extra); }
        if (date.Root.IsVisible = day.Length > 0) { date.Set(now.ToString(day, Ru).TrimEnd('.')); lines.Add(date); }
        Width = MathF.Max(Metrics.Slot, MathF.Ceiling(lines.Sum(l => l.Size.Y)) + 10);
        FitFace();
        var y = (Box.Y - lines.Sum(l => l.Size.Y)) / 2;
        foreach (var l in lines) { l.Place((Box.X - l.Size.X) / 2, y); y += l.Size.Y; }
    }

    public override void Click(MouseButton button, BarWindow bar)
    {
        if (button == MouseButton.Left) CalendarPopup.Open(bar.AnchorOf(this));
        else BarMenu.ShowForClock(this, bar);
    }
}

/// <summary>Значок и число: рядом или вместо значка. Ширина постоянная, бар от чисел не ездит.</summary>
abstract class GlyphItem : BarItem
{
    readonly TextVisual ghost, glyph, text;

    protected GlyphItem(Theme theme, float scale, float width = 32)
    {
        Width = Edge.Upright && width > 32 ? 48 : width; // сбоку число стоит под значком
        FitFace();
        glyph = new(16, FontWeight.Normal, theme.Text, scale, icon: true);
        text = new(13, FontWeight.SemiBold, theme.Text, scale);
        ghost = new(16, FontWeight.Normal, theme.Text, scale, icon: true);
        ghost.Root.Opacity = 0.35f;
        Face.Children.InsertAtTop(ghost.Root);
        Face.Children.InsertAtTop(glyph.Root);
        Face.Children.InsertAtTop(text.Root);
    }

    protected void Set(string icon, string? label = null)
    {
        glyph.Set(icon);
        var stacked = Edge.Upright && Width > 32;
        Put(glyph);
        var under = Sys.Network.Ghost(icon);
        ghost.Root.IsVisible = under != null;
        if (under != null) ghost.Set(under);
        Put(ghost);
        text.Root.IsVisible = label != null;
        if (label == null) return;
        text.Set(label);
        if (stacked) text.Place((Box.X - text.Size.X) / 2, 25);
        else text.Place(30, (Metrics.Height - text.Size.Y) / 2);

        void Put(TextVisual t) => t.Place(Edge.Upright ? (Box.X - t.Size.X) / 2 : Metrics.TextPad, stacked ? 7 : (Box.Y - t.Size.Y) / 2);
    }

    bool? flipped;

    /// <summary>Значок уходит в точку, на его месте вырастает число, и обратно.</summary>
    protected void Flip(string icon, string number, bool on)
    {
        Set(icon, number);
        text.Place((Box.X - text.Size.X) / 2, (Box.Y - text.Size.Y) / 2);
        foreach (var t in new[] { ghost, glyph, text }) t.Root.CenterPoint = new(t.Size / 2, 0);
        if (flipped == on) return;
        if (flipped == null) { text.Root.Opacity = 0; text.Root.Scale = new(0.6f, 0.6f, 1); } // только появился
        flipped = on;
        Motion.Fade(glyph.Root, on ? 0 : 1, 160);
        Motion.Fade(ghost.Root, on ? 0 : 0.35f, 160);
        Motion.Fade(text.Root, on ? 1 : 0, 160);
        foreach (var t in new[] { ghost, glyph }) Motion.Scale(t.Root, on ? 0.4f : 1);
        Motion.Scale(text.Root, on ? 1 : 0.6f);
    }
}

sealed class NetworkItem : GlyphItem
{
    readonly Network network;

    public NetworkItem(Network network, Theme theme, float scale) : base(theme, scale)
    {
        this.network = network;
        Update();
    }

    public void Update() => Set(network.Glyph());

    public override bool HasPreview => true;
    public override void Preview(BarWindow bar) => NetworkPopup.Open(bar, this);

    public override void Click(MouseButton button, BarWindow bar)
    {
        if (button == MouseButton.Left) QuickPanel.Open(bar, this);
        else BarMenu.ShowWith(this, bar, new MenuItem(T("Настройки сети"), () => Shell.Open("ms-settings:network")));
    }
}

/// <summary>Громкость. Колесо меняет, средний клик глушит, левый открывает быстрые настройки. Под мышью и пока крутишь, вместо значка видно число.</summary>
sealed class VolumeItem : GlyphItem
{
    readonly Volume volume;
    int shown;
    bool over;

    public VolumeItem(Volume volume, Theme theme, float scale) : base(theme, scale)
    {
        this.volume = volume;
        shown = volume.Level;
        Settle();
    }

    public void Changed()
    {
        var level = volume.Level;
        if (level == shown) { Settle(); return; } // только заглушили или сменили устройство
        shown = level;
        Flip(Icon, level.ToString(), true);
    }

    // Без звука число обманывало бы: остаётся перечёркнутый значок.
    public void Settle() => Flip(Icon, volume.Level.ToString(), over && !volume.Muted);

    protected override void HoverChanged(bool over)
    {
        this.over = over;
        Settle();
    }

    string Icon => volume.Icon;

    public override void Wheel(int steps) => volume.Change(2 * steps);

    public override void Click(MouseButton button, BarWindow bar)
    {
        if (button == MouseButton.Left) QuickPanel.Open(bar, this);
        else if (button == MouseButton.Middle) volume.ToggleMute();
        else BarMenu.ShowWith(this, bar,
            new MenuItem(volume.Muted ? T("Включить звук") : T("Без звука"), volume.ToggleMute),
            new MenuItem(T("Клавиши громкости через бар"), () =>
            {
                Settings.Current.VolumeKeys = !Settings.Current.VolumeKeys;
                Settings.Current.Save();
                BarHost.KeysChanged();
            }, Settings.Current.VolumeKeys),
            new MenuItem(T("Микшер громкости"), () => Shell.Open("ms-settings:apps-volume")),
            new MenuItem(T("Настройки звука"), () => Shell.Open("ms-settings:sound")));
    }
}

/// <summary>Процессор или память в процентах. Клик открывает диспетчер задач.</summary>
sealed class LoadItem(string icon, Func<int> value, Theme theme, float scale) : GlyphItem(theme, scale, 66)
{
    protected override float Grow => 1.05f;

    public void Update() => Set(icon, value() + "%");

    public override void Click(MouseButton button, BarWindow bar)
    {
        if (button == MouseButton.Left) Apps.TaskManager.Open();
        else base.Click(button, bar);
    }
}
