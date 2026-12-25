using System.Runtime.InteropServices;

namespace WindowsBar.Native;

/// <summary>Приёмник значков трея. Shell_NotifyIcon шлёт WM_COPYDATA верхнему окну класса Shell_TrayWnd. Держим своё невидимое окно
/// этого класса, запоминаем присланное и передаём настоящей панели, поэтому у неё трей тоже цел.</summary>
static class TrayWindow
{
    /// <summary>По этому названию наше окно отличают от настоящей панели.</summary>
    public const string Title = "Бар: трей";
    const uint CopyData = 0x4A;
    const int CheckMs = 500;

    [StructLayout(LayoutKind.Sequential)] struct Copy { public nint Kind; public int Size; public nint Data; }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern nint FindWindowExW(nint parent, nint after, string cls, string? title);
    [DllImport("user32.dll")] static extern nint SendMessageTimeoutW(nint h, uint msg, nint w, nint l, uint flags, uint ms, out nint result);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern uint RegisterWindowMessageW(string name);
    [DllImport("user32.dll")] static extern bool SendNotifyMessageW(nint h, uint msg, nint w, nint l);
    [DllImport("user32.dll")] static extern bool DestroyWindow(nint h);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(nint h, out int pid);

    delegate nint WindowProc(nint h, uint m, nint w, nint l);
    static readonly WindowProc Proc = OnMessage; // держим, иначе сборщик мусора уберёт
    static nint window;
    static volatile bool aside;
    static Thread? thread;

    /// <summary>Свой поток: чужая программа ждёт ответа и не должна зависеть от того, чем занят бар.</summary>
    public static void Start(Action changed)
    {
        TrayIcons.Changed = changed;
        thread = new Thread(Listen) { IsBackground = true, Name = "Трей" };
        thread.Start();
    }

    public static void Stop()
    {
        if (window != 0) Win32.PostMessageW(window, 0x10 /* WM_CLOSE */, 0, 0);
        thread?.Join(1000);
        thread = null;
    }

    static void Listen()
    {
        try
        {
            var c = new WndClass
            {
                Size = Marshal.SizeOf<WndClass>(), Instance = Win32.GetModuleHandleW(0), ClassName = "Shell_TrayWnd",
                WndProc = Marshal.GetFunctionPointerForDelegate(Proc),
            };
            if (Win32.RegisterClassExW(ref c) == 0) throw new System.ComponentModel.Win32Exception();
            window = Win32.CreateWindowExW(0x08000088 /* TOPMOST, TOOLWINDOW, NOACTIVATE */, "Shell_TrayWnd", Title, 0x80000000, 0, 0, 0, 0, 0, 0, c.Instance, 0);
            if (window == 0) throw new System.ComponentModel.Win32Exception();
            Raise();
            Win32.SetTimer(window, 1, CheckMs, 0);
            AskAll();
            while (Win32.GetMessageW(out var m, 0, 0, 0) > 0) Win32.DispatchMessageW(ref m);
        }
        catch (Exception e) { Log.Error(e); }
        window = 0;
    }

    static nint Real()
    {
        for (var h = FindWindowExW(0, 0, "Shell_TrayWnd", null); h != 0; h = FindWindowExW(0, h, "Shell_TrayWnd", null))
            if (h != window && Win32.TitleOf(h) != Title) return h;
        return 0;
    }

    // Программы находят первое окно этого класса, поэтому стоим выше настоящего. Место и размер берём его: по ним программы ищут край экрана.
    static void Raise()
    {
        if (aside || Win32.FindWindowW("Shell_TrayWnd", null) == window) return;
        if (Real() is not 0 and var real && Win32.GetWindowRect(real, out var r)) Win32.SetWindowPos(window, -1, r.Left, r.Top, r.Width, r.Height, 0x0010);
        else Win32.SetWindowPos(window, -1, 0, 0, 0, 0, 0x0013);
    }

    /// <summary>Сделать дело, пока первой стоит настоящая панель. Свой же вызов SHAppBarMessage, попав в своё окно, несёт адрес
    /// в памяти бара вместо общей памяти: проводник его прочесть не может и молча ничего не делает.</summary>
    public static void Aside(Action work)
    {
        if (window == 0) { work(); return; }
        aside = true;
        Win32.SetWindowPos(window, 1 /* в самый низ */, 0, 0, 0, 0, 0x0013);
        try { work(); }
        finally
        {
            aside = false;
            Raise();
        }
    }

    // Попросить всех прислать значки заново. TranslucentTB пропускаем: он по этому сообщению заново ищет панель и мог бы взяться за наше окно.
    static void AskAll()
    {
        var created = RegisterWindowMessageW("TaskbarCreated");
        var skip = System.Diagnostics.Process.GetProcesses().Where(p => p.ProcessName is "explorer" or "TranslucentTB" or "WindowsBar")
            .Select(p => p.Id).ToHashSet();
        Win32.EnumWindows((h, _) =>
        {
            GetWindowThreadProcessId(h, out var pid);
            if (!skip.Contains(pid)) SendNotifyMessageW(h, created, 0, 0);
            return true;
        }, 0);
    }

    static nint Forward(uint m, nint w, nint l)
    {
        if (Real() is not (not 0 and var real)) return 0;
        SendMessageTimeoutW(real, m, w, l, 2 /* ABORTIFHUNG */, 2000, out var result);
        return result;
    }

    static nint OnMessage(nint h, uint m, nint w, nint l)
    {
        try
        {
            switch (m)
            {
                case CopyData:
                    var copy = Marshal.PtrToStructure<Copy>(l);
                    var answer = copy.Kind == 3 ? TrayIcons.Where(copy.Data, copy.Size) : 0;
                    if (answer != 0) return answer;
                    var ours = copy.Kind == 1 && TrayIcons.Take(copy.Data, copy.Size);
                    var theirs = Forward(m, w, l);
                    return ours ? 1 : theirs;
                case 0x113:
                    Raise();
                    TrayIcons.DropDead();
                    return 0;
                case 0x10: DestroyWindow(h); return 0;
                case 0x02: Win32.PostQuitMessage(0); return 0;
                // Кто-то командует панелью: «свернуть всё» и подобное.
                case 0x111 or (>= 0x400 and < 0xC000): return Forward(m, w, l);
            }
        }
        catch (Exception e) { Log.Error(e); }
        return Win32.DefWindowProcW(h, m, w, l);
    }
}
