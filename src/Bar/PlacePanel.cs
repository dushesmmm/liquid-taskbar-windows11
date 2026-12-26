using Windows.UI.Composition;
using WindowsBar.Sys;

namespace WindowsBar.Bar;

/// <summary>Город для погоды: набрал название, выбрал из найденных.</summary>
sealed class PlacePanel : ListPanel
{
    readonly BarWindow bar;
    readonly InputRow input = new(T("Город, например Казань"));
    List<Place>? found = [];
    bool asked, busy;

    public static void Open(BarWindow bar, BarItem? from)
    {
        CloseCurrent();
        new PlacePanel(bar, bar.AnchorOf(from)).Open();
    }

    PlacePanel(BarWindow bar, Anchor at) : base("Город", "Убрать погоду", at, "\uE721", back: false)
    {
        this.bar = bar;
        Refresh();
    }

    protected override void Refresh()
    {
        List<ListRow> rows = [new("", "", Input: true)];
        if (busy) rows.Add(new("\uE721", T("Ищу")));
        else if (found == null) rows.Add(new("\uEB55", T("Не вышло спросить"), T("Проверь интернет и нажми Enter ещё раз")));
        else if (asked && found.Count == 0) rows.Add(new("\uE7BA", T("Такого города не нашлось")));
        else if (!asked && Settings.Current.WeatherPlace is { Length: > 0 } now) rows.Add(new("\uE707", now, T("Стоит сейчас"), true));
        if (!busy) rows.AddRange((found ?? []).Select(p => new ListRow("\uE707", p.Name, p.Where, Do: () => Pick(p))));
        Show(rows);
    }

    void Search()
    {
        var name = input.Text.Trim();
        if (name.Length < 2 || busy) return;
        (asked, busy) = (true, true);
        Refresh();
        Later(Places.Find(name), list => { (found, busy) = (list, false); Refresh(); });
    }

    void Pick(Place p) => Save(p.Latitude, p.Longitude, p.Name);

    void Save(double? latitude, double? longitude, string? name)
    {
        var s = Settings.Current;
        (s.WeatherLatitude, s.WeatherLongitude, s.WeatherPlace, s.ShowWeather) = (latitude, longitude, name, latitude != null);
        s.Save();
        Close(false);
        bar.Services.Weather.Refresh();
        BarHost.RequestRebuild();
    }

    protected override void RightButton(Anchor at) => Search();
    protected override void More() => Save(null, null, null);
    protected override void DrawInput(ContainerVisual row) => input.Draw(row, new(RowWidth, Row), Look, Scale);
    protected override void ClickInput(float x) { if (input.Click(x, RowWidth)) Search(); }

    protected override void Char(char c)
    {
        if (!input.Char(c, Hwnd)) return;
        (found, asked) = ([], false);
        Refresh();
    }

    protected override void Key(nint key)
    {
        if (key == 0x0D && !asked) Search();
        else if (key is 0x26 or 0x28 or 0x0D) base.Key(key);
        else if (input.Key(key)) Refresh();
        else base.Key(key);
    }
}
