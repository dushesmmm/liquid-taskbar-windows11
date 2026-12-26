using WindowsBar.Graphics;
using WindowsBar.Native;

namespace WindowsBar.Bar;

/// <summary>Окна сворачиваются в стекло бара и всплывают обратно. Системную анимацию у них на это время выключаем.</summary>
static class Dive
{
    const int NoTransitions = 3; // DWMWA_TRANSITIONS_FORCEDISABLED, работает и для чужих окон
    static readonly HashSet<nint> known = [];
    static readonly Dictionary<nint, (Rect Whole, Rect Seen)> places = [];
    static DiveShow? now;
    static DiveShow? spare; // лежит под окном, на котором нажали мышь
    static long pressed;

    public static bool Running => now != null;
    static bool On => Settings.Current.DiveWindows && Motion.Enabled && Gfx.Device != 0;

    /// <summary>Привести окна к настройке. Зовётся на каждую смену списка окон.</summary>
    public static void Prepare(IEnumerable<nint> windows)
    {
        if (!On) { Release(); return; }
        var all = windows.ToHashSet();
        foreach (var gone in known.Where(h => !all.Contains(h)).ToList()) { known.Remove(gone); places.Remove(gone); }
        foreach (var h in all)
        {
            if (Mute(h, 1) && known.Add(h) && !Win32.IsIconic(h) && Win32.GetWindowRect(h, out var r)) Remember(h, r);
        }
    }

    public static void Release()
    {
        Stop();
        DropSpare();
        foreach (var h in known) Mute(h, 0);
        known.Clear();
        places.Clear();
    }

    static bool Mute(nint h, int on) => Win32.DwmSetWindowAttribute(h, NoTransitions, ref on, 4) >= 0;

    /// <summary>Запомнить место: у свёрнутого окна его уже не спросить.</summary>
    public static void Moved(nint h, Rect r)
    {
        if (spare?.Target == h && r.Left > -30000) DropSpare(); // окно потащили
        if (r.Left > -30000 && known.Contains(h) && !Win32.IsIconic(h)) Remember(h, r);
    }

    // У обычных окон по бокам и снизу невидимая рамка, за неё тянут край. На картинке она прозрачная.
    static void Remember(nint h, Rect r) => places[h] = (r, FrameOf(h, 9 /* EXTENDED_FRAME_BOUNDS */, out var seen, 16) >= 0 && seen.Width > 0 ? seen : r);

    [System.Runtime.InteropServices.DllImport("dwmapi.dll", EntryPoint = "DwmGetWindowAttribute")]
    static extern int FrameOf(nint h, int what, out Rect r, int size);

    /// <summary>Свернуть самим. false - сворачивать обычно.</summary>
    public static bool Down(nint h, Action minimize)
    {
        if (now?.Target == h && !now.Down && now.Turn(true)) return true;
        if (!Win32.GetWindowRect(h, out var r)) return false;
        Remember(h, r);
        if (!Begin(h, true)) return false;
        // Сначала наша картинка на экране, потом прячем настоящее окно.
        Gfx.Commit();
        Win32.DwmFlush();
        minimize();
        return true;
    }

    /// <summary>На окне нажали мышь. Если это заголовок, дальше может быть кнопка «Свернуть»: окно Windows уберёт сразу, поэтому картинку кладём под него заранее, иначе на кадр будет пусто.</summary>
    public static void Pressed(nint h)
    {
        DropSpare();
        if (!On || now != null || !known.Contains(h) || Win32.IsIconic(h) || !Win32.GetWindowRect(h, out var r)) return;
        Win32.GetCursorPos(out var m);
        if (m.Y < r.Top || m.Y > r.Top + Caption || m.X < r.Left || m.X > r.Right) return;
        Remember(h, r);
        if (BarHost.BarAt(r) is not { } bar) return;
        pressed = Environment.TickCount64;
        spare = DiveShow.Start(h, r, places[h].Seen, bar, true, wait: true);
        if (spare != null) Gfx.Commit();
    }

    const int Caption = 60; // выше заголовка не бывает и на крупном масштабе

    /// <summary>Нажали, но не свернули - картинка не нужна. Зовётся раз в секунду.</summary>
    public static void Expire()
    {
        if (spare != null && Environment.TickCount64 - pressed > 1500) DropSpare();
    }

    static void DropSpare()
    {
        spare?.Dispose();
        spare = null;
    }

    /// <summary>Окно свернулось само: своей кнопкой или клавишами.</summary>
    public static void Minimized(nint h)
    {
        if (now?.Target == h && now.Down) return; // сворачиваем мы сами
        if (spare?.Target == h)
        {
            Stop();
            (now, spare) = (spare, null);
            now!.Go();
            Gfx.Commit();
        }
        else if (Begin(h, true)) Gfx.Commit();
    }

    /// <summary>Поднять. Настоящее окно покажется, когда картинка долетит.</summary>
    public static bool Up(nint h)
    {
        if (now?.Target == h && now.Turn(false)) return true;
        return Begin(h, false);
    }

    static bool Begin(nint h, bool down)
    {
        if (!On || !known.Contains(h) || !places.TryGetValue(h, out var at)) return false;
        Stop();
        if (BarHost.BarAt(at.Whole) is not { } bar) return false;
        now = DiveShow.Start(h, at.Whole, at.Seen, bar, down);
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
