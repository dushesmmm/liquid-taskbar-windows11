using System.Text.Json;

namespace WindowsBar.Sys;

sealed record Place(string Name, string Where, double Latitude, double Longitude);

/// <summary>Город по названию: спрашиваем там же, где погоду, и только когда человек сам ищет.</summary>
static class Places
{
    /// <returns>null - нет сети или сервер не ответил.</returns>
    public static async Task<List<Place>?> Find(string name)
    {
        try
        {
            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
            var json = await http.GetStringAsync($"https://geocoding-api.open-meteo.com/v1/search?count=8&language={Lang.Code}&format=json&name={Uri.EscapeDataString(name)}");
            using var doc = JsonDocument.Parse(json);
            if (!doc.RootElement.TryGetProperty("results", out var found)) return [];
            return found.EnumerateArray().Select(p => new Place(Text(p, "name"),
                string.Join(", ", new[] { Text(p, "admin1"), Text(p, "country") }.Where(s => s.Length > 0).Distinct()),
                p.GetProperty("latitude").GetDouble(), p.GetProperty("longitude").GetDouble())).ToList();
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or JsonException or KeyNotFoundException) { return null; }

        static string Text(JsonElement p, string key) => p.TryGetProperty(key, out var v) ? v.GetString() ?? "" : "";
    }
}
