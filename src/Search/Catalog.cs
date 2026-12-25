using WindowsBar.Apps;
using WindowsBar.Native;

namespace WindowsBar.Search;

/// <summary>Все программы, которые знает «Пуск» Windows. Читается в потоке поиска.</summary>
static class Catalog
{
    static readonly string[] Junk = ["uninstall", "удалить ", "удаление ", "деинсталл", "readme", "release notes", "documentation", "manuals", "website", "веб-сайт"];
    static readonly string[] Documents = [".html", ".htm", ".chm", ".txt", ".url", ".pdf", ".rtf"];

    public static List<Pin> Read()
    {
        var list = new List<Pin>();
        dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application")!)!;
        foreach (dynamic i in shell.NameSpace("shell:AppsFolder").Items())
        {
            string name = i.Name, id = i.Path;
            if (id.StartsWith("http") || Documents.Any(d => id.EndsWith(d, StringComparison.OrdinalIgnoreCase))) continue;
            if (Junk.Any(j => name.Contains(j, StringComparison.OrdinalIgnoreCase))) continue;
            list.Add(id == AppIdentity.ExplorerId
                ? new(name, AppIdentity.ExplorerPath, id, AppIdentity.ExplorerPath)
                : new(name, @"shell:AppsFolder\" + id, id, KnownFolders.Decode(id)));
        }
        return list;
    }
}
