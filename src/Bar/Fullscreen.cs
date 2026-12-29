using WindowsBar.Native;

namespace WindowsBar.Bar;

/// <summary>Ищет игру или видео на весь экран, для каждого монитора отдельно.</summary>
static class Fullscreen
{
    static readonly HashSet<string> Ignored =
        [Window.ClassName, "Progman", "WorkerW", "Shell_TrayWnd", "Shell_SecondaryTrayWnd",
            "Windows.UI.Core.CoreWindow"]; // слои самой Windows во весь экран: ввод, эмодзи, поиск. У обычных программ это окно внутри рамки

    /// <summary>Из-за кого бар прячется: монитор - программа и класс окна. Для журнала.</summary>
    public static readonly Dictionary<nint, string> Why = [];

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
            const nint overlay = 0x80000 | 0x08000000 | 0x80; // LAYERED, NOACTIVATE, TOOLWINDOW: оверлей NVIDIA лежит на весь экран всегда
            if ((ex & overlay) == overlay) return true;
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
                var covers = w == b.Width && t == b.Height;
                if (covers && ProgramOf(h) is ("SnippingTool" or "ScreenClippingHost")) return true; // «Ножницы»: лежат на весь экран, пока выбирают кусок, а бар должен попасть на снимок
                decided.Add(s.Handle);
                var caption = (Win32.GetWindowLongPtrW(h, -16) & 0xC00000) == 0xC00000;
                if (!covers || caption && Win32.IsZoomed(h)) continue;
                busy.Add(s.Handle);
                Why[s.Handle] = $"{Win32.ClassOf(h)}, стиль {Win32.GetWindowLongPtrW(h, -16):x}/{ex:x}, развёрнуто={Win32.IsZoomed(h)}, {ProgramOf(h)}";
            }
            return decided.Count < screens.Count;
        }, 0);
        return busy;
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(nint h, out uint pid);

    static string ProgramOf(nint h)
    {
        try
        {
            GetWindowThreadProcessId(h, out var pid);
            using var p = System.Diagnostics.Process.GetProcessById((int)pid);
            return p.ProcessName;
        }
        catch (Exception e) when (e is ArgumentException or InvalidOperationException) { return "?"; }
    }
}
