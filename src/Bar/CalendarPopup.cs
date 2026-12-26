using System.Globalization;
using System.Numerics;
using Vortice.DirectWrite;
using WindowsBar.Graphics;

namespace WindowsBar.Bar;

/// <summary>Календарь на месяц. Листается стрелками, колесом и клавишами, клик по названию возвращает сегодня.</summary>
sealed class CalendarPopup : GlassPopup
{
    const float Cell = 38, Inset = 16, Head = 40, Days = 26;
    static readonly Vector2 PanelSize = new(7 * Cell + 2 * Inset, Head + Days + 6 * Cell + 2 * Inset);
    static CultureInfo Ru => Lang.Culture;
    // Неделя начинается так, как настроено в Windows.
    static int First => (int)CultureInfo.CurrentCulture.DateTimeFormat.FirstDayOfWeek;

    DateTime month = FirstOf(DateTime.Today);

    public static void Open(Anchor at)
    {
        CloseCurrent();
        new CalendarPopup(at).Open();
    }

    CalendarPopup(Anchor at) : base(PanelSize, at, "Бар: календарь") => Draw();

    static DateTime FirstOf(DateTime d) => new(d.Year, d.Month, 1);

    void Go(int months)
    {
        month = months == 0 ? FirstOf(DateTime.Today) : month.AddMonths(months);
        Draw();
    }

    void Draw()
    {
        var content = Panel.Content.Children;
        content.RemoveAll();
        var name = month.ToString(Lang.Code is "ru" or "en" ? "MMMM yyyy" : Ru.DateTimeFormat.YearMonthPattern, Ru);
        Text(char.ToUpper(name[0], Ru) + name[1..], 16, FontWeight.SemiBold, new(Inset + 8, Inset), new(0, Head));
        Text("\uE70E", 12, FontWeight.Normal, new(Inset + 5 * Cell, Inset), new(Cell, Head), icon: true);
        Text("\uE70D", 12, FontWeight.Normal, new(Inset + 6 * Cell, Inset), new(Cell, Head), icon: true);

        var names = Ru.DateTimeFormat.ShortestDayNames;
        for (var i = 0; i < 7; i++)
            Text(Lang.IsRussian ? names[(i + First) % 7].ToLower(Ru) : names[(i + First) % 7], 12, FontWeight.Normal, new(Inset + i * Cell, Inset + Head), new(Cell, Days), dim: true);

        var first = month.AddDays(-(((int)month.DayOfWeek - First + 7) % 7));
        var middle = 0f;
        for (var i = 0; i < 42; i++)
        {
            var day = first.AddDays(i);
            var at = new Vector2(Inset + i % 7 * Cell, Inset + Head + Days + i / 7 * Cell);
            var today = day == DateTime.Today;
            var number = new TextVisual(14, today ? FontWeight.SemiBold : FontWeight.Normal, today ? Inverse : Look.Text, Scale);
            number.Set(day.Day.ToString());
            if (i == 0) middle = number.Middle.Y; // одна высота на весь месяц, иначе цифры скачут на пиксель
            number.Place(at.X + Cell / 2 - number.Middle.X, at.Y + Cell / 2 - middle);
            if (day.Month != month.Month) number.Root.Opacity = 0.5f;
            if (today)
            {
                const float across = Cell - 4;
                var disc = Island.Fill(new(across), across / 2, Gfx.Compositor.CreateColorBrush(Look.Text));
                disc.Offset = number.Root.Offset + new Vector3(number.Middle.X - across / 2, middle - across / 2, 0);
                content.InsertAtTop(disc);
            }
            content.InsertAtTop(number.Root);
        }
    }

    static Windows.UI.Color Inverse => Look.Text.R > 128 ? Windows.UI.Color.FromArgb(255, 20, 22, 30) : Windows.UI.Color.FromArgb(255, 255, 255, 255);

    // Нулевая ширина места - прижать влево, иначе по середине.
    void Text(string s, float size, FontWeight weight, Vector2 at, Vector2 room, bool icon = false, bool dim = false)
    {
        var t = new TextVisual(size, weight, Look.Text, Scale, icon);
        t.Set(s);
        t.Place(at.X + (room.X > 0 ? (room.X - t.Size.X) / 2 : 0), at.Y + (room.Y - t.Size.Y) / 2);
        if (dim) t.Root.Opacity = 0.5f;
        Panel.Content.Children.InsertAtTop(t.Root);
    }

    protected override void Click(Vector2 p)
    {
        if (p.Y > Inset + Head) return;
        if (p.X >= Inset + 6 * Cell) Go(1);
        else if (p.X >= Inset + 5 * Cell) Go(-1);
        else Go(0);
    }

    protected override void Wheel(int steps) => Go(-steps);

    protected override void Key(nint key)
    {
        if (key is 0x25 or 0x26) Go(-1);
        else if (key is 0x27 or 0x28) Go(1);
        else if (key == 0x24) Go(0); // Home
    }
}
