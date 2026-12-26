using System.Runtime.InteropServices;

namespace WindowsBar.Sys;

/// <summary>Загрузка видеокарты в процентах, как в диспетчере задач: самый занятый её блок (графика, видео, вычисления).</summary>
sealed class Gpu
{
    [StructLayout(LayoutKind.Sequential)]
    struct Item { public nint Name; public uint Status; public double Value; }

    [DllImport("pdh.dll", CharSet = CharSet.Unicode)] static extern uint PdhOpenQueryW(string? source, nint data, out nint query);
    [DllImport("pdh.dll", CharSet = CharSet.Unicode)] static extern uint PdhAddEnglishCounterW(nint query, string path, nint data, out nint counter);
    [DllImport("pdh.dll")] static extern uint PdhCollectQueryData(nint query);
    [DllImport("pdh.dll", CharSet = CharSet.Unicode)] static extern uint PdhGetFormattedCounterArrayW(nint counter, uint format, ref int size, out int count, nint items);

    const uint Double = 0x200, MoreData = 0x800007D2;

    nint query, counter;
    int busy;
    volatile int percent;

    public int Percent => percent;

    /// <summary>Спросить в своём потоке: счётчик есть у каждой программы, и опрос идёт дольше кадра.</summary>
    public void Update()
    {
        if (Interlocked.Exchange(ref busy, 1) == 1) return;
        ThreadPool.QueueUserWorkItem(_ =>
        {
            try { Read(); }
            finally { Volatile.Write(ref busy, 0); }
        });
    }

    void Read()
    {
        if (query == 0)
        {
            if (PdhOpenQueryW(null, 0, out query) != 0) { query = 0; return; }
            if (PdhAddEnglishCounterW(query, @"\GPU Engine(*)\Utilization Percentage", 0, out counter) != 0) counter = 0;
        }
        if (counter == 0 || PdhCollectQueryData(query) != 0) return;
        var size = 0;
        if (PdhGetFormattedCounterArrayW(counter, Double, ref size, out _, 0) != MoreData) return; // первый раз сравнивать не с чем
        var buffer = Marshal.AllocHGlobal(size);
        try
        {
            if (PdhGetFormattedCounterArrayW(counter, Double, ref size, out var count, buffer) != 0) return;
            var engines = new Dictionary<string, double>();
            for (var i = 0; i < count; i++)
            {
                var item = Marshal.PtrToStructure<Item>(buffer + i * Marshal.SizeOf<Item>());
                if (item.Status > 1 || item.Value <= 0 || Marshal.PtrToStringUni(item.Name) is not { } name) continue;
                // pid_123_luid_0x0_0xABC_phys_0_eng_3_engtype_3D: складываем программы, блоки видеокарт не смешиваем.
                var engine = name[Math.Max(0, name.IndexOf("luid", StringComparison.Ordinal))..];
                engines[engine] = engines.GetValueOrDefault(engine) + item.Value;
            }
            percent = engines.Count == 0 ? 0 : (int)Math.Clamp(Math.Round(engines.Values.Max()), 0, 100);
        }
        finally { Marshal.FreeHGlobal(buffer); }
    }
}
