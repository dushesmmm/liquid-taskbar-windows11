using System.Runtime.InteropServices;
using WindowsBar.Bar;
using WindowsBar.Graphics;
using WindowsBar.Native;
using WindowsBar.Sys;

namespace WindowsBar.Wallpaper;

// Запуск обоев и место, куда их кладём.
sealed partial class Wall
{
    [DllImport("user32.dll")] static extern nint SendMessageTimeoutW(nint h, uint m, nint w, nint l, uint flags, uint ms, out nint result);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern nint FindWindowExW(nint parent, nint after, string cls, string? title);

    /// <summary>Работает, пока не попросят выйти. Перезапустился проводник, сменилось разрешение, сбросилась видеокарта - встаёт заново.</summary>
    public static int Run()
    {
        using var single = new Mutex(true, WallLink.Single, out var first);
        if (!first) return 1;
        Settings.Load();
        Motion.Refresh();
        Gfx.WarmFonts();
        Gfx.Init(false);
        // Таймер потока, а не окна: проводник, падая, уносит окно молча, и будить цикл больше некому.
        Win32.SetTimer(0, 0, SlowMs, 0);
        for (var tries = 0; !leaving && tries < 60;)
        {
            var desktop = Behind();
            if (desktop == 0 || Places() is not { Count: > 0 } places) { tries++; Thread.Sleep(1000); continue; }
            var started = Environment.TickCount64;
            using (var wall = new Wall(desktop, places))
            {
                Gfx.Commit();
                while (Win32.GetMessageW(out var m, 0, 0, 0) > 0 && wall.Alive)
                {
                    Win32.TranslateMessage(ref m);
                    Win32.DispatchMessageW(ref m);
                    Gfx.Commit();
                }
            }
            // Падает сразу после старта - не долбим рабочий стол без конца.
            tries = !asked && Environment.TickCount64 - started < 10_000 ? tries + 10 : 0;
            asked = false;
            if (!leaving) Thread.Sleep(500);
        }
        return 0;
    }

    /// <summary>Мониторы под обои, слева направо.</summary>
    static List<Rect> Places() => (Demo.Screens ?? Screen.All().Select(s => s.Bounds))
        .Where(b => Settings.Current.WallScreens != WallScreens.Main || b is { Left: 0, Top: 0 }).ToList();

    /// <summary>Слой между картинкой рабочего стола и значками. Проводник создаёт его по просьбе, это сообщение шлют все программы с живыми обоями.</summary>
    static nint Behind()
    {
        if (Demo.On && Demo.Wall != 0) return Demo.Wall;
        var desktop = Win32.FindWindowW("Progman", null);
        if (desktop == 0) return 0;
        if (FindWindowExW(desktop, 0, "WorkerW", null) is var ready and not 0) return ready;
        SendMessageTimeoutW(desktop, 0x052C, 0xD, 1, 0, 1000, out _);
        return FindWindowExW(desktop, 0, "WorkerW", null);
    }
}
