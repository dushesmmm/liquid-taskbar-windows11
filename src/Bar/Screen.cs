using System.Runtime.InteropServices;
using WindowsBar.Native;

namespace WindowsBar.Bar;

sealed record Screen(nint Handle, Rect Bounds, Rect Work, float Scale)
{
    /// <summary>Низ, от которого стоит бар: край экрана, если родной панели тут нет.</summary>
    public int Floor => Taskbar.Replaced && (UseAll || Bounds is { Left: 0, Top: 0 }) ? Bounds.Bottom : Work.Bottom;

    /// <summary>Верх бара, если он внизу, иначе низ экрана: отсюда открывают то, что стоит посередине снизу.</summary>
    public float Lower => Floor - (Edge.Upright ? 0 : (Settings.Current.BarHeight + Settings.Current.BarGap) * Scale);

    /// <summary>false - бар только на главном мониторе.</summary>
    public static bool UseAll => Override ?? Settings.Current.AllScreens;
    /// <summary>Из командной строки, в настройки не попадает.</summary>
    public static bool? Override { get; set; }

    /// <summary>Монитор с активным окном: там открываем переключатель, «Пуск» и буфер. При съёмке видео - всегда главный.</summary>
    public static nint FrontMonitor => Win32.MonitorFromWindow(Sys.Demo.On ? 0 : Win32.GetForegroundWindow(), 1 /* PRIMARY */);

    public static List<Screen> ForBar() => Find(UseAll);

    /// <summary>Все мониторы слева направо.</summary>
    public static List<Screen> All() => Find(true).OrderBy(s => s.Bounds.Left).ThenBy(s => s.Bounds.Top).ToList();

    static List<Screen> Find(bool all)
    {
        var list = new List<Screen>();
        Win32.EnumDisplayMonitors(0, 0, (m, _, _, _) =>
        {
            var i = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
            if (!Win32.GetMonitorInfoW(m, ref i)) return true;
            if (!all && (i.Flags & 1 /* PRIMARY */) == 0) return true;
            var scale = Win32.GetDpiForMonitor(m, 0, out var dpi, out _) == 0 ? dpi / 96f : 1;
            list.Add(new(m, i.Monitor, i.Work, scale));
            return true;
        }, 0);
        return list;
    }
}
