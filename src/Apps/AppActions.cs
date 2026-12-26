using WindowsBar.Native;

namespace WindowsBar.Apps;

static class AppActions
{
    /// <summary>Открыть, вернуть или свернуть. Выбор из нескольких окон показывает BarMenu.</summary>
    public static void Click(AppEntry e)
    {
        if (e.Windows.Count == 0) { Launch(e); return; }
        var active = Win32.GetForegroundWindow();
        if (!e.Windows.Contains(active)) Activate(e.Windows[0]);
        else if (!Bar.Dive.Down(active, Minimize)) Minimize();

        void Minimize() => Command(active, 6 /* MINIMIZE */, 0xF020 /* SC_MINIMIZE */);
    }

    public static void Launch(AppEntry e) => Shell.Open(e.Pin.Launch);
    public static void LaunchAsAdmin(AppEntry e) => Shell.Open(e.Pin.Launch, admin: true);

    public static void Close(AppEntry e)
    {
        foreach (var h in e.Windows) Close(h);
    }

    public static void Close(nint h) => Win32.PostMessageW(h, 0x112 /* SYSCOMMAND */, 0xF060 /* SC_CLOSE */, 0);

    public static void Activate(nint h)
    {
        if (!Win32.IsIconic(h) || !Bar.Dive.Up(h)) Show(h);
    }

    /// <summary>Вернуть и вывести вперёд сразу, без полёта.</summary>
    public static void Show(nint h)
    {
        if (Win32.IsIconic(h)) Command(h, 9 /* RESTORE */, 0xF120 /* SC_RESTORE */);
        if (Win32.SetForegroundWindow(h)) return;
        // Windows не дала сменить переднее окно. Пустое нажатие возвращает это право.
        Win32.keybd_event(0, 0, 0, 0);
        Win32.SetForegroundWindow(h);
    }

    // Окну от администратора (диспетчер задач) ShowWindowAsync запрещена, а команду системного меню оно принимает.
    static void Command(nint h, int show, nint system)
    {
        if (!Win32.ShowWindowAsync(h, show)) Win32.PostMessageW(h, 0x112 /* SYSCOMMAND */, system, 0);
    }
}
