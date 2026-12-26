using System.Runtime.InteropServices;

namespace WindowsBar.Sys;

/// <summary>Загрузка процессора, памяти и видеокарты в процентах.</summary>
sealed class Load
{
    [StructLayout(LayoutKind.Sequential)]
    struct MemoryStatus { public int Length, Percent; public ulong A, B, C, D, E, F, G; }

    [DllImport("kernel32.dll")] static extern bool GetSystemTimes(out long idle, out long kernel, out long user);
    [DllImport("kernel32.dll")] static extern bool GlobalMemoryStatusEx(ref MemoryStatus m);

    readonly Gpu gpu = new();
    long lastIdle, lastTotal;

    public int Cpu { get; private set; }
    public int Memory { get; private set; }
    public int Gpu => gpu.Percent;

    public Load() => Update();

    public void Update()
    {
        if (Settings.Current.ShowGpu) gpu.Update();
        if (GetSystemTimes(out var idle, out var kernel, out var user))
        {
            var total = kernel + user; // kernel уже включает простой
            if (total > lastTotal) Cpu = (int)Math.Round(100.0 * (1 - (double)(idle - lastIdle) / (total - lastTotal)));
            (lastIdle, lastTotal) = (idle, total);
        }
        var m = new MemoryStatus { Length = Marshal.SizeOf<MemoryStatus>() };
        if (GlobalMemoryStatusEx(ref m)) Memory = m.Percent;
    }
}
