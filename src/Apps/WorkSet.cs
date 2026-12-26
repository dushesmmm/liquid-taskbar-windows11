using System.Text.RegularExpressions;
using WindowsBar.Native;
using WindowsBar.Search;

namespace WindowsBar.Apps;

/// <summary>Строка набора «Работа»: сайт, папка или программа, у программы может быть папка проекта. В настройках это «Программа|папка», выключенная начинается с минуса.</summary>
sealed record WorkItem(string Target, string? Folder, bool On)
{
    public bool IsSite => Target.StartsWith("http://") || Target.StartsWith("https://");
    public bool IsPath => Target.Length > 2 && Target[1] == ':';
    public string Title => IsSite ? new Uri(Target).Host.Replace("www.", "") : IsPath ? Path.GetFileName(Target.TrimEnd('\\')) is { Length: > 0 } name ? name : Target : Target;
    public string Note => IsSite || IsPath ? Target : Folder ?? T("Программа");

    public static WorkItem Read(string s)
    {
        var on = !s.StartsWith('-');
        var parts = (on ? s : s[1..]).Split('|', 2);
        return new(parts[0], parts.Length > 1 ? parts[1] : null, on);
    }

    public override string ToString() => (On ? "" : "-") + Target + (Folder == null ? "" : "|" + Folder);
}

/// <summary>Кнопка «Работа»: открывает всё нужное сразу.</summary>
static class WorkSet
{
    public static List<WorkItem> Items
    {
        get => (Settings.Current.Work ?? []).ConvertAll(WorkItem.Read);
        set
        {
            Settings.Current.Work = value.ConvertAll(i => i.ToString());
            Settings.Current.Save();
        }
    }

    public static void Start(IReadOnlyList<Pin> apps)
    {
        var items = Items.FindAll(i => i.On);
        Task.Run(() =>
        {
            try
            {
                foreach (var i in items.Where(i => !i.IsSite))
                {
                    // По имени, а не по пути: в пути у WebStorm версия, после обновления он сменится.
                    var app = i.IsPath ? null : apps.FirstOrDefault(a => a.Name.StartsWith(i.Target, StringComparison.OrdinalIgnoreCase));
                    Shell.Open((i.Folder != null ? app?.Exe : null) ?? app?.Launch ?? i.Target, args: i.Folder == null ? null : $"\"{i.Folder}\"");
                }
                Browser.Open(items.Where(i => i.IsSite).Select(i => i.Target).ToList());
            }
            catch (Exception e) { Log.Error(e); }
        });
    }

    /// <summary>Понять, что ввели: адрес, папка, программа или сокращение («дс», «вк»). null - не понял.</summary>
    public static WorkItem? Parse(string text, Engine engine)
    {
        text = text.Trim().Trim('"');
        if (text.Length < 2) return null;
        if (text.Length > 2 && text[1] == ':') return Path.Exists(text) ? new(text, null, true) : null;
        if (!text.Contains("://") && !text.Contains(' ') && (text.Contains('.') || text.StartsWith("localhost", StringComparison.OrdinalIgnoreCase)))
            text = (text.StartsWith("localhost", StringComparison.OrdinalIgnoreCase) || char.IsDigit(text[0]) ? "http://" : "https://") + text;
        if (text.Contains("://"))
            return Uri.TryCreate(text, UriKind.Absolute, out var u) && u.Scheme is "http" or "https" && u.Host.Length > 0 ? new(u.AbsoluteUri, null, true) : null;
        var best = engine.Quick(text).Find(r => r.Kind is Kind.App or Kind.Web && r.Score >= 80);
        if (best == null) return null;
        return new(best.Kind == Kind.Web ? best.Launch : Regex.Replace(best.Title, @" \d{4}(\.\d+)*$", ""), null, true); // год версии не запоминаем
    }
}
