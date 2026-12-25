using System.Diagnostics;
using System.Runtime.InteropServices;

namespace WindowsBar.Native;

/// <summary>Значок программы в трее. Pixels - BGRA с умноженной альфой.</summary>
sealed record TrayIcon(nint Window, uint Id, Guid Guid)
{
    public uint Callback { get; init; }
    public int Version { get; init; }
    public string Tip { get; init; } = "";
    public bool Hidden { get; init; }
    public (byte[] Pixels, int Width, int Height)? Picture { get; init; }
    public string Program { get; init; } = "";

    public string Name => Tip.Length > 0 ? Tip.Split('\n')[0].Trim() : Program;
    public bool Is(nint window, uint id, Guid guid) => Guid != default || guid != default ? Guid == guid : Window == window && Id == id;
}

/// <summary>Что сейчас лежит в трее и как ему передать клик.</summary>
static class TrayIcons
{
    const uint Magic = 0x34753423;
    const int Add = 0, Modify = 1, Delete = 2, SetVersion = 4;
    // Поля NOTIFYICONDATA в сообщении: ссылки всегда по 4 байта. Перед ней 8 байт: метка и команда.
    const int Body = 8, WindowAt = Body + 4, IdAt = Body + 8, FlagsAt = Body + 12, CallbackAt = Body + 16, IconAt = Body + 20, TipAt = Body + 24,
        StateAt = Body + 280, MaskAt = Body + 284, VersionAt = Body + 800, GuidAt = Body + 936;

    [DllImport("user32.dll")] static extern bool IsWindow(nint h);
    [DllImport("user32.dll")] static extern bool AllowSetForegroundWindow(int pid);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(nint h, out int pid);

    static readonly object Gate = new();
    static List<TrayIcon> all = [];

    /// <summary>Зовут из потока трея.</summary>
    public static Action? Changed { get; set; }
    /// <summary>Где значки на экране: программы спрашивают, чтобы открыть окно рядом.</summary>
    public static Dictionary<(nint, uint), Rect> Places { get; set; } = [];

    public static List<TrayIcon> Visible
    {
        get { lock (Gate) return all.Where(i => !i.Hidden && i.Picture != null && (!Sys.Demo.On || Sys.Demo.IsOurs(i.Window))).ToList(); }
    }

    static void Set(List<TrayIcon> now)
    {
        lock (Gate) all = now;
        Changed?.Invoke();
    }

    public static void DropDead()
    {
        if (all.Exists(i => !IsWindow(i.Window))) Set(all.Where(i => IsWindow(i.Window)).ToList());
    }

    /// <returns>true - значок наш, программе надо ответить «готово».</returns>
    public static bool Take(nint data, int size)
    {
        if (size < Body + 280 || (uint)Marshal.ReadInt32(data) != Magic) return false;
        int Int(int at) => at + 4 <= size ? Marshal.ReadInt32(data, at) : 0;
        var (command, flags) = (Int(4), Int(FlagsAt));
        var (window, id) = ((nint)(uint)Int(WindowAt), (uint)Int(IdAt));
        var guid = (flags & 0x20) != 0 && GuidAt + 16 <= size ? Marshal.PtrToStructure<Guid>(data + GuidAt) : default;
        // Звук, сеть, батарея самой Windows: они у нас уже есть на баре.
        if (guid.ToString().StartsWith("7820ae7")) return false;
        var at = all.FindIndex(i => i.Is(window, id, guid));
        if (command == Delete)
        {
            if (at < 0) return false;
            Set(all.Where((_, i) => i != at).ToList());
            return true;
        }
        if (command == SetVersion && at >= 0)
        {
            Set(all.Select((x, i) => i == at ? x with { Version = Int(VersionAt) } : x).ToList());
            return true;
        }
        if (command is not (Add or Modify) || !IsWindow(window)) return false;
        var icon = at >= 0 ? all[at] with { Window = window, Id = id } : new TrayIcon(window, id, guid) { Program = ProgramOf(window) };
        if ((flags & 1) != 0) icon = icon with { Callback = (uint)Int(CallbackAt) };
        if ((flags & 2) != 0) icon = icon with { Picture = IconPixels.Read((nint)(uint)Int(IconAt)) };
        if ((flags & 4) != 0) icon = icon with { Tip = Text(data + TipAt, 128) };
        if ((flags & 8) != 0 && (Int(MaskAt) & 1) != 0) icon = icon with { Hidden = (Int(StateAt) & 1) != 0 };
        if (at < 0) Set([.. all, icon]);
        else if (icon != all[at]) Set(all.Select((x, i) => i == at ? icon : x).ToList());
        return true;
    }

    static string Text(nint at, int max)
    {
        var s = Marshal.PtrToStringUni(at, max);
        var end = s.IndexOf('\0');
        return (end < 0 ? s : s[..end]).Trim();
    }

    public static int PidOf(nint window)
    {
        GetWindowThreadProcessId(window, out var pid);
        return pid;
    }

    static string ProgramOf(nint window)
    {
        GetWindowThreadProcessId(window, out var pid);
        try
        {
            using var p = Process.GetProcessById(pid);
            try { return p.MainModule?.FileVersionInfo.FileDescription is { Length: > 0 } name ? name : p.ProcessName; }
            catch (System.ComponentModel.Win32Exception) { return p.ProcessName; } // запущена от администратора
        }
        catch (Exception e) when (e is ArgumentException or InvalidOperationException) { return ""; }
    }

    /// <summary>Ответ на Shell_NotifyIconGetRect: 1 - левый верхний угол, 2 - ширина и высота.</summary>
    public static nint Where(nint data, int size)
    {
        if (size < 24 || (uint)Marshal.ReadInt32(data) != Magic) return 0;
        var (window, id) = ((nint)(uint)Marshal.ReadInt32(data, 16), (uint)Marshal.ReadInt32(data, 20));
        if (window == 0 && size >= 40 && Marshal.PtrToStructure<Guid>(data + 24) is var guid && all.Find(i => i.Guid == guid && guid != default) is { } known) (window, id) = (known.Window, known.Id);
        if (!Places.TryGetValue((window, id), out var place)) return 0;
        static nint Pack(int x, int y) => (nint)(uint)((y << 16) | (x & 0xFFFF));
        return Marshal.ReadInt32(data, 4) switch { 1 => Pack(place.Left, place.Top), 2 => Pack(place.Width, place.Height), _ => 0 };
    }

    /// <summary>Передать клик так, как это делает родная панель.</summary>
    /// <param name="down">WM_LBUTTONDOWN, WM_RBUTTONDOWN или WM_MBUTTONDOWN.</param>
    public static void Click(TrayIcon icon, uint down)
    {
        GetWindowThreadProcessId(icon.Window, out var pid);
        AllowSetForegroundWindow(pid); // иначе меню программы не закроется по клику мимо
        Win32.GetCursorPos(out var p);
        void Send(uint what)
        {
            var (w, l) = icon.Version >= 4
                ? ((nint)(uint)((p.Y << 16) | (p.X & 0xFFFF)), (nint)(uint)((icon.Id << 16) | what))
                : ((nint)icon.Id, (nint)what);
            Win32.PostMessageW(icon.Window, icon.Callback, w, l);
        }
        Send(down);
        Send(down + 1);
        if (icon.Version < 3) return;
        if (down == 0x201) Send(0x400 /* NIN_SELECT */);
        if (down == 0x204) Send(0x7B /* WM_CONTEXTMENU */);
    }

    /// <summary>Двойной клик: часть программ открывается только по нему.</summary>
    public static void DoubleClick(TrayIcon icon)
    {
        Win32.GetCursorPos(out var p);
        foreach (var what in new uint[] { 0x203, 0x202 })
            if (icon.Version >= 4) Win32.PostMessageW(icon.Window, icon.Callback, (nint)(uint)((p.Y << 16) | (p.X & 0xFFFF)), (nint)(uint)((icon.Id << 16) | what));
            else Win32.PostMessageW(icon.Window, icon.Callback, (nint)icon.Id, (nint)what);
    }
}
