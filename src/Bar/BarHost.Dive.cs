using WindowsBar.Native;

namespace WindowsBar.Bar;

sealed partial class BarHost
{
    /// <summary>Бар на том мониторе, где стоит окно. null - там его нет или он спрятан.</summary>
    public static BarWindow? BarAt(Rect r)
    {
        int x = (r.Left + r.Right) / 2, y = (r.Top + r.Bottom) / 2;
        return current?.bars.Find(b => !b.Hidden && b.Screen.Bounds is var s && x >= s.Left && x < s.Right && y >= s.Top && y < s.Bottom);
    }

    const nint FrontTimer = 9;

    void FrontChanged()
    {
        Win32.KillTimer(Hwnd, FrontTimer);
        Dive.Front(Win32.GetForegroundWindow());
    }

    public static void DiveChanged() => current!.PrepareDive();

    void PrepareDive() => Dive.Prepare(services.Apps.Entries.SelectMany(e => e.Windows));
}
