using System.Text.RegularExpressions;
using WindowsBar.Native;
using WindowsBar.Search;

namespace WindowsBar.Apps;

/// <summary>Строка набора «Работа»: сайт, папка или программа, у программы может быть папка проекта, у любой строки - своё имя. В настройках это «Программа|папка|имя», выключенная начинается с минуса.</summary>
sealed record WorkItem(string Target, string? Folder, bool On, string? Name = null)
{
    public bool IsSite => Target.StartsWith("http://") || Target.StartsWith("https://");
    public bool IsPath => Target.Length > 2 && Target[1] == ':';
    public string Title => Name ?? (IsSite ? Short(Target) : IsPath ? Path.GetFileName(Target.TrimEnd('\\')) is { Length: > 0 } name ? name : Target : Target);
    /// <summary>Что произойдёт, словами.</summary>
    public string Note => IsSite ? T("Вкладка в браузере") + (Name != null ? ": " + Short(Target) : "")
        : IsPath ? (Directory.Exists(Target) ? T("Папка") : T("Файл")) + ": " + Target
        : (Name != null ? Target : T("Программа")) + (Folder != null ? ": " + Folder : "");

    /// <summary>Адрес без лишнего: github.com/user.</summary>
    public static string Short(string address)
    {
        var u = new Uri(address);
        return (u.Host.StartsWith("www.") ? u.Host[4..] : u.Host) + (u.IsDefaultPort ? "" : ":" + u.Port) + Uri.UnescapeDataString(u.PathAndQuery).TrimEnd('/');
    }

    public Pin? App(IReadOnlyList<Pin> apps) => IsSite || IsPath ? null
        : apps.FirstOrDefault(a => a.Name.StartsWith(Target, StringComparison.OrdinalIgnoreCase));

    public static WorkItem Read(string s)
    {
        var on = !s.StartsWith('-');
        var parts = (on ? s : s[1..]).Split('|', 3);
        string? Part(int i) => parts.Length > i && parts[i].Length > 0 ? parts[i] : null;
        return new(parts[0], Part(1), on, Part(2));
    }

    public override string ToString() => (On ? "" : "-") + Target + (Folder == null && Name == null ? "" : "|" + Folder) + (Name == null ? "" : "|" + Name);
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
                    var app = i.App(apps);
                    Shell.Open((i.Folder != null ? app?.Exe : null) ?? app?.Launch ?? i.Target, args: i.Folder == null ? null : $"\"{i.Folder}\"");
                }
                Browser.Open(items.Where(i => i.IsSite).Select(i => i.Target).ToList());
            }
            catch (Exception e) { Log.Error(e); }
        });
    }

    /// <summary>Адрес сайта, если это он. «github.com» и «localhost:3000» тоже годятся.</summary>
    public static string? Address(string text)
    {
        text = text.Trim();
        if (text.Length < 3 || text.Contains(' ')) return null;
        var local = text.StartsWith("localhost", StringComparison.OrdinalIgnoreCase);
        if (!text.Contains("://"))
        {
            // «сайт.» и «файл.txt» - ещё не адрес: после точки нужны хотя бы две буквы.
            var host = text.Split('/', '?', ':')[0];
            var dot = host.LastIndexOf('.');
            if (!local && (dot < 1 || host.Length - dot < 3 && !char.IsDigit(host[^1]))) return null;
            text = (local || host.All(c => char.IsDigit(c) || c == '.') ? "http://" : "https://") + text;
        }
        return Uri.TryCreate(text, UriKind.Absolute, out var u) && u.Scheme is "http" or "https" && u.Host.Length > 0 ? u.AbsoluteUri : null;
    }

    /// <summary>Как запомнить программу: год версии не пишем, после обновления он сменится.</summary>
    public static string NameOf(Pin app) => Regex.Replace(app.Name, @" \d{4}(\.\d+)*$", "");
}
