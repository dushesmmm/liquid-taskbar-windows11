using System.Runtime.InteropServices;

namespace WindowsBar.Sys;

/// <summary>Яркость внешнего монитора по DDC/CI. Один запрос идёт около 65 мс, поэтому промежуточные значения пропускаем.</summary>
sealed class Brightness(nint monitor)
{
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode, Pack = 1)]
    struct Physical { public nint Handle; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Name; }

    [DllImport("dxva2.dll")] static extern bool GetNumberOfPhysicalMonitorsFromHMONITOR(nint monitor, out int count);
    [DllImport("dxva2.dll", CharSet = CharSet.Unicode)] static extern bool GetPhysicalMonitorsFromHMONITOR(nint monitor, int count, [Out] Physical[] list);
    [DllImport("dxva2.dll", CharSet = CharSet.Unicode)] static extern bool DestroyPhysicalMonitors(int count, Physical[] list);
    [DllImport("dxva2.dll")] static extern bool GetMonitorBrightness(nint h, out int min, out int now, out int max);
    [DllImport("dxva2.dll")] static extern bool SetMonitorBrightness(nint h, int value);

    readonly object gate = new();
    int wanted = -1;
    bool busy;

    /// <summary>Проценты, null - монитор яркость не отдаёт.</summary>
    public Task<int?> Read() => Task.Run(() =>
    {
        int? result = null;
        Each((h, min, now, max) => result ??= 100 * (now - min) / (max - min));
        return result;
    });

    public void Set(int percent)
    {
        lock (gate)
        {
            wanted = percent;
            if (busy) return;
            busy = true;
        }
        Task.Run(() =>
        {
            while (true)
            {
                int next;
                lock (gate)
                {
                    if (wanted < 0) { busy = false; return; }
                    (next, wanted) = (wanted, -1);
                }
                Each((h, min, _, max) => SetMonitorBrightness(h, min + next * (max - min) / 100));
            }
        });
    }

    void Each(Action<nint, int, int, int> act)
    {
        if (!GetNumberOfPhysicalMonitorsFromHMONITOR(monitor, out var n) || n == 0) return;
        var list = new Physical[n];
        if (!GetPhysicalMonitorsFromHMONITOR(monitor, n, list)) return;
        foreach (var p in list)
            if (GetMonitorBrightness(p.Handle, out var min, out var now, out var max) && max > min) act(p.Handle, min, now, max);
        DestroyPhysicalMonitors(n, list);
    }
}
