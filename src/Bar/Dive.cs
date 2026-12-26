using WindowsBar.Graphics;
using WindowsBar.Native;

namespace WindowsBar.Bar;

/// <summary>Окна сворачиваются в стекло бара и всплывают обратно. Системную анимацию у них на это время выключаем.</summary>
static class Dive
{
    const int NoTransitions = 3; // DWMWA_TRANSITIONS_FORCEDISABLED, работает и для чужих окон
    static readonly HashSet<nint> quiet = [];
    static readonly Dictionary<nint, Rect> places = [];
    static DiveShow? now;

    public static bool Running => now != null;
    static bool On => Settings.Current.DiveWindows && Motion.Enabled && Gfx.Device != 0;

    /// <summary>Привести окна к настройке. Зовётся на каждую смену списка окон.</summary>
    public static void Prepare(IEnumerable<nint> windows)
    {
        if (!On) { Release(); return; }
        var all = windows.ToHashSet();
        foreach (var gone in quiet.Where(h => !all.Contains(h)).ToList()) { quiet.Remove(gone); places.Remove(gone); }
        foreach (var h in all)
        {
            if (Mute(h, 1) && quiet.Add(h) && !Win32.IsIconic(h) && Win32.GetWindowRect(h, out var r)) places[h] = r;
        }
    }

    public static void Release()
    {
        Stop();
        foreach (var h in quiet) Mute(h, 0);
        quiet.Clear();
        places.Clear();
    }

    static bool Mute(nint h, int on) => Win32.DwmSetWindowAttribute(h, NoTransitions, ref on, 4) >= 0;

    /// <summary>Запомнить место: у свёрнутого окна его уже не спросить.</summary>
    public static void Moved(nint h, Rect r)
    {
        if (r.Left > -30000 && quiet.Contains(h) && !Win32.IsIconic(h)) places[h] = r;
    }

    /// <summary>Свернуть самим. false - сворачивать обычно.</summary>
    public static bool Down(nint h, Action minimize)
    {
        if (now?.Target == h && !now.Down && now.Turn(true)) return true;
        if (!Win32.GetWindowRect(h, out var r)) return false;
        places[h] = r;
        if (!Begin(h, true)) return false;
        // Сначала наша картинка на экране, потом прячем настоящее окно.
        Gfx.Commit();
        Win32.DwmFlush();
        minimize();
        return true;
    }

    /// <summary>Окно свернулось само: своей кнопкой или клавишами.</summary>
    public static void Minimized(nint h)
    {
        if (now?.Target == h && now.Down) return; // сворачиваем мы сами
        if (Begin(h, true)) Gfx.Commit();
    }

    /// <summary>Поднять. Настоящее окно покажется, когда картинка долетит.</summary>
    public static bool Up(nint h)
    {
        if (now?.Target == h && now.Turn(false)) return true;
        return Begin(h, false);
    }

    static bool Begin(nint h, bool down)
    {
        if (!On || !quiet.Contains(h) || !places.TryGetValue(h, out var r)) return false;
        Stop();
        if (BarHost.BarAt(r) is not { } bar) return false;
        now = DiveShow.Start(h, r, bar, down);
        return now != null;
    }

    public static void Step(float dt)
    {
        now?.Step(dt);
        if (now?.Over == true) Stop();
    }

    /// <summary>Оборвать полёт. Окно, которое поднимали, всё равно показываем.</summary>
    public static void Stop()
    {
        if (now is not { } old) return;
        now = null;
        if (!old.Down && Win32.IsIconic(old.Target)) Apps.AppActions.Show(old.Target);
        old.Dispose();
    }
}
