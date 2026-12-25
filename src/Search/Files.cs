namespace WindowsBar.Search;

sealed record FoundFile(string Path, bool IsFolder, int Score);

/// <summary>Папки и файлы по имени: индекс Windows и свой список по дискам, которых в индексе нет. Работает в потоке поиска.</summary>
sealed class Files
{
    const int MaxDepth = 4, MaxOwn = 30_000;
    static readonly HashSet<string> Skip = new(StringComparer.OrdinalIgnoreCase)
        { "node_modules", "bin", "obj", "$RECYCLE.BIN", "System Volume Information", "WindowsApps", "__pycache__", "dist", "steamapps", "WpSystem", "WUDownloadCache" };

    readonly List<(string Path, bool IsFolder)> own = [];
    DateTime scanned;
    dynamic? connection;

    /// <summary>true - список перечитан.</summary>
    public bool Scan()
    {
        if (DateTime.UtcNow - scanned < TimeSpan.FromMinutes(10)) return false;
        scanned = DateTime.UtcNow;
        own.Clear();
        var system = Path.GetPathRoot(Environment.SystemDirectory);
        var queue = new Queue<(DirectoryInfo Folder, int Depth)>();
        foreach (var d in DriveInfo.GetDrives())
            if (d is { DriveType: DriveType.Fixed, IsReady: true } && d.Name != system) queue.Enqueue((d.RootDirectory, 1));
        // Вширь: если упрёмся в предел, верхние папки уже в списке.
        while (queue.Count > 0 && own.Count < MaxOwn)
        {
            var (folder, depth) = queue.Dequeue();
            try
            {
                foreach (var f in folder.EnumerateFileSystemInfos())
                {
                    if ((f.Attributes & (FileAttributes.Hidden | FileAttributes.System)) != 0 || f.Name[0] == '.' || Skip.Contains(f.Name)) continue;
                    own.Add((f.FullName, f is DirectoryInfo));
                    if (f is DirectoryInfo sub && depth < MaxDepth && (f.Attributes & FileAttributes.ReparsePoint) == 0) queue.Enqueue((sub, depth + 1));
                }
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { } // закрытая папка
        }
        own.TrimExcess();
        return true;
    }

    public List<FoundFile> Find(Matcher m, int max)
    {
        var found = new List<FoundFile>();
        foreach (var (path, isFolder) in own) Add(path, isFolder);
        foreach (var (path, isFolder) in Indexed(m)) Add(path, isFolder);
        return found.OrderByDescending(f => f.Score).ThenBy(f => f.Path.Length).DistinctBy(f => f.Path.ToLowerInvariant()).Take(max).ToList();

        void Add(string path, bool isFolder)
        {
            if (Rate(m, path, isFolder) is { } f) found.Add(f);
        }
    }

    /// <summary>null - не похоже.</summary>
    public static FoundFile? Rate(Matcher m, string path, bool isFolder)
    {
        var name = Path.GetFileName(path);
        if (Path.GetExtension(name).ToLowerInvariant() is ".lnk" or ".dll" or ".sys" or ".tmp") return null;
        var score = Math.Max(m.Score(name), isFolder ? 0 : m.Score(Path.GetFileNameWithoutExtension(name)) - 1);
        // Опечатки в именах файлов дают слишком много случайного.
        return score >= 55 ? new(path, isFolder, score + (isFolder ? 3 : 0) - 2 * path.Count(c => c == '\\')) : null;
    }

    List<(string, bool)> Indexed(Matcher m)
    {
        var list = new List<(string, bool)>();
        var words = new[] { m.Query, m.Swapped }.Select(q => string.Concat(q.Select(c => char.IsLetterOrDigit(c) ? c : ' ')).Trim()).Where(q => q.Length > 1).ToList();
        if (words.Count == 0) return list;
        var where = string.Join(" OR ", words.Select(w => $"CONTAINS(System.FileName, '\"{w}*\"')"));
        try
        {
            if (connection == null)
            {
                dynamic c = Activator.CreateInstance(Type.GetTypeFromProgID("ADODB.Connection")!)!;
                c.Open("Provider=Search.CollatorDSO;Extended Properties='Application=Windows';");
                connection = c;
            }
            dynamic rows = connection.Execute($"SELECT TOP 60 System.ItemUrl, System.ItemType FROM SystemIndex WHERE SCOPE='file:' AND ({where}) ORDER BY System.DateModified DESC");
            while (!(bool)rows.EOF)
            {
                if ((object)rows.Fields[0].Value is string url && url.StartsWith("file:"))
                {
                    var path = url[5..].TrimStart('/').Replace('/', '\\');
                    if (!path.Contains(@"\AppData\", StringComparison.OrdinalIgnoreCase) && !path.Contains(@"\node_modules\") && !path.Contains(@"\."))
                        list.Add((path, (object)rows.Fields[1].Value is "Directory"));
                }
                rows.MoveNext();
            }
            rows.Close();
        }
        catch (Exception e) when (e is System.Runtime.InteropServices.COMException or Microsoft.CSharp.RuntimeBinder.RuntimeBinderException)
        {
            connection = null; // поиск Windows выключен или перезапускается
        }
        return list;
    }
}
