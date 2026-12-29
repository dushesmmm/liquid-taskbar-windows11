using System.Globalization;
using System.Numerics;
using Vortice.DirectWrite;
using Windows.UI.Composition;
using WindowsBar.Graphics;
using WindowsBar.Sys;

namespace WindowsBar.Bar;

/// <summary>Погода сейчас: значок и температура. Клик открывает прогноз.</summary>
sealed class WeatherItem : BarItem
{
    const float Icon = 18;
    readonly Weather weather;
    readonly Theme theme;
    readonly float scale;
    readonly SpriteVisual icon = Gfx.Compositor.CreateSpriteVisual();
    readonly TextVisual degrees;
    (Sky, bool)? shown;

    protected override float Grow => 1.06f;

    public WeatherItem(Weather weather, Theme theme, float scale)
    {
        (this.weather, this.theme, this.scale) = (weather, theme, scale);
        icon.Size = new(Icon);
        degrees = new(13, FontWeight.SemiBold, theme.Text, scale);
        Face.Children.InsertAtTop(icon);
        Face.Children.InsertAtTop(degrees.Root);
        Update();
    }

    public void Update()
    {
        var f = weather.Now;
        var look = (f?.Sky ?? Sky.Cloudy, f?.IsDay ?? true);
        if (look != shown) icon.Brush = WeatherIcon.Create(look.Item1, look.Item2, Icon, scale, theme.Text);
        shown = look;
        degrees.Set(f == null ? "-" : Weather.Degrees(f.Now));
        if (Edge.Upright)
        {
            Width = 48; // значок, под ним число
            FitFace();
            icon.Offset = new((Box.X - Icon) / 2, 5, 0);
            degrees.Place((Box.X - degrees.Size.X) / 2 + 1, 25);
            return;
        }
        const float x = Metrics.TextPad + Icon + 4;
        icon.Offset = new(Metrics.TextPad, (Metrics.Height - Icon) / 2, 0);
        Width = MathF.Ceiling(x + degrees.Size.X) + Metrics.TextPad;
        FitFace();
        degrees.Place(x, (Metrics.Height - degrees.Size.Y) / 2);
    }

    public override void Click(MouseButton button, BarWindow bar)
    {
        if (button != MouseButton.Left) BarMenu.ShowWith(this, bar, new MenuItem(T("Город"), () => PlacePanel.Open(bar, this)), new MenuItem(T("Обновить погоду"), weather.Refresh));
        else if (weather.Now is { } f) WeatherPopup.Open(f, bar.AnchorOf(this));
        else weather.Refresh();
    }
}

/// <summary>Погода сейчас крупно и пять дней строками.</summary>
sealed class WeatherPopup : GlassPopup
{
    const float Inset = 18, Head = 96, Row = 34;

    public static void Open(Forecast f, Anchor at)
    {
        CloseCurrent();
        new WeatherPopup(f, at).Open();
    }

    WeatherPopup(Forecast f, Anchor at) : base(new(280, Head + f.Days.Count * Row + Inset + 10), at, "Бар: погода")
    {
        Picture(f.Sky, f.IsDay, 48, new(Inset, Inset));
        Text(Weather.Degrees(f.Now), 34, FontWeight.SemiBold, Inset + 60, Inset + 24, 0);
        var place = Settings.Current.WeatherPlace;
        Text(string.IsNullOrEmpty(place) ? Weather.Name(f.Sky) : place, 14, FontWeight.SemiBold, Size.X - Inset, Inset + 10, 1);
        Text(T("Ощущается {0}", Weather.Degrees(f.Feels)), 12, FontWeight.Normal, Size.X - Inset, Inset + 29, 1);
        Text(Weather.Breeze(f.Wind), 12, FontWeight.Normal, Size.X - Inset, Inset + 46, 1);

        var line = Gfx.Compositor.CreateSpriteVisual();
        line.Brush = Gfx.Compositor.CreateColorBrush(Look.Hover);
        line.Size = new(Size.X - 2 * Inset, 1);
        line.Offset = new(Inset, Head - 6, 0);
        Panel.Content.Children.InsertAtTop(line);

        for (var i = 0; i < f.Days.Count; i++)
        {
            var d = f.Days[i];
            var y = Head + 4 + i * Row + Row / 2;
            var name = d.Date == DateTime.Today ? T("Сегодня") : d.Date.ToString("dddd", Lang.Culture);
            Text(char.ToUpper(name[0], Lang.Culture) + name[1..], 14, FontWeight.Normal, Inset, y, 0);
            Picture(d.Sky, true, 22, new(136, y - 11));
            Text(Weather.Degrees(d.Min), 14, FontWeight.Normal, 212, y, 1, 0.6f);
            Text(Weather.Degrees(d.Max), 14, FontWeight.SemiBold, Size.X - Inset, y, 1);
        }
    }

    void Picture(Sky sky, bool day, float size, Vector2 at)
    {
        var v = Gfx.Compositor.CreateSpriteVisual();
        v.Size = new(size);
        v.Offset = new(at, 0);
        v.Brush = WeatherIcon.Create(sky, day, size, Scale, Look.Text);
        Panel.Content.Children.InsertAtTop(v);
    }

    /// <param name="side">0 - x слева, 1 - x справа. y - середина строки.</param>
    void Text(string s, float size, FontWeight weight, float x, float y, int side, float opacity = 1)
    {
        var t = new TextVisual(size, weight, Look.Text, Scale);
        t.Set(s);
        t.Place(x - side * t.Size.X, y - t.Size.Y / 2);
        t.Root.Opacity = opacity;
        Panel.Content.Children.InsertAtTop(t.Root);
    }
}
