using System.Diagnostics;
using System.Runtime.InteropServices;
using WindowsBar.Native;

namespace WindowsBar.Sys;

/// <summary>Песня из очереди Spotify.</summary>
readonly record struct NextSong(string Title, string Artist);

/// <summary>Что заиграет дальше. Windows этого не знает, но Spotify показывает у себя в окне: одну песню - на экране «Сейчас играет», все - в открытой очереди. Обе панели закрыты - узнать неоткуда.
/// Читаем только подписи, ничего не нажимаем. Узнаём по устройству панели, а не по словам: язык у Spotify бывает любой.</summary>
static class SpotifyQueue
{
    const int Button = 50000, Hyperlink = 50005, TreeItem = 50024, Group = 50026, Pane = 50033, ControlType = 30003, Name = 30005, Id = 30011, Descendants = 4;
    static IUIAutomation? automation;
    static nint window;

    /// <summary>Из чужого потока: окно Spotify отвечает до четверти секунды.</summary>
    public static List<NextSong> Read(int most)
    {
        try
        {
            foreach (var p in Process.GetProcessesByName("Spotify"))
                using (p) if (p.MainWindowHandle != 0) window = p.MainWindowHandle; // спрятали в трей - помним прежнее окно, оно отвечает
            return window == 0 ? [] : Songs(Parts(), most);
        }
        catch (Exception e) when (e is COMException or InvalidCastException or InvalidOperationException or System.ComponentModel.Win32Exception) { return []; }
    }

    readonly record struct Part(int Kind, string Name, string Id);

    // Подписи правой панели по порядку.
    static List<Part> Parts()
    {
        var parts = new List<Part>();
        automation ??= (IUIAutomation)new CUIAutomation();
        if (automation.ElementFromHandle(window, out var root) < 0 || root == null) { window = 0; return parts; }
        object? only = null;
        foreach (var kind in new[] { Button, Hyperlink, TreeItem, Group, Pane })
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
            if (inside) parts.Add(new(e.GetCurrentPropertyValue(ControlType, out var k) >= 0 && k is int kind ? kind : 0, Text(Name).Trim(), id));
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
