using WindowsBar.Native;

namespace WindowsBar.Wallpaper;

/// <summary>Видно ли рабочий стол. Окна могут закрывать монитор и вместе: два по половине, четыре по углам.</summary>
static class Cover
{
    const int Bar = 90; // окна могут не доставать до низа, там бар
    const int Seam = 2; // между соседними окнами бывает щель в точку
    const int Subtract = 4, Empty = 1; // RGN_DIFF, NULLREGION

    public static bool Hides(Rect area)
    {
        var left = Win32.CreateRectRgn(area.Left, area.Top, area.Right, area.Bottom - Bar);
        var hidden = false;
        Win32.EnumWindows((h, _) =>
        {
            const nint seeThrough = 0x20 | 0x80000; // TRANSPARENT, LAYERED
            if (!Win32.IsWindowVisible(h) || Win32.IsIconic(h) || (Win32.GetWindowLongPtrW(h, -20) & seeThrough) != 0) return true;
            if (!Win32.GetWindowRect(h, out var r) || r.Right <= area.Left || r.Left >= area.Right || r.Bottom <= area.Top || r.Top >= area.Bottom) return true;
            if (Win32.ClassOf(h) is Window.ClassName or "Progman") return true;
            if (Win32.DwmGetWindowAttribute(h, 14 /* CLOAKED */, out var cloaked, 4) == 0 && cloaked != 0) return true;
            // Без невидимой рамки: она прозрачная, и под ней виден стол.
            if (Win32.DwmFrame(h, 9 /* EXTENDED_FRAME_BOUNDS */, out var seen, 16) == 0 && seen.Width > 0) r = seen;
            var one = Win32.CreateRectRgn(r.Left - Seam, r.Top - Seam, r.Right + Seam, r.Bottom + Seam);
            hidden = Win32.CombineRgn(left, left, one, Subtract) == Empty;
            Win32.DeleteObject(one);
            return !hidden;
        }, 0);
        Win32.DeleteObject(left);
        return hidden;
    }
}
