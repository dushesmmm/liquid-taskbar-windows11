using System.Runtime.InteropServices;

namespace WindowsBar.Native;

/// <summary>Какой файл в проводнике выбран и какой лежит под мышкой. Отвечает сам проводник, внутрь него не лезем.
/// Звать из фонового потока в режиме STA: из MTA он не говорит, какая вкладка чья.</summary>
static unsafe class ExplorerFiles
{
    [StructLayout(LayoutKind.Sequential)]
    struct ThreadInfo { public int Size, Flags; public nint Active, Focus, Capture, Menu, MoveSize, Caret; public Rect CaretRect; }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern nint FindWindowExW(nint parent, nint after, string? name, string? title);
    [DllImport("user32.dll")] static extern nint WindowFromPoint(Point p);
    [DllImport("user32.dll")] static extern bool GetGUIThreadInfo(uint thread, ref ThreadInfo info);
    [DllImport("ole32.dll")] static extern int CoCreateInstance(in Guid cls, nint outer, int context, in Guid iid, out nint p);

    static nint automation, walker;

    public static bool IsExplorer(nint window) => window != 0 && Win32.ClassOf(window) == "CabinetWClass";

    /// <summary>Впереди проводник, и текст в нём сейчас не набирают: ни поиск, ни адрес, ни новое имя. Быстро, можно звать из перехвата клавиш.</summary>
    public static bool HasKeys()
    {
        if (!IsExplorer(Win32.GetForegroundWindow())) return false;
        var info = new ThreadInfo { Size = sizeof(ThreadInfo) };
        return GetGUIThreadInfo(0, ref info) && (info.Focus == 0 || Win32.ClassOf(info.Focus) is "DirectUIHWND" or "SHELLDLL_DefView" or "SysTreeView32" or "CabinetWClass" or "ShellTabWindowClass");
    }

    /// <summary>Полный путь выбранного файла открытой вкладки. null - ничего не выбрано или на диске такого нет.</summary>
    public static string? Selected(nint window) => InView(window, SelectedIn);

    /// <summary>Файл этого окна под точкой экрана. null - там не файл.</summary>
    public static string? Under(nint window, Point p)
    {
        if (Win32.GetAncestor(WindowFromPoint(p), 2 /* ROOT */) != window || ItemAt(p) is not var (name, index)) return null;
        // Имя сверяем: лучше ничего, чем чужая картинка.
        return InView(window, view => ItemOf(view, index) is var (shown, path) && shown == name ? path : null);
    }

    // Номер файла в списке знает UI Automation, тот же доступ, что у чтецов экрана.
    static (string Name, int Index)? ItemAt(Point p)
    {
        if (automation == 0)
        {
            if (CoCreateInstance(new("FF48DBA4-60EF-4201-AA87-54103EEF594E"), 0, 1, new("30CBE57D-D9D0-452A-AB13-7AC5AC4825EE"), out automation) < 0) return null;
            nint w;
            if (((delegate* unmanaged[Stdcall]<nint, nint*, int>)Slot(automation, 14 /* ControlViewWalker */))(automation, &w) >= 0) walker = w;
        }
        nint e;
        if (((delegate* unmanaged[Stdcall]<nint, Point, nint*, int>)Slot(automation, 7 /* ElementFromPoint */))(automation, p, &e) < 0) return null;
        // Под точкой бывает значок или подпись, сам файл - выше.
        for (var depth = 0; e != 0 && depth < 4; depth++)
        {
            if (Text(e, 30 /* ClassName */) == "UIItem")
            {
                var name = Text(e, 23);
                var ok = int.TryParse(Text(e, 29 /* AutomationId */), out var index);
                Marshal.Release(e);
                return ok && name != null ? (name, index) : null;
            }
            nint up = 0;
            if (walker != 0) _ = ((delegate* unmanaged[Stdcall]<nint, nint, nint*, int>)Slot(walker, 3 /* GetParent */))(walker, e, &up);
            Marshal.Release(e);
            e = up;
        }
        if (e != 0) Marshal.Release(e);
        return null;
    }

    static string? Text(nint element, int slot)
    {
        nint s;
        if (((delegate* unmanaged[Stdcall]<nint, nint*, int>)Slot(element, slot))(element, &s) < 0 || s == 0) return null;
        try { return Marshal.PtrToStringBSTR(s); }
        finally { Marshal.FreeBSTR(s); }
    }

    // Спросить список файлов открытой вкладки.
    static string? InView(nint window, Func<nint, string?> ask)
    {
        var tab = FindWindowExW(window, 0, "ShellTabWindowClass", null); // первая - та, что открыта
        if (tab == 0 || CoCreateInstance(new("9BA05972-F6A8-11CF-A442-00A0C90A8F39"), 0, 4, new("85CB6900-4D95-11CF-960C-0080C7F4EE85"), out var windows) < 0) return null;
        try
        {
            int count;
            if (((delegate* unmanaged[Stdcall]<nint, int*, int>)Slot(windows, 7))(windows, &count) < 0) return null;
            for (var i = 0; i < count; i++)
            {
                var number = new Variant { Type = 3 /* VT_I4 */, Value = i };
                nint w;
                if (((delegate* unmanaged[Stdcall]<nint, Variant*, nint*, int>)Slot(windows, 8 /* Item */))(windows, &number, &w) != 0 || w == 0) continue;
                var view = ViewOf(w, tab);
                Marshal.Release(w);
                if (view == 0) continue;
                try { return ask(view); }
                finally { Marshal.Release(view); }
            }
            return null;
        }
        finally { Marshal.Release(windows); }
    }

    // Список файлов вкладки (IFolderView2), 0 - это другая вкладка.
    static nint ViewOf(nint window, nint tab)
    {
        if (Query(window, new("6D5140C1-7436-11CE-8034-00AA006009FA")) is not (not 0 and var services)) return 0;
        nint browser = 0, view = 0, handle;
        Guid top = new("4C96BE40-915C-11CF-99D3-00AA004AE837"), iid = new("000214E2-0000-0000-C000-000000000046");
        _ = ((delegate* unmanaged[Stdcall]<nint, Guid*, Guid*, nint*, int>)Slot(services, 3))(services, &top, &iid, &browser);
        Marshal.Release(services);
        if (browser == 0) return 0;
        if (((delegate* unmanaged[Stdcall]<nint, nint*, int>)Slot(browser, 3 /* GetWindow */))(browser, &handle) >= 0 && handle == tab)
            _ = ((delegate* unmanaged[Stdcall]<nint, nint*, int>)Slot(browser, 15 /* QueryActiveShellView */))(browser, &view);
        Marshal.Release(browser);
        if (view == 0) return 0;
        var files = Query(view, new("1AF3A467-214F-4298-908E-06B03E0B39F9"));
        Marshal.Release(view);
        return files;
    }

    static string? SelectedIn(nint view)
    {
        var next = (delegate* unmanaged[Stdcall]<nint, int, int*, int>)Slot(view, 31 /* GetSelectedItem */);
        int index, second;
        if (next(view, -1, &index) != 0 || index < 0) return null;
        // Выбрано несколько - показываем тот, на котором рамка.
        if (next(view, index, &second) == 0 && second > index)
        {
            int framed;
            if (((delegate* unmanaged[Stdcall]<nint, int*, int>)Slot(view, 10 /* GetFocusedItem */))(view, &framed) == 0 && framed >= 0) index = framed;
        }
        return ItemOf(view, index)?.Path;
    }

    static (string? Name, string? Path)? ItemOf(nint view, int index)
    {
        var iid = typeof(IShellItem).GUID;
        nint p;
        if (((delegate* unmanaged[Stdcall]<nint, int, Guid*, nint*, int>)Slot(view, 29 /* GetItem */))(view, index, &iid, &p) < 0 || p == 0) return null;
        var item = (IShellItem)Marshal.GetObjectForIUnknown(p);
        Marshal.Release(p);
        try
        {
            _ = item.GetDisplayName(0, out var name);
            return (name, item.GetDisplayName(0x80058000 /* FILESYSPATH */, out var path) < 0 ? null : path);
        }
        finally { Marshal.ReleaseComObject(item); }
    }

    [StructLayout(LayoutKind.Sequential)] struct Variant { public ushort Type; ushort a, b, c; public long Value; nint d; }

    static nint Slot(nint obj, int i) => (*(nint**)obj)[i];

    static nint Query(nint obj, Guid iid) => Marshal.QueryInterface(obj, ref iid, out var p) < 0 ? 0 : p;
}
