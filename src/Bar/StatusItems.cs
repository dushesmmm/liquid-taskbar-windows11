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
    readonly TextVisual time, date;

    protected override float Grow => 1.04f;

    public ClockItem(Theme theme, float scale)
    {
        time = new(13, FontWeight.SemiBold, theme.Text, scale);
        date = new(11, FontWeight.Normal, theme.TextDim, scale);
        Face.Children.InsertAtTop(time.Root);
        Face.Children.InsertAtTop(date.Root);
        Update();
    }

    public void Update()
    {
        var now = DateTime.Now;
        var o = Settings.Current;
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
        Width = width;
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
        glyph.Place(Metrics.TextPad, (Metrics.Height - glyph.Size.Y) / 2);
        var under = Sys.Network.Ghost(icon);
        ghost.Root.IsVisible = under != null;
        if (under != null) ghost.Set(under);
        ghost.Place(Metrics.TextPad, (Metrics.Height - ghost.Size.Y) / 2);
        text.Root.IsVisible = label != null;
        if (label == null) return;
        text.Set(label);
        text.Place(30, (Metrics.Height - text.Size.Y) / 2);
    }

    bool? flipped;

    /// <summary>Значок уходит в точку, на его месте вырастает число, и обратно.</summary>
    protected void Flip(string icon, string number, bool on)
    {
        Set(icon, number);
        text.Place((Width - text.Size.X) / 2, (Metrics.Height - text.Size.Y) / 2);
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
