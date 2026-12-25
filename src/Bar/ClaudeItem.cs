using System.Numerics;
using Vortice.DirectWrite;
using Windows.UI.Composition;
using WindowsBar.Graphics;
using WindowsBar.Sys;

namespace WindowsBar.Bar;

/// <summary>Кольцо с остатком пятичасового лимита Claude, внутри его звёздочка. Клик показывает числа.</summary>
sealed class ClaudeItem : BarItem
{
    const float Radius = 12.75f, Thick = 2.5f;
    readonly Services services;
    readonly CompositionEllipseGeometry spent;
    readonly ShapeVisual star;
    readonly TextVisual number;
    double shown = -1;

    public ClaudeItem(Services services, Theme theme, float scale)
    {
        this.services = services;
        FitFace();
        var c = Gfx.Compositor;
        var middle = new Vector2(Width, Metrics.Height) / 2;
        var ink = c.CreateColorBrush(theme.Text);
        var shapes = c.CreateShapeVisual();
        shapes.Size = Face.Size;
        shapes.Shapes.Add(Ring(c.CreateColorBrush(Windows.UI.Color.FromArgb(60, theme.Text.R, theme.Text.G, theme.Text.B)), out _));
        shapes.Shapes.Add(Ring(ink, out spent));
        spent.TrimEnd = 0;

        star = c.CreateShapeVisual();
        (star.Size, star.CenterPoint) = (Face.Size, new(middle, 0));
        // Звёздочка: лучи разной длины из середины.
        float[] length = [7, 6, 7.2f, 6.4f, 6.7f, 5.9f, 7.2f, 6.2f, 6.9f, 6, 7];
        for (var i = 0; i < length.Length; i++)
        {
            var turn = MathF.Tau * i / length.Length - 0.2f;
            var way = new Vector2(MathF.Cos(turn), MathF.Sin(turn));
            var ray = c.CreateLineGeometry();
            (ray.Start, ray.End) = (middle + way * 1.2f, middle + way * length[i]);
            var s = c.CreateSpriteShape(ray);
            s.StrokeBrush = ink;
            s.StrokeThickness = 1.6f;
            s.StrokeStartCap = s.StrokeEndCap = CompositionStrokeCap.Round;
            star.Shapes.Add(s);
        }
        number = new(12, FontWeight.SemiBold, theme.Text, scale);
        number.Root.Opacity = 0;
        foreach (var v in new Visual[] { shapes, star, number.Root }) Face.Children.InsertAtTop(v);
        Update();

        CompositionSpriteShape Ring(CompositionBrush brush, out CompositionEllipseGeometry g)
        {
            g = c.CreateEllipseGeometry();
            g.Radius = new(Radius);
            g.Center = middle;
            var s = c.CreateSpriteShape(g);
            s.StrokeBrush = brush;
            s.StrokeThickness = Thick;
            s.StrokeStartCap = s.StrokeEndCap = CompositionStrokeCap.Round;
            s.CenterPoint = middle;
            s.RotationAngleInDegrees = -90; // отсчёт сверху
            return s;
        }
    }

    public void Update()
    {
        var now = services.Limits.Now?.Hours?.Spent ?? 0;
        if (now == shown) return;
        shown = now;
        Motion.Trim(spent, (float)now);
        number.Set($"{now * 100:0}");
        number.Root.CenterPoint = new(number.Middle, 0);
        number.Place(Width / 2 - number.Middle.X, Metrics.Height / 2 - number.Middle.Y);
    }

    // Под курсором звёздочка уходит в точку, на её месте вырастает процент.
    protected override void HoverChanged(bool over)
    {
        var show = over && services.Limits.Now?.Hours != null;
        Motion.Fade(star, show ? 0 : 1, 180);
        Motion.Fade(number.Root, show ? 1 : 0, 180);
        Motion.Scale(star, show ? 0.4f : 1);
        Motion.Scale(number.Root, show ? 1 : 0.6f);
    }

    public override void Click(MouseButton button, BarWindow bar)
    {
        if (button != MouseButton.Left) { base.Click(button, bar); return; }
        var items = new List<MenuItem> { new("Потрачено у Claude") };
        var limits = services.Limits.Now;
        if (limits?.Hours is { } h) items.Add(new($"За 5 часов: {h.Spent:P0}, {Until(h)}"));
        if (limits?.Week is { } w) items.Add(new($"За неделю: {w.Spent:P0}, {Until(w)}"));
        var connected = ClaudeLimits.Connected;
        if (limits == null) items.Add(new(connected == true ? "Появится после ответа Claude" : "Лимит не подключён"));
        items.Add(MenuItem.Line);
        items.Add(new($"Сегодня: {Tokens.Short(services.Tokens.Today.Fresh)} токенов"));
        if (connected is { } on)
        {
            items.Add(MenuItem.Line);
            items.Add(new(on ? "Отключить лимит" : "Подключить лимит", () => ClaudeLimits.Connect(!on)));
        }
        GlassMenu.Open(items, bar.AnchorOf(this));
    }

    static string Until(Limit l)
    {
        var at = DateTimeOffset.FromUnixTimeSeconds(l.Reset).LocalDateTime;
        if (at <= DateTime.Now) return "уже обновился";
        return "обновится " + (at.Date == DateTime.Today ? "" : at.ToString("d MMM ", System.Globalization.CultureInfo.GetCultureInfo("ru-RU"))) + $"в {at:HH:mm}";
    }
}
