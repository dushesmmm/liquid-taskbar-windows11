using System.Collections.Concurrent;
using WindowsBar.Apps;

namespace WindowsBar.Search;

enum Kind { App, Page, File, Folder, Answer, Web }

/// <summary>Строка результата. Launch - что открыть, у ответа калькулятора - что скопировать.</summary>
sealed record Result(Kind Kind, string Title, string Note, string Launch, int Score, Pin? App = null);

/// <summary>Весь поиск. Программы, параметры и счёт отвечают сразу, файлы приходят следом из своего потока.</summary>
sealed class Engine
{
    public const int MaxRows = 7; // восьмая строка - поиск в интернете
    const int MaxFiles = 5, MaxPages = 3, Threshold = 42;

    readonly BlockingCollection<Action> work = [];
    readonly Files files = new();
    volatile List<Pin> apps = [];
    DateTime loaded;
    int asked;

    public Usage Usage { get; } = new();
    public IReadOnlyList<Pin> Apps => apps;
    /// <summary>Что закреплено в родном «Пуске». Читаем один раз, пока своего списка нет.</summary>
    public volatile List<Pin>? StartPins;

    public Engine()
    {
        var t = new Thread(() =>
        {
            foreach (var job in work.GetConsumingEnumerable())
                try { job(); }
                catch (Exception e) { Log.Error(e); }
        }) { IsBackground = true, Name = "Поиск", Priority = ThreadPriority.BelowNormal };
        t.SetApartmentState(ApartmentState.STA);
        t.Start();
    }

    /// <summary>Перечитать программы и диски, если давно не смотрели.</summary>
    public void Refresh(Action? ready = null) => work.Add(() =>
    {
        if (DateTime.UtcNow - loaded > TimeSpan.FromMinutes(5))
        {
            apps = Catalog.Read();
            if (Sys.Demo.On) apps = [.. apps.Where(Sys.Demo.Shows).Select(a => a with { Name = T(a.Name) }).Where(a => Lang.IsRussian || !a.Name.Any(c => c is >= 'а' and <= 'я'))];
            loaded = DateTime.UtcNow;
        }
        ready?.Invoke();
        if (Settings.Current.StartPins == null && StartPins == null)
        {
            StartPins = PinImport.FromStart(apps);
            ready?.Invoke();
        }
        // После чтения дисков остаётся гора мусора, а сам .NET отдаёт её неохотно.
        if (files.Scan()) GC.Collect(2, GCCollectionMode.Aggressive, true, true);
    });

    public List<Result> Quick(string text)
    {
        var m = new Matcher(text);
        var list = new List<Result>();
        foreach (var a in apps)
            if (Math.Max(m.Score(a.Name), Nicknames.Score(a.Name, m)) is >= Threshold and var s) list.Add(new(Kind.App, a.Name, "", a.Launch, s + 8 + Usage.Bonus(a.Launch, a.AppId), a));
        var pages = WindowsPages.All
            .Select(p => (Page: p, Score: Math.Max(Math.Max(m.Score(p.Name), m.Score(T(p.Name))), p.Words.Split(' ').Max(m.Score) - 14)))
            .Where(p => p.Score >= Threshold + 6).OrderByDescending(p => p.Score).Take(MaxPages);
        foreach (var (p, s) in pages) list.Add(new(Kind.Page, T(p.Name), T("Параметры Windows"), p.Uri, s + Usage.Bonus(p.Uri, null)));
        // Сайт нужен, когда самой программы нет.
        if (Nicknames.Site(m) is var (title, address) && !apps.Any(a => a.Name.StartsWith(title, StringComparison.OrdinalIgnoreCase)))
            list.Add(new(Kind.Web, T(title), new Uri(address).Host, address, 98));
        list = list.OrderByDescending(r => r.Score).ThenBy(r => r.Title.Length).Take(MaxRows).ToList();
        if (Calculator.Solve(text) is { } answer) list.Insert(0, new(Kind.Answer, answer, T("Enter скопирует"), answer, 200));
        return list.Take(MaxRows).ToList();
    }

    /// <summary>Найти файлы. Если пока ждали, набрали другое, старый запрос пропускаем.</summary>
    public void FindFiles(string text, Action<List<FoundFile>> found)
    {
        var id = Interlocked.Increment(ref asked);
        if (text.Trim().Length < 2 || Sys.Demo.On) return;
        work.Add(() =>
        {
            if (id != asked) return;
            var list = files.Find(new Matcher(text), MaxFiles);
            if (id == asked) found(list);
        });
    }

    public List<Result> Merge(List<Result> quick, List<FoundFile> found) => quick
        .Concat(found.Select(f => new Result(f.IsFolder ? Kind.Folder : Kind.File, Path.GetFileName(f.Path), Path.GetDirectoryName(f.Path) ?? "",
            f.Path, f.Score + Usage.Bonus(f.Path, null))))
        .OrderByDescending(r => r.Score).Take(MaxRows).ToList();

    /// <summary>Самые частые программы, сначала те, что уже стоят на баре.</summary>
    public List<Pin> Favorites(IEnumerable<Pin> bar, int max)
    {
        var first = bar.Select(b => apps.FirstOrDefault(a => new AppIdentity(a.AppId, a.Exe).Matches(new(b.AppId, b.Exe))) ?? b);
        var often = apps.Where(a => Usage.Count(a.Launch, a.AppId) > 0).OrderByDescending(a => Usage.Count(a.Launch, a.AppId));
        return first.Concat(often).DistinctBy(p => p.Name).Take(max).ToList();
    }
}
