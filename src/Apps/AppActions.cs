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
        else Win32.ShowWindowAsync(active, 6 /* MINIMIZE */);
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
        if (Win32.IsIconic(h)) Win32.ShowWindowAsync(h, 9 /* RESTORE */);
        Win32.SetForegroundWindow(h);
    }
}
