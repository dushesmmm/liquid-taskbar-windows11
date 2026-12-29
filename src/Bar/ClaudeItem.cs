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
    bool over, known = true;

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
        // Нет данных - это не ноль: звёздочка тускнеет, под курсором вместо процента вопрос.
        var hours = services.Limits.Now?.Hours;
        var now = hours?.Spent ?? 0;
        if (now == shown && known == (hours != null)) return;
        (shown, known) = (now, hours != null);
        if (!over) Motion.Fade(star, Rest, 180);
        Motion.Trim(spent, (float)now);
        number.Set(known ? $"{now * 100:0}" : "?");
        number.Root.CenterPoint = new(number.Middle, 0);
        number.Place(Width / 2 - number.Middle.X, Metrics.Height / 2 - number.Middle.Y);
    }

    float Rest => known ? 1 : 0.4f;

    // Под курсором звёздочка уходит в точку, на её месте вырастает процент.
    protected override void HoverChanged(bool over)
    {
        this.over = over;
        Motion.Fade(star, over ? 0 : Rest, 180);
        Motion.Fade(number.Root, over ? 1 : 0, 180);
        Motion.Scale(star, over ? 0.4f : 1);
        Motion.Scale(number.Root, over ? 1 : 0.6f);
    }

    public override void Click(MouseButton button, BarWindow bar)
    {
        if (button != MouseButton.Left) { base.Click(button, bar); return; }
        var items = new List<MenuItem> { new(T("Потрачено у Claude")) };
        var limits = services.Limits.Now;
        if (limits?.Hours is { } h) items.Add(new(h.Reset == 0 ? T("За 5 часов: {0:P0}", h.Spent) : T("За 5 часов: {0:P0}, {1}", h.Spent, Until(h))));
        else if (limits != null) items.Add(new(T("За 5 часов: нет свежих данных")));
        if (limits?.Week is { } w) items.Add(new(w.Reset == 0 ? T("За неделю: {0:P0}", w.Spent) : T("За неделю: {0:P0}, {1}", w.Spent, Until(w))));
        if (new[] { limits?.Hours, limits?.Week }.FirstOrDefault(l => l?.FromApp == true) is { } fromApp) items.Add(new(T("Приложение Claude, {0}", Ago(fromApp.At))));
        var code = ClaudeLimits.HasCode;
        var connected = code ? ClaudeLimits.Connected : null;
        if (limits == null) items.Add(new(connected == true ? T("Появится после ответа Claude")
            : ClaudeApp.Installed ? T("Приложение Claude давно не писало расход") : T("Лимит не подключён")));
        if (code) // токены и подключение есть только у Claude Code
        {
            items.Add(MenuItem.Line);
            items.Add(new(T("Сегодня: {0} токенов", Tokens.Short(services.Tokens.Today.Fresh))));
        }
        if (connected is { } on)
        {
            items.Add(MenuItem.Line);
            items.Add(new(on ? T("Не брать лимит из Claude Code") : T("Брать лимит из Claude Code"), () => ClaudeLimits.Connect(!on)));
        }
        GlassMenu.Open(items, bar.AnchorOf(this));
    }

    static string Ago(long at)
    {
        var minutes = Math.Max(0, (DateTimeOffset.UtcNow.ToUnixTimeSeconds() - at) / 60);
        return minutes < 1 ? T("только что") : minutes < 60 ? T("{0} мин назад", minutes) : minutes < 48 * 60 ? T("{0} ч назад", minutes / 60) : T("{0} дн назад", minutes / 1440);
    }

    static string Until(Limit l)
    {
        var at = DateTimeOffset.FromUnixTimeSeconds(l.Reset).LocalDateTime;
        if (at <= DateTime.Now) return T("уже обновился");
        return at.Date == DateTime.Today ? T("обновится в {0:HH:mm}", at) : T("обновится {0:d MMM} в {0:HH:mm}", at);
    }
}
