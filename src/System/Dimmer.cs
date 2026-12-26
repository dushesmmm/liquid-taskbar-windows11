using System.Runtime.InteropServices;

namespace WindowsBar.Sys;

/// <summary>Яркость для мониторов, которые команду не выполняют: Windows темнее выводит саму картинку. Темнее половины она не разрешает.</summary>
static class Dimmer
{
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct MonitorName
    {
        public int Size;
        public Native.Rect Bounds, Work;
        public int Flags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Device;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct Display
    {
        public int Size;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Name;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Text;
        public int Flags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Id;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Key;
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool GetMonitorInfoW(nint monitor, ref MonitorName info);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool EnumDisplayDevicesW(string? device, int index, ref Display d, int flags);
    [DllImport("gdi32.dll", CharSet = CharSet.Unicode)] static extern nint CreateDCW(string driver, string? device, nint port, nint mode);
    [DllImport("gdi32.dll")] static extern bool DeleteDC(nint dc);
    [DllImport("gdi32.dll")] static extern bool GetDeviceGammaRamp(nint dc, [Out] ushort[] ramp);
    [DllImport("gdi32.dll")] static extern bool SetDeviceGammaRamp(nint dc, ushort[] ramp);

    static readonly object gate = new();
    /// <summary>Какой была картинка до затемнения: в ней может быть калибровка монитора.</summary>
    static readonly Dictionary<string, ushort[]> usual = [];

    /// <summary>Имя выхода (\\.\DISPLAY1) и постоянное имя монитора: первое Windows раздаёт заново.</summary>
    static (string Device, string Id)? Name(nint monitor)
    {
        var info = new MonitorName { Size = Marshal.SizeOf<MonitorName>() };
        return GetMonitorInfoW(monitor, ref info) && Id(info.Device) is { } id ? (info.Device, id) : null;
    }

    static string? Id(string device)
    {
        var d = new Display { Size = Marshal.SizeOf<Display>() };
        return EnumDisplayDevicesW(device, 0, ref d, 1 /* INTERFACE_NAME */) ? d.Id : null;
    }

    /// <summary>Сколько стоит сейчас, null - этот монитор мы не затемняли.</summary>
    public static int? Level(nint monitor) =>
        Name(monitor) is { } n && Settings.Current.Dim is { } dim && dim.TryGetValue(n.Id, out var percent) ? percent : null;

    public static bool Set(nint monitor, int percent)
    {
        if (Name(monitor) is not { } n || !Draw(n.Device, percent)) return false;
        lock (gate) Settings.Current.Dim = new(Settings.Current.Dim ?? []) { [n.Id] = percent }; // новый словарь: старый могут как раз сохранять
        return true;
    }

    /// <summary>После запуска и смены экранов Windows рисует в полную яркость, возвращаем своё.</summary>
    public static void Apply() => Each(percent => percent);

    /// <summary>Бар уходит, убавлять и прибавлять будет нечем.</summary>
    public static void Reset() => Each(_ => 100);

    static void Each(Func<int, int> level)
    {
        if (Settings.Current.Dim is not { Count: > 0 } dim) return;
        var d = new Display { Size = Marshal.SizeOf<Display>() };
        for (var i = 0; EnumDisplayDevicesW(null, i, ref d, 0); i++)
            if ((d.Flags & 1 /* ATTACHED */) != 0 && Id(d.Name) is { } id && dim.TryGetValue(id, out var percent)) Draw(d.Name, level(percent));
    }

    static bool Draw(string device, int percent)
    {
        lock (gate)
        {
            var dc = CreateDCW(device, null, 0, 0);
            if (dc == 0) return false;
            try
            {
                if (!usual.TryGetValue(device, out var full))
                {
                    full = new ushort[3 * 256];
                    if (!GetDeviceGammaRamp(dc, full)) return false;
                    // Бар могли убить, и картинка осталась тёмной: растягиваем до полной.
                    var top = full.Max();
                    if (top == 0) return false;
                    usual[device] = full = Array.ConvertAll(full, v => (ushort)(v * 65535L / top));
                }
                var part = 0.5 + 0.5 * Math.Clamp(percent, 0, 100) / 100;
                return SetDeviceGammaRamp(dc, Array.ConvertAll(full, v => (ushort)(v * part)));
            }
            finally { DeleteDC(dc); }
        }
    }
}
