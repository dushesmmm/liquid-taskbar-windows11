using System.Runtime.InteropServices;
using System.Text;
using WindowsBar.Native;

namespace WindowsBar.Apps;

sealed record JumpEntry(string Title, string File, string? Args, string? Dir);
sealed record JumpGroup(string? Title, List<JumpEntry> Entries);

/// <summary>То же, что родная панель показывает по правому клику: задачи программы и недавнее. Только читаем.</summary>
static class JumpList
{
    const int MaxPerGroup = 6;
    const string LinkClass = "00021401-0000-0000-C000-000000000046";
    static readonly string Folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Recent), "CustomDestinations");

    public static List<JumpGroup> For(AppIdentity app)
    {
        if (Sys.Demo.On) return [new(T("Задачи"), [new(T("Новое окно"), "", null, null), new(T("Новое окно в режиме инкогнито"), "", null, null)])];
        var id = app.IsExplorer ? AppIdentity.ExplorerId : app.AppId ?? (app.Exe == null ? null : KnownFolders.Encode(app.Exe));
        if (id == null) return [];
        try
        {
            var file = Path.Combine(Folder, Hash(id) + ".customDestinations-ms");
            var groups = File.Exists(file) ? Parse(File.ReadAllBytes(file), id) : [];
            // Своего списка нет - Windows сама помнит, что открывали.
            if (groups.Count == 0) groups.Add(app.IsExplorer ? Known(id, 1, T("Часто открываемые")) : Known(id, 0, T("Недавние")));
            groups.RemoveAll(g => g.Entries.Count == 0);
            return groups;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or COMException or InvalidCastException or ArgumentException)
        {
            Log.Error(e);
            return [];
        }
    }

    static List<JumpGroup> Parse(byte[] b, string id)
    {
        var groups = new List<JumpGroup>();
        var stream = JumpListInterop.SHCreateMemStream(b, b.Length);
        if (stream == 0) return groups;
        var s = (System.Runtime.InteropServices.ComTypes.IStream)Marshal.GetObjectForIUnknown(stream);
        try
        {
            Int(); // версия
            var count = Int();
            Int();
            for (var i = 0; i < count; i++)
            {
                var type = Int();
                if (type == 1) groups.Add(Int() == 1 ? Known(id, 1, T("Часто открываемые")) : Known(id, 0, T("Недавние")));
                else if (type is 0 or 2)
                {
                    var title = type == 0 ? Encoding.Unicode.GetString(Bytes(BitConverter.ToUInt16(Bytes(2)) * 2)) : null;
                    var entries = new List<JumpEntry>();
                    for (var left = Int(); left > 0; left--)
                    {
                        if (new Guid(Bytes(16)) != new Guid(LinkClass)) return groups; // дальше не разобрать
                        var link = JumpListInterop.Create(LinkClass);
                        if (((IPersistStream)link).Load(stream) < 0) return groups;
                        if (FromLink(link) is { } e && entries.Count < MaxPerGroup) entries.Add(e);
                    }
                    groups.Add(new(title == null ? T("Задачи") : JumpListInterop.Resolve(title), entries));
                }
                else return groups;
                if ((uint)Int() != 0xBABFFBAB) return groups;
            }
            return groups;
        }
        finally { Marshal.Release(stream); }

        int Int() => BitConverter.ToInt32(Bytes(4));
        byte[] Bytes(int n)
        {
            var buf = new byte[n];
            s.Read(buf, n, 0);
            return buf;
        }
    }

    static JumpGroup Known(string id, int kind, string title)
    {
        var entries = new List<JumpEntry>();
        var lists = (IApplicationDocumentLists)JumpListInterop.Create("86BEC222-30F2-47E0-9F25-60D11CD75C28");
        if (lists.SetAppID(id) >= 0 && lists.GetList(kind, MaxPerGroup, typeof(IObjectArray).GUID, out var o) >= 0 && o is IObjectArray all)
        {
            all.GetCount(out var n);
            for (var i = 0; i < n; i++)
            {
                if (all.GetAt(i, new Guid("00000000-0000-0000-C000-000000000046"), out var item) < 0) continue;
                if (item is IShellItem si && si.GetDisplayName(0x80028000 /* полный путь */, out var path) >= 0 && path != null)
                {
                    si.GetDisplayName(0, out var name);
                    entries.Add(new(name ?? Path.GetFileName(path), path, null, null));
                }
                else if (item is IShellLinkW && FromLink(item) is { } e) entries.Add(e);
            }
        }
        return new(title, entries);
    }

    static JumpEntry? FromLink(object link)
    {
        var l = (IShellLinkW)link;
        string Text(Action<StringBuilder> read) { var s = new StringBuilder(2048); read(s); return s.ToString(); }
        var path = Text(s => l.GetPath(s, s.Capacity, 0, 0));
        var (args, dir) = (Text(s => l.GetArguments(s, s.Capacity)), Text(s => l.GetWorkingDirectory(s, s.Capacity)));
        var title = Shell.Read((IPropertyStore)link, PropertyKey.Title); // после этого ссылка освобождена
        if (path.Length == 0 || title == null) return null; // разделители и ссылки без файла
        return new(JumpListInterop.Resolve(title), path, args, dir);
    }

    /// <summary>Имя файла списка - CRC-64 от ид программы.</summary>
    static string Hash(string id)
    {
        var c = ulong.MaxValue;
        foreach (var b in Encoding.Unicode.GetBytes(id.ToUpperInvariant()))
        {
            c ^= b;
            for (var i = 0; i < 8; i++) c = (c >> 1) ^ ((c & 1) != 0 ? 0x92C64265D32139A4 : 0);
        }
        return c.ToString("x");
    }
}
