using System.Runtime.InteropServices;

namespace WindowsBar.Native;

/// <summary>Место внизу экрана под бар выше родной панели. Windows сама не пускает туда развёрнутые окна, как и под панель.</summary>
sealed class Reserve : Window
{
    [StructLayout(LayoutKind.Sequential)] struct AppBar { public int Size; public nint Window; public uint Callback; public int Edge; public Rect Place; public nint Extra; }
    [DllImport("shell32.dll")] static extern nint SHAppBarMessage(uint message, ref AppBar data);
    const uint New = 0, Remove = 1, QueryPos = 2, SetPos = 3;
    const int Bottom = 3;

    static readonly Dictionary<nint, Reserve> All = [];
    int taken;
    Rect on;

    Reserve() : base(ExToolWindow | ExNoActivate, "Бар: место") { }

    static void Tell(uint message, ref AppBar data)
    {
        var d = data;
        TrayWindow.Aside(() => SHAppBarMessage(message, ref d));
        data = d;
    }

    AppBar Data(Rect place = default) => new() { Size = Marshal.SizeOf<AppBar>(), Window = Hwnd, Callback = 0x8020, Edge = Bottom, Place = place };

    /// <param name="screens">Монитор, его границы и сколько пикселей снизу нужно всего.</param>
    public static void Sync(IEnumerable<(nint Monitor, Rect Bounds, int Height)> screens)
    {
        var now = screens.ToDictionary(s => s.Monitor);
        foreach (var gone in All.Keys.Where(m => !now.ContainsKey(m)).ToList()) { All[gone].Dispose(); All.Remove(gone); }
        foreach (var (monitor, bounds, height) in now.Values)
        {
            if (!All.TryGetValue(monitor, out var r)) All[monitor] = r = new();
            r.Take(bounds, height);
        }
    }

    public static void Clear() => Sync([]);

    void Take(Rect bounds, int height)
    {
        if (taken == height && on.Equals(bounds)) return;
        var d = Data();
        if (taken == 0) Tell(New, ref d);
        (taken, on) = (height, bounds);
        d = Data(bounds with { Top = bounds.Bottom - height });
        Tell(QueryPos, ref d); // низ поднимут до верха родной панели: её 48 заняты и так
        d.Place.Top = bounds.Bottom - height;
        if (d.Place.Top < d.Place.Bottom) Tell(SetPos, ref d);
        else Drop();
    }

    void Drop()
    {
        if (taken == 0) return;
        var d = Data();
        Tell(Remove, ref d);
        taken = 0;
    }

    /// <summary>Бар убили, а место за ним осталось: любая новая заявка заставляет Windows пересчитать край и забыть мёртвых.</summary>
    public static void Forget()
    {
        using var r = new Reserve();
        var d = r.Data();
        Tell(New, ref d);
        r.taken = 1;
    }

    public override void Dispose()
    {
        Drop();
        base.Dispose();
    }
}
