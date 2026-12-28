using System.Runtime.InteropServices;

namespace WindowsBar.Graphics;

/// <summary>Полное стекло или лёгкое. Линза рисуется заново на каждый кадр экрана: чем выше частота, тем она дороже и тем меньше на неё времени.</summary>
static class GlassCost
{
    const int FastHz = 170; // на 240 Гц с полным стеклом экран терял кадры, на 144 хватает
    static bool fast;
    static readonly int[] fake = Sys.Demo.On && Environment.GetEnvironmentVariable("WINDOWSBAR_DEMO_HZ") is { Length: > 0 } hz ? [.. hz.Split(',').Select(int.Parse)] : [];
    /// <summary>Идёт проверка с выдуманной частотой.</summary>
    public static bool Pretend => fake.Length > 0;

    public static bool Light => Settings.Current.LightGlass ?? (Gfx.Weak || fast);

    /// <param name="monitors">Мониторы, на которых стоит бар.</param>
    public static void Look(IEnumerable<nint> monitors) => fast = monitors.Any(m => Rate(m) >= FastHz);

    /// <summary>Частоты всех мониторов, главный первым. Для проверок их можно выдумать: WINDOWSBAR_DEMO_HZ=240,60.</summary>
    public static int[] Rates() => Pretend ? fake : [.. Bar.Screen.All().OrderBy(s => s.Bounds is { Left: 0, Top: 0 } ? 0 : 1).Select(s => Rate(s.Handle))];

    /// <summary>Частота монитора в герцах, 0 - Windows не сказала.</summary>
    static int Rate(nint monitor)
    {
        var info = new MonitorName { Size = Marshal.SizeOf<MonitorName>() };
        if (!GetMonitorInfoW(monitor, ref info)) return 0;
        var dc = CreateDCW(null, info.Device, null, 0);
        if (dc == 0) return 0;
        var rate = GetDeviceCaps(dc, 116 /* VREFRESH */);
        DeleteDC(dc);
        return rate;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct MonitorName
    {
        public int Size;
        public Native.Rect Monitor, Work;
        public uint Flags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Device;
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool GetMonitorInfoW(nint monitor, ref MonitorName info);
    [DllImport("gdi32.dll", CharSet = CharSet.Unicode)] static extern nint CreateDCW(string? driver, string device, string? port, nint mode);
    [DllImport("gdi32.dll")] static extern int GetDeviceCaps(nint dc, int index);
    [DllImport("gdi32.dll")] static extern bool DeleteDC(nint dc);
}
