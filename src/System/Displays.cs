using System.Runtime.InteropServices;

namespace WindowsBar.Sys;

enum DisplayMode { Unknown = 0, First = 1, Same = 2, Wide = 4, Second = 8 }

/// <summary>Как работают мониторы: один, одинаковая картинка или общий стол.</summary>
static class Displays
{
    [DllImport("user32.dll")] static extern int SetDisplayConfig(int paths, nint p, int modes, nint m, uint flags);
    [DllImport("user32.dll")] static extern int GetDisplayConfigBufferSizes(uint flags, out int paths, out int modes);
    [DllImport("user32.dll")] static extern int GetSystemMetrics(int i);

    public static readonly (DisplayMode Mode, string Name)[] All =
        [(DisplayMode.First, "Только первый"), (DisplayMode.Same, "Одинаковая картинка"), (DisplayMode.Wide, "Общий рабочий стол"), (DisplayMode.Second, "Только второй")];

    public static DisplayMode Now
    {
        get
        {
            // База раскладок Windows врёт, считаем сами: рабочих столов несколько - общий, мониторов больше, чем столов, - копия.
            if (GetSystemMetrics(80 /* CMONITORS */) > 1) return DisplayMode.Wide;
            return GetDisplayConfigBufferSizes(2 /* ACTIVE */, out var n, out _) == 0 && n > 1 ? DisplayMode.Same : DisplayMode.Unknown;
        }
    }

    public static void Use(DisplayMode mode) => Task.Run(() => SetDisplayConfig(0, 0, 0, 0, 0x80 /* APPLY */ | (uint)mode));
}
