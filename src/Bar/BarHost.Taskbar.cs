using WindowsBar.Native;

namespace WindowsBar.Bar;

/// <summary>Бар вместо родной панели: прячем её, пока жив сторож.</summary>
sealed partial class BarHost
{
    const nint GuardTimer = 7, ReserveTimer = 8;
    const int ReserveMs = 350; // пока тянут ползунок, чужие окна не дёргаем
    const int GuardMs = 15_000;
    long unguarded; // с какого времени ждём сторожа, 0 - он на месте

    /// <summary>В меню включили или выключили родную панель.</summary>
    public static void TaskbarChanged()
    {
        Taskbar.Replaced = !Settings.Current.NativeTaskbar;
        current!.unguarded = 0;
        current.SyncTaskbar();
        RequestRebuild(); // бар переезжает на её место или обратно
    }

    /// <summary>Бар переставили к другому краю экрана: собрать его заново там.</summary>
    public static void EdgeChanged()
    {
        Settings.Current.Save();
        SpaceChanged();
        RequestRebuild();
        Wallpaper.WallLink.Sync(); // слова песни обходят бар
    }

    /// <summary>Держать место под баром или лежать поверх окон.</summary>
    public static void SpaceChanged()
    {
        current!.SyncTaskbar();
        current.SyncReserve();
    }

    void SyncTaskbar()
    {
        if (!Taskbar.Replaced)
        {
            if (Taskbar.Hidden) Taskbar.Restore();
            return;
        }
        if (Guard.Alive)
        {
            if (unguarded != 0) Win32.KillTimer(Hwnd, GuardTimer);
            unguarded = 0;
            Taskbar.Hide(bars.Select(b => b.Screen.Handle));
            if (Settings.Current.OverWindows || Edge.Upright) TaskbarSpace.Give(); else TaskbarSpace.TakeBack();
            return;
        }
        if (Taskbar.Hidden) Taskbar.Restore();
        Guard.Start();
        if (unguarded == 0)
        {
            unguarded = Environment.TickCount64;
            Win32.SetTimer(Hwnd, GuardTimer, 50, 0); // встаёт за доли секунды, ждать общего таймера долго
        }
        if (Environment.TickCount64 - unguarded < GuardMs) return;
        Win32.KillTimer(Hwnd, GuardTimer);
        // Сторож не встаёт. Без него не прячем, бар уходит на своё место над панелью.
        Log.Error(new InvalidOperationException("Сторож не запустился, родная панель остаётся"));
        Taskbar.Replaced = false;
        RequestRebuild();
    }

    // Место под бар: сам бар и поровну с двух сторон. Внизу до 48 хватает того, что держит спрятанная панель, сбоку её место отдаём окнам.
    void SyncReserve()
    {
        Win32.KillTimer(Hwnd, ReserveTimer);
        var s = Settings.Current;
        if (Taskbar.Replaced && !s.OverWindows) Reserve.Sync(bars.Select(b => (b.Screen.Handle, b.Screen.Bounds, (int)MathF.Round((s.BarHeight + 2 * s.BarGap) * b.Screen.Scale))), Edge.Now);
        else Reserve.Clear();
    }

    /// <summary>Под этой точкой экрана кнопка бара.</summary>
    public static bool IsOverItem(int x, int y) => current!.bars.Exists(b => b.IsOverItem(x, y));
}
