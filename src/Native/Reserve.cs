using System.Runtime.InteropServices;

namespace WindowsBar.Native;

[StructLayout(LayoutKind.Sequential)]
struct AppBar { public int Size; public nint Window; public uint Callback; public int Edge; public Rect Place; public nint Extra; }

/// <summary>Место у края экрана под бар: внизу, если он выше родной панели, или сбоку. Windows сама не пускает туда развёрнутые окна, как и под панель.</summary>
sealed class Reserve : Window
{
    [DllImport("shell32.dll")] static extern nint SHAppBarMessage(uint message, ref AppBar data);
    const uint New = 0, Remove = 1, QueryPos = 2, SetPos = 3;
    const int Left = 0, Right = 2, Bottom = 3;

    static readonly Dictionary<nint, Reserve> All = [];
    int taken, edge = Bottom;
    Rect on;

    Reserve() : base(ExToolWindow | ExNoActivate, "Бар: место") { }

    static void Tell(uint message, ref AppBar data)
    {
        var d = data;
        TrayWindow.Aside(() => SHAppBarMessage(message, ref d));
        data = d;
    }

    AppBar Data(Rect place = default) => new() { Size = Marshal.SizeOf<AppBar>(), Window = Hwnd, Callback = 0x8020, Edge = edge, Place = place };

    /// <param name="screens">Монитор, его границы и сколько пикселей от края нужно всего.</param>
    public static void Sync(IEnumerable<(nint Monitor, Rect Bounds, int Size)> screens, Bar.BarEdge at = Bar.BarEdge.Bottom)
    {
        var now = screens.ToDictionary(s => s.Monitor);
        foreach (var gone in All.Keys.Where(m => !now.ContainsKey(m)).ToList()) { All[gone].Dispose(); All.Remove(gone); }
        foreach (var (monitor, bounds, size) in now.Values)
        {
            if (!All.TryGetValue(monitor, out var r)) All[monitor] = r = new();
            r.Take(bounds, size, at switch { Bar.BarEdge.Left => Left, Bar.BarEdge.Right => Right, _ => Bottom });
        }
    }

    public static void Clear() => Sync([]);

    void Take(Rect bounds, int size, int side)
    {
        if (taken == size && edge == side && on.Equals(bounds)) return;
        if (edge != side) Drop();
        edge = side;
        var d = Data();
        if (taken == 0) Tell(New, ref d);
        (taken, on) = (size, bounds);
        d = Data(Strip(bounds));
        Tell(QueryPos, ref d); // низ поднимут до верха родной панели: её 48 заняты и так
        d.Place = side switch
        {
            Left => d.Place with { Right = d.Place.Left + size },
            Right => d.Place with { Left = d.Place.Right - size },
            _ => d.Place with { Top = bounds.Bottom - size },
        };
        if (d.Place.Top < d.Place.Bottom) Tell(SetPos, ref d);
        else Drop();

        Rect Strip(Rect b) => side switch { Left => b with { Right = b.Left + size }, Right => b with { Left = b.Right - size }, _ => b with { Top = b.Bottom - size } };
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
