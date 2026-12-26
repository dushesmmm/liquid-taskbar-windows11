using System.Globalization;
using System.Text.Json;

namespace WindowsBar.Sys;

enum Sky { Clear, Partly, Cloudy, Fog, Rain, Snow, Storm }

sealed record Day(DateTime Date, Sky Sky, int Min, int Max);
sealed record Forecast(int Now, int Feels, double Wind, Sky Sky, bool IsDay, List<Day> Days, DateTime Taken);

/// <summary>Погода с open-meteo.com. Отправляет только координаты. Больше бар ходит в сеть лишь за городом для погоды (Places).</summary>
sealed class Weather : IDisposable
{
    const int EveryMs = 30 * 60_000, RetryMs = 2 * 60_000;
    static readonly TimeSpan Stale = TimeSpan.FromHours(3);

    readonly Action changed; // зовётся из чужого потока
    readonly System.Threading.Timer timer;
    HttpClient? http;
    volatile Forecast? now;

    /// <summary>null - ещё не получили или данные слишком старые.</summary>
    public Forecast? Now => now is { } f && DateTime.UtcNow - f.Taken < Stale ? f : null;

    public static bool Enabled => Settings.Current is { ShowWeather: true, WeatherLatitude: not null, WeatherLongitude: not null };

    public Weather(Action changed)
    {
        this.changed = changed;
        timer = new(_ => Ask(), null, 0, Timeout.Infinite);
    }

    public void Refresh() => timer.Change(0, Timeout.Infinite);

    async void Ask()
    {
        var next = EveryMs;
        try
        {
            if (Demo.On) { now = Demo.Weather; changed(); return; }
            if (!Enabled) return;
            http ??= new() { Timeout = TimeSpan.FromSeconds(15) };
            var s = Settings.Current;
            var url = string.Create(CultureInfo.InvariantCulture,
                $"https://api.open-meteo.com/v1/forecast?latitude={s.WeatherLatitude:0.##}&longitude={s.WeatherLongitude:0.##}") +
                "&current=temperature_2m,apparent_temperature,weather_code,is_day,wind_speed_10m" +
                "&daily=weather_code,temperature_2m_max,temperature_2m_min&timezone=auto&forecast_days=5&wind_speed_unit=ms";
            using var doc = JsonDocument.Parse(await http.GetStringAsync(url));
            now = Read(doc.RootElement);
            changed();
        }
        // Нет сети - обычное дело, в журнал не пишем, просто спросим позже.
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException) { next = RetryMs; }
        catch (Exception e) when (e is JsonException or KeyNotFoundException or InvalidOperationException or FormatException) { Log.Error(e); }
        finally { try { timer.Change(next, Timeout.Infinite); } catch (ObjectDisposedException) { } }
    }

    static Forecast Read(JsonElement root)
    {
        var c = root.GetProperty("current");
        var d = root.GetProperty("daily");
        var days = new List<Day>();
        for (var i = 0; i < d.GetProperty("time").GetArrayLength(); i++)
            days.Add(new(DateTime.Parse(d.GetProperty("time")[i].GetString()!, CultureInfo.InvariantCulture),
                SkyOf(d.GetProperty("weather_code")[i].GetInt32()),
                Whole(d.GetProperty("temperature_2m_min")[i]), Whole(d.GetProperty("temperature_2m_max")[i])));
        return new(Whole(c.GetProperty("temperature_2m")), Whole(c.GetProperty("apparent_temperature")),
            c.GetProperty("wind_speed_10m").GetDouble(), SkyOf(c.GetProperty("weather_code").GetInt32()),
            c.GetProperty("is_day").GetInt32() == 1, days, DateTime.UtcNow);
    }

    static int Whole(JsonElement e) => (int)Math.Round(e.GetDouble(), MidpointRounding.AwayFromZero);

    static Sky SkyOf(int wmo) => wmo switch // коды погоды ВМО
    {
        0 => Sky.Clear,
        1 or 2 => Sky.Partly,
        3 => Sky.Cloudy,
        45 or 48 => Sky.Fog,
        71 or 73 or 75 or 77 or 85 or 86 => Sky.Snow,
        >= 95 => Sky.Storm,
        >= 51 => Sky.Rain,
        _ => Sky.Cloudy,
    };

    // Мили и Фаренгейт - там, где так принято, и только с нерусским текстом.
    static bool Miles => !Lang.IsRussian && !RegionInfo.CurrentRegion.IsMetric;

    public static string Degrees(int t) => Miles ? $"{Math.Round(t * 1.8 + 32)}°" : t > 0 && Lang.IsRussian ? $"+{t}°" : $"{t}°";

    public static string Breeze(double metres) => Miles ? T("Ветер {0} миль/ч", Math.Round(metres * 2.237)) : T("Ветер {0} м/с", Math.Round(metres));

    public static string Name(Sky s) => s switch
    {
        Sky.Clear => T("Ясно"), Sky.Partly => T("Переменная облачность"), Sky.Cloudy => T("Облачно"), Sky.Fog => T("Туман"),
        Sky.Rain => T("Дождь"), Sky.Snow => T("Снег"), _ => T("Гроза"),
    };

    public void Dispose()
    {
        timer.Dispose();
        http?.Dispose();
    }
}
