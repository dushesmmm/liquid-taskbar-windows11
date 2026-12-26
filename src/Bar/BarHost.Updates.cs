using WindowsBar.Native;
using WindowsBar.Sys;

namespace WindowsBar.Bar;

/// <summary>Обновления: раз в день спросить и показать ответ в настройках.</summary>
sealed partial class BarHost
{
    const uint UpdateMessage = 0x800D;

    void ListenUpdates()
    {
        var hwnd = Hwnd;
        Updates.Changed = () => Win32.PostMessageW(hwnd, UpdateMessage, 0, 0);
    }

    public static void AskUpdates()
    {
        var s = Settings.Current;
        if (!s.CheckUpdates || Demo.On || DateTime.UtcNow - s.UpdatesAsked < TimeSpan.FromDays(1)) return;
        s.UpdatesAsked = DateTime.UtcNow;
        s.Save();
        Updates.Check();
    }
}
