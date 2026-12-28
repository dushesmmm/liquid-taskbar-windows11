using System.Diagnostics;
using System.Runtime.InteropServices;
using WindowsBar.Native;

namespace WindowsBar.Sys;

/// <summary>Песня из очереди Spotify.</summary>
readonly record struct NextSong(string Title, string Artist);

/// <summary>Что заиграет дальше. Windows этого не знает, но Spotify показывает у себя в окне: одну песню - на экране «Сейчас играет», все - в открытой очереди. Очередь закрыта - смотрим в плейлист, если он открыт в окне и песни идут подряд.
/// Читаем только подписи, ничего не нажимаем. Узнаём по устройству панели, а не по словам: язык у Spotify бывает любой.</summary>
static class SpotifyQueue
{
    const int Button = 50000, Hyperlink = 50005, Picture = 50006, DataItem = 50029, TreeItem = 50024, Group = 50026, Pane = 50033, ControlType = 30003, Name = 30005, Id = 30011, Descendants = 4;
    static IUIAutomation? automation;
    static nint window;

    /// <summary>Из чужого потока: окно Spotify отвечает до четверти секунды.</summary>
    /// <param name="now">Что играет, ключ песни.</param>
    /// <param name="straight">Песни идут подряд, без перемешивания: порядок плейлиста и есть очередь.</param>
    public static List<NextSong> Read(int most, string now = "", bool straight = false)
    {
        try
        {
            foreach (var p in Process.GetProcessesByName("Spotify"))
                using (p) if (p.MainWindowHandle != 0) window = p.MainWindowHandle; // спрятали в трей - помним прежнее окно, оно отвечает
            if (window == 0) return [];
            var queue = Songs(Parts(true, Button, Hyperlink, TreeItem, Group, Pane), most);
            return queue.Count > 1 || !straight || now == "" ? queue : After(Playlist(), queue, now);
        }
        catch (Exception e) when (e is COMException or InvalidCastException or InvalidOperationException or System.ComponentModel.Win32Exception) { return []; }
    }

    readonly record struct Part(int Kind, string Name, string Id);

    // Плейлист, начиная с играющей песни. Spotify назвал следующей другую - значит, играет не этот плейлист или песню поставили вне очереди.
    static List<NextSong> After(List<NextSong> list, List<NextSong> queue, string now)
    {
        static string Of(NextSong s) => Wallpaper.QueueMemory.Key(s.Title, s.Artist);
        var at = list.FindIndex(s => Of(s) == now);
        if (at < 0 || at == list.Count - 1) return queue;
        return queue.Count == 1 && Of(queue[0]) != now && Of(queue[0]) != Of(list[at + 1]) ? queue : list[at..];
    }

    /// <summary>Песни открытого плейлиста или альбома: те строки, что Spotify держит в окне, - видимые и немного вокруг.</summary>
    public static List<NextSong> Playlist()
    {
        var parts = Parts(false, Button, Hyperlink, Picture, DataItem);
        var songs = new List<NextSong>();
        // Строка: ячейка с номером, в ней кнопка, потом ячейка «название, значок, исполнители», внутри неё значок и ссылки на исполнителей.
        for (var i = 1; i + 2 < parts.Count; i++)
        {
            if (parts[i].Kind != Button || parts[i - 1].Kind != DataItem || parts[i + 1].Kind != DataItem) continue;
            var (badges, artists) = (new List<string>(), new List<string>());
            for (var k = i + 2; k < parts.Count && parts[k].Kind is Picture or Hyperlink; k++) if (parts[k].Name != "") (parts[k].Kind == Picture ? badges : artists).Add(parts[k].Name);
            if (artists.Count == 0) continue;
            var text = parts[i + 1].Name;
            var end = text.LastIndexOf(" " + string.Join(" , ", artists), StringComparison.Ordinal);
            if (end < 0) end = text.LastIndexOf(" " + artists[0], StringComparison.Ordinal);
            if (end <= 0) continue;
            text = text[..end].TrimEnd();
            for (var k = badges.Count - 1; k >= 0; k--) if (text.EndsWith(" " + badges[k], StringComparison.Ordinal)) text = text[..^badges[k].Length].TrimEnd();
            songs.Add(new(text, string.Join(", ", artists)));
        }
        return songs;
    }

    // Подписи по порядку: правая панель или всё, что до неё.
    static List<Part> Parts(bool panel, params int[] kinds)
    {
        var parts = new List<Part>();
        automation ??= (IUIAutomation)new CUIAutomation();
        if (automation.ElementFromHandle(window, out var root) < 0 || root == null) { window = 0; return parts; }
        object? only = null;
        foreach (var kind in kinds)
        {
            if (automation.CreatePropertyCondition(ControlType, kind, out var one) < 0 || one == null) return parts;
            if (only == null) only = one;
            else if (automation.CreateOrCondition(only, one, out only) < 0 || only == null) return parts;
        }
        if (root.FindAll(Descendants, only!, out var all) < 0 || all == null) return parts;
        all.Length(out var n);
        var inside = false;
        for (var i = 0; i < n; i++)
        {
            if (all.GetElement(i, out var e) < 0 || e == null) continue;
            string Text(int property) => e.GetCurrentPropertyValue(property, out var v) >= 0 && v is string s ? s : "";
            var id = Text(Id);
            inside |= id.StartsWith("Desktop_PanelContainer", StringComparison.Ordinal);
            if (inside && !panel) break;
            if (inside == panel) parts.Add(new(e.GetCurrentPropertyValue(ControlType, out var k) >= 0 && k is int kind ? kind : 0, Text(Name).Trim(), id));
        }
        return parts;
    }

    static List<NextSong> Songs(List<Part> parts, int most)
    {
        // Рядом с очередью вкладка с прошлыми песнями, она нам не нужна.
        var end = parts.FindIndex(p => p.Id == "history-panel");
        if (end < 0) end = parts.Count;
        var songs = new List<NextSong>();
        void Add(int i, int stop)
        {
            var artists = new List<string>();
            for (var k = i + 1; k < stop && parts[k].Kind != TreeItem; k++) if (parts[k].Kind == Hyperlink && parts[k].Name != "") artists.Add(parts[k].Name);
            if (parts[i].Name != "" && artists.Count > 0) songs.Add(new(parts[i].Name, string.Join(", ", artists)));
        }
        for (var i = 0; i < end && songs.Count < most; i++) if (parts[i].Kind == TreeItem) Add(i, end);
        if (songs.Count > 0) return songs;
        // Экран «Сейчас играет»: в самом низу кнопка «Показать очередь», сразу под ней следующая песня.
        var open = parts.FindLastIndex(p => p.Kind == Button && p.Id.StartsWith("react-aria", StringComparison.Ordinal));
        if (open >= 0 && parts.FindIndex(open + 1, p => p.Kind == Group && p.Name != "") is >= 0 and var next && next - open < 4) Add(next, Math.Min(parts.Count, next + 14));
        return songs;
    }
}
