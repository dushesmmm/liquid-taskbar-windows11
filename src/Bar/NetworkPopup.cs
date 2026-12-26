using System.Numerics;
using Vortice.DirectWrite;
using Windows.UI.Composition;
using WindowsBar.Graphics;
using WindowsBar.Sys;

namespace WindowsBar.Bar;

/// <summary>Скорость сети за минуту. Открывается наведением, раз в секунду обновляется.</summary>
sealed class NetworkPopup : GlassPopup
{
    const float Inset = 14, Wide = 300, Head = 24, High = 116, Tile = 58, Gap = 8;
    static NetworkPopup? shown;
    readonly Services services;
    readonly Chart chart;
    readonly TextVisual kind, name, peak, down, up;

    public static void Open(BarWindow bar, BarItem from)
    {
        if (shown != null) return;
        CloseCurrent();
        shown = new(bar.Services, bar.AnchorOf(from));
        shown.Open(focus: false);
    }

    public static void Refresh() => shown?.Draw();

    NetworkPopup(Services services, Anchor at) : base(new(Wide + 2 * Inset, 2 * Inset + Head + 8 + High + Gap + Tile), at, "Бар: скорость сети")
    {
        this.services = services;
        TextVisual Text(float size, bool bold = false, float opacity = 1)
        {
            var t = new TextVisual(size, bold ? FontWeight.SemiBold : FontWeight.Normal, Look.Text, Scale);
            t.Root.Opacity = opacity;
            return t;
        }
        void Add(Visual v) => Panel.Content.Children.InsertAtTop(v);
        void Box(float x, float y, float w, float h)
        {
            var b = Island.Fill(new(w, h), 14, Gfx.Compositor.CreateColorBrush(Look.Hover));
            b.Opacity = 0.75f;
            b.Offset = new(x, y, 0);
            Add(b);
        }

        const float graphTop = Inset + Head + 8, tilesTop = graphTop + High + Gap, half = (Wide - Gap) / 2;
        Box(Inset, graphTop, Wide, High);
        chart = new(new(Wide - 20, High - 30), Look.Text, Scale);
        chart.Root.Offset = new(Inset + 10, graphTop + 22, 0);
        Add(chart.Root);
        (kind, name, peak, down, up) = (Text(15, true), Text(13, opacity: 0.7f), Text(11, opacity: 0.7f), Text(15, true), Text(15, true));
        foreach (var t in new[] { kind, name, peak, down, up }) Add(t.Root);
        foreach (var (x, title, opacity, value) in new[] { (Inset, T("Загрузка"), 0.95f, down), (Inset + half + Gap, T("Отдача"), Chart.Pale, up) })
        {
            Box(x, tilesTop, half, Tile);
            var dot = Island.Fill(new(8), 4, Gfx.Compositor.CreateColorBrush(Look.Text));
            dot.Opacity = opacity;
            dot.Offset = new(x + 12, tilesTop + 15, 0);
            Add(dot);
            var t = Text(12, opacity: 0.8f);
            t.Set(title);
            t.Place(x + 26, tilesTop + 19 - t.Size.Y / 2);
            Add(t.Root);
            value.Set(T("{0:0} Б/с", 0));
            value.Place(x + 12, tilesTop + 30);
        }
        Draw();
    }

    void Draw()
    {
        var t = services.Traffic;
        var (_, title, network) = services.Network.Now();
        kind.Set(title);
        kind.Place(Inset + 2, Inset + (Head - kind.Size.Y) / 2);
        name.Set(network, Wide - kind.Size.X - 20);
        name.Place(Inset + Wide - 2 - name.Size.X, Inset + (Head - name.Size.Y) / 2);
        var top = 0f;
        foreach (var v in t.Down) top = MathF.Max(top, v);
        foreach (var v in t.Up) top = MathF.Max(top, v);
        peak.Set(Traffic.Text(top));
        peak.Place(Inset + Wide - 10 - peak.Size.X, Inset + Head + 8 + 5);
        chart.Draw(t.Down, t.Up, MathF.Max(top, 10 * 1024)); // тихая сеть - ровная линия, а не горы
        down.Set(Traffic.Text(t.Down[^1]));
        up.Set(Traffic.Text(t.Up[^1]));
    }

    public override void Dispose()
    {
        if (shown == this) shown = null;
        base.Dispose();
    }
}
