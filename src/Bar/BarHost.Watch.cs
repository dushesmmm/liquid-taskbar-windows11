using WindowsBar.Native;

namespace WindowsBar.Bar;

/// <summary>Чтобы бар не пропадал зря: прячемся не сразу, раз в секунду проверяем, что стоим на месте.</summary>
sealed partial class BarHost
{
    const int CoveredMs = 250;
    const nint CoverTimer = 10;
    readonly Dictionary<nint, long> covered = []; // монитор - с какого времени закрыт целиком

    // Окно бывает во весь экран на миг: пока разворачивается, меняет вид или снимает экран. Игра и видео остаются.
    bool Lasts(BarWindow bar)
    {
        if (bar.Hidden) return true;
        var (at, now) = (bar.Screen.Handle, Environment.TickCount64);
        if (!covered.TryGetValue(at, out var since)) covered[at] = since = now;
        if (now - since < CoveredMs) { Win32.SetTimer(Hwnd, CoverTimer, CoveredMs + 20, 0); return false; }
        if (Fullscreen.Why.TryGetValue(at, out var why)) Log.Note("Бар спрятан, полный экран: " + why);
        return true;
    }

    // Экран мог пропасть, когда бар пересобирался, а сборка - сорваться посередине. Тогда баров меньше, чем экранов.
    bool Whole()
    {
        if (bars.Count > 0 && bars.Count == Screen.ForBar().Count) return true;
        Log.Note($"Баров {bars.Count}, экранов {Screen.ForBar().Count}: собираем заново");
        if (Screen.ForBar().Count > 0) Rebuild();
        return bars.Count > 0;
    }
}
