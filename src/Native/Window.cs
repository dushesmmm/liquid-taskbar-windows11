using System.Runtime.InteropServices;

namespace WindowsBar.Native;

/// <summary>Окно без рамки поверх остальных: не берёт фокус и не видно в Alt+Tab.</summary>
abstract class Window : IDisposable
{
    public const string ClassName = "WindowsBar.Window";
    protected const uint Popup = 0x80000000, Child = 0x40000000;
    protected const uint ExTopmost = 0x8, ExTransparent = 0x20, ExToolWindow = 0x80,
        ExLayered = 0x80000, ExNoRedirect = 0x200000, ExNoActivate = 0x08000000;

    static readonly Dictionary<nint, Window> All = [];
    static readonly WndProc Proc = Dispatch; // держим ссылку, иначе GC соберёт делегат
    static bool registered;
    const nint LeaveTimer = 99;
    Action? gone;

    public nint Hwnd { get; }

    /// <param name="parent">Не 0 - окно лежит внутри чужого, например рабочего стола.</param>
    protected Window(uint exStyle, string title, nint parent = 0)
    {
        var inst = Win32.GetModuleHandleW(0);
        if (!registered)
        {
            var c = new WndClass
            {
                Size = Marshal.SizeOf<WndClass>(), Instance = inst, ClassName = ClassName,
                WndProc = Marshal.GetFunctionPointerForDelegate(Proc),
                Cursor = Win32.LoadCursorW(0, 32512),
            };
            if (Win32.RegisterClassExW(ref c) == 0) throw new System.ComponentModel.Win32Exception();
            registered = true;
        }
        Hwnd = Win32.CreateWindowExW(exStyle, ClassName, title, parent == 0 ? Popup : Child, 0, 0, 0, 0, parent, 0, inst, 0);
        if (Hwnd == 0) throw new System.ComponentModel.Win32Exception();
        All[Hwnd] = this;
        var one = 1;
        Win32.DwmSetWindowAttribute(Hwnd, 12 /* EXCLUDED_FROM_PEEK */, ref one, 4);
    }

    static nint Dispatch(nint h, uint m, nint w, nint l)
    {
        try
        {
            if (All.TryGetValue(h, out var win))
            {
                if (win.gone is { } gone)
                {
                    if (m == 0x113 && w == LeaveTimer) gone();
                    return m == 0x84 ? -1 : m is 0x113 or 0x200 or (>= 0x201 and <= 0x20E) ? 0 : Win32.DefWindowProcW(h, m, w, l);
                }
                if (win.OnMessage(m, w, l) is { } r) return r;
            }
        }
        catch (Exception e) { Log.Error(e); }
        return Win32.DefWindowProcW(h, m, w, l);
    }

    /// <summary>null - отдать сообщение системе.</summary>
    protected virtual nint? OnMessage(uint msg, nint w, nint l) => null;

    /// <summary>Окно доигрывает уход: сообщений больше не получает, через ms вызовет done.</summary>
    protected void LeaveAfter(int ms, Action done)
    {
        gone = done;
        Win32.SetTimer(Hwnd, LeaveTimer, ms, 0);
    }

    public void Place(Rect r) =>
        Win32.SetWindowPos(Hwnd, -1, r.Left, r.Top, r.Width, r.Height, 0x0010 /* NOACTIVATE */);

    public void Show() => Win32.ShowWindow(Hwnd, 8 /* SW_SHOWNA */);
    public void Hide() => Win32.ShowWindow(Hwnd, 0);

    public virtual void Dispose()
    {
        All.Remove(Hwnd);
        Win32.DestroyWindow(Hwnd);
    }
}
