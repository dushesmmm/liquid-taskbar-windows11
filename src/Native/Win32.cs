using System.Runtime.InteropServices;

namespace WindowsBar.Native;

[StructLayout(LayoutKind.Sequential)]
struct Rect
{
    public int Left, Top, Right, Bottom;
    public readonly int Width => Right - Left;
    public readonly int Height => Bottom - Top;
}

[StructLayout(LayoutKind.Sequential)]
struct Point { public int X, Y; }

[StructLayout(LayoutKind.Sequential)]
struct Msg { public nint Hwnd; public uint Message; public nint W, L; public uint Time; public Point Pt; }

[StructLayout(LayoutKind.Sequential)]
struct MonitorInfo { public int Size; public Rect Monitor, Work; public int Flags; }

[StructLayout(LayoutKind.Sequential)]
struct TrackMouse { public int Size, Flags; public nint Hwnd; public int HoverTime; }

[StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
struct WndClass
{
    public int Size, Style;
    public nint WndProc;
    public int ClsExtra, WndExtra;
    public nint Instance, Icon, Cursor, Background;
    public string? MenuName;
    public string ClassName;
    public nint IconSm;
}

[StructLayout(LayoutKind.Sequential)]
struct Placement { public int Size, Flags, Show; public Point Min, Max; public Rect Normal; }

delegate nint WndProc(nint hwnd, uint msg, nint w, nint l);
delegate bool EnumWindowsProc(nint hwnd, nint l);
delegate bool EnumMonitorsProc(nint monitor, nint dc, nint rect, nint l);
delegate void WinEventProc(nint hook, uint ev, nint hwnd, int obj, int child, uint thread, uint time);

static class Win32
{
    const string User = "user32.dll", Gdi = "gdi32.dll";

    [DllImport(User, CharSet = CharSet.Unicode, SetLastError = true)] public static extern ushort RegisterClassExW(ref WndClass c);
    [DllImport(User, CharSet = CharSet.Unicode, SetLastError = true)]
    public static extern nint CreateWindowExW(uint ex, string cls, string? title, uint style, int x, int y, int w, int h, nint parent, nint menu, nint inst, nint param);
    [DllImport(User)] public static extern bool DestroyWindow(nint h);
    [DllImport(User)] public static extern nint DefWindowProcW(nint h, uint m, nint w, nint l);
    [DllImport(User)] public static extern nint MonitorFromWindow(nint h, int flags);
    [DllImport(User)] public static extern int GetMessageW(out Msg m, nint h, uint min, uint max);
    [DllImport(User)] public static extern bool PeekMessageW(out Msg m, nint h, uint min, uint max, uint remove);
    [DllImport(User)] public static extern bool TranslateMessage(ref Msg m);
    [DllImport(User)] public static extern nint DispatchMessageW(ref Msg m);
    [DllImport(User)] public static extern bool PostMessageW(nint h, uint m, nint w, nint l);
    [DllImport(User)] public static extern void PostQuitMessage(int code);
    [DllImport(User, CharSet = CharSet.Unicode)] public static extern nint FindWindowW(string cls, string? title);
    [DllImport(User)] public static extern bool ShowWindow(nint h, int cmd);
    [DllImport(User)] public static extern short GetKeyState(int key);
    [DllImport(User)] public static extern bool SetWindowPos(nint h, nint after, int x, int y, int w, int hh, uint flags);
    [DllImport(User)] public static extern int SetWindowRgn(nint h, nint rgn, bool redraw);
    [DllImport(User)] public static extern bool SetForegroundWindow(nint h);
    [DllImport(User)] public static extern nint SetCapture(nint h);
    [DllImport(User)] public static extern bool ReleaseCapture();
    [DllImport(User)] public static extern nint LoadCursorW(nint inst, nint id);
    [DllImport(User)] public static extern bool TrackMouseEvent(ref TrackMouse t);
    [DllImport(User)] public static extern nint SetTimer(nint h, nint id, int ms, nint proc);
    [DllImport(User)] public static extern bool KillTimer(nint h, nint id);
    [DllImport(User)] public static extern bool GetCursorPos(out Point p);
    [DllImport(User)] public static extern bool SystemParametersInfoW(uint action, uint p, out int value, uint ini);

    [DllImport(User)] public static extern bool EnumDisplayMonitors(nint dc, nint clip, EnumMonitorsProc p, nint l);
    [DllImport(User)] public static extern bool GetMonitorInfoW(nint m, ref MonitorInfo i);
    [DllImport("shcore.dll")] public static extern int GetDpiForMonitor(nint m, int type, out uint x, out uint y);

    [DllImport(User)] public static extern bool EnumWindows(EnumWindowsProc p, nint l);
    [DllImport(User)] public static extern bool IsWindowVisible(nint h);
    [DllImport(User)] public static extern bool IsIconic(nint h);
    [DllImport(User)] public static extern bool IsZoomed(nint h);
    [DllImport(User)] public static extern bool GetWindowRect(nint h, out Rect r);
    [DllImport(User)] public static extern nint GetWindowLongPtrW(nint h, int i);
    [DllImport(User, CharSet = CharSet.Unicode)] public static extern int GetClassNameW(nint h, [Out] char[] s, int n);
    [DllImport(User)] public static extern nint SetWinEventHook(uint min, uint max, nint mod, WinEventProc p, uint pid, uint tid, uint flags);

    [DllImport(User)] public static extern bool UnhookWinEvent(nint hook);
    [DllImport(User)] public static extern nint GetAncestor(nint h, uint flags);
    [DllImport(User)] public static extern nint GetDesktopWindow();

    [DllImport(Gdi)] public static extern nint CreateRoundRectRgn(int l, int t, int r, int b, int w, int h);
    [DllImport(Gdi)] public static extern nint CreateRectRgn(int l, int t, int r, int b);
    [DllImport(Gdi)] public static extern int CombineRgn(nint dst, nint a, nint b, int mode);
    [DllImport(Gdi)] public static extern bool DeleteObject(nint o);

    [DllImport("dwmapi.dll")] public static extern int DwmSetWindowAttribute(nint h, int attr, ref int v, int size);
    [DllImport("dwmapi.dll")] public static extern int DwmGetWindowAttribute(nint h, int attr, out int v, int size);
    [DllImport("dwmapi.dll", EntryPoint = "DwmGetWindowAttribute")] public static extern int DwmFrame(nint h, int attr, out Rect r, int size);
    [DllImport("kernel32.dll")] public static extern nint GetModuleHandleW(nint name);

    [DllImport(User)] public static extern nint GetForegroundWindow();
    [DllImport(User)] public static extern nint GetWindow(nint h, int cmd);
    [DllImport(User)] public static extern bool ShowWindowAsync(nint h, int cmd);
    [DllImport(User)] public static extern void keybd_event(byte key, byte scan, uint flags, nuint extra);
    [DllImport(User, CharSet = CharSet.Unicode)] static extern int GetWindowTextW(nint h, [Out] char[] s, int n);
    [DllImport("dwmapi.dll")] public static extern int DwmFlush();

    [DllImport(User)] static extern bool GetWindowPlacement(nint h, ref Placement p);

    /// <summary>Размер окна, каким оно станет, если его развернуть из свёрнутого.</summary>
    public static Rect RestoredBounds(nint hwnd)
    {
        if (!IsIconic(hwnd) && GetWindowRect(hwnd, out var r)) return r;
        var p = new Placement { Size = Marshal.SizeOf<Placement>() };
        return GetWindowPlacement(hwnd, ref p) ? p.Normal : new() { Right = 800, Bottom = 600 };
    }

    /// <summary>Попросить сообщение 0x2A3, когда мышь уйдёт из окна.</summary>
    public static bool TrackLeave(nint hwnd)
    {
        var t = new TrackMouse { Size = Marshal.SizeOf<TrackMouse>(), Flags = 2, Hwnd = hwnd };
        return TrackMouseEvent(ref t);
    }

    public static string TitleOf(nint hwnd)
    {
        var buf = new char[256];
        return new string(buf, 0, GetWindowTextW(hwnd, buf, buf.Length));
    }

    public static string ClassOf(nint hwnd)
    {
        var buf = new char[128];
        return new string(buf, 0, GetClassNameW(hwnd, buf, buf.Length));
    }
}
