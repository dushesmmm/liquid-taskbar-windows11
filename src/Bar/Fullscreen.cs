using WindowsBar.Native;

namespace WindowsBar.Bar;

/// <summary>Ищет игру или видео на весь экран, для каждого монитора отдельно.</summary>
static class Fullscreen
{
    static readonly HashSet<string> Ignored =
        [Window.ClassName, "Progman", "WorkerW", "Shell_TrayWnd", "Shell_SecondaryTrayWnd"];

    public static HashSet<nint> Find(IReadOnlyList<Screen> screens)
    {
        var busy = new HashSet<nint>();
        var decided = new HashSet<nint>();
        // Окна идут сверху вниз: на каждом мониторе решает первое крупное.
        Win32.EnumWindows((h, _) =>
        {
            if (!Win32.IsWindowVisible(h) || Win32.IsIconic(h)) return true;
            var ex = Win32.GetWindowLongPtrW(h, -20);
            if ((ex & 0x20) != 0) return true; // прозрачные для мыши оверлеи (NVIDIA, Discord)
            if (!Win32.GetWindowRect(h, out var r)) return true;
            foreach (var s in screens)
            {
                if (decided.Contains(s.Handle)) continue;
                var b = s.Bounds;
                long w = Math.Min(r.Right, b.Right) - Math.Max(r.Left, b.Left);
                long t = Math.Min(r.Bottom, b.Bottom) - Math.Max(r.Top, b.Top);
                if (w <= 0 || t <= 0 || w * t < (long)b.Width * b.Height / 2) continue;
                if (Win32.DwmGetWindowAttribute(h, 14 /* CLOAKED */, out var cloaked, 4) == 0 && cloaked != 0) return true;
                if (Ignored.Contains(Win32.ClassOf(h))) return true;
                decided.Add(s.Handle);
                var covers = w == b.Width && t == b.Height;
                var caption = (Win32.GetWindowLongPtrW(h, -16) & 0xC00000) == 0xC00000;
                if (covers && !(caption && Win32.IsZoomed(h))) busy.Add(s.Handle);
            }
            return decided.Count < screens.Count;
        }, 0);
        return busy;
    }
}
