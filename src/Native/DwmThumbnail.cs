using System.Runtime.InteropServices;
using Windows.UI.Composition;

namespace WindowsBar.Native;

/// <summary>Живая картинка чужого окна как Visual. Функция недокументированная, см. docs/GOTCHAS.md.</summary>
sealed unsafe class DwmThumbnail : IDisposable
{
    const int CreateOrdinal = 147; // DwmpCreateSharedThumbnailVisual
    static readonly nint Create = GetProcAddress(LoadLibraryW("dwmapi.dll"), CreateOrdinal);

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    struct Properties { public int Flags; public Rect Destination, Source; public byte Opacity; public int Visible, ClientOnly; }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern nint LoadLibraryW(string name);
    [DllImport("kernel32.dll")] static extern nint GetProcAddress(nint module, nint ordinal);
    [DllImport("dwmapi.dll")] static extern int DwmUpdateThumbnailProperties(nint id, ref Properties p);
    [DllImport("dwmapi.dll")] static extern int DwmUnregisterThumbnail(nint id);
    [DllImport("dwmapi.dll")] static extern int DwmQueryThumbnailSourceSize(nint id, out Point size);

    readonly nint id;
    int width, height;

    public Visual Visual { get; }

    DwmThumbnail(nint id, Visual visual, Rect r) => (this.id, Visual, width, height) = (id, visual, r.Width, r.Height);

    /// <summary>null - Windows не отдала картинку этого окна.</summary>
    public static DwmThumbnail? TryCreate(nint destination, nint source, Rect bounds, nint dcomp)
    {
        if (Create == 0 || dcomp == 0) return null;
        var p = Props(bounds.Width, bounds.Height);
        nint visual, id;
        var hr = ((delegate* unmanaged[Stdcall]<nint, nint, int, Properties*, nint, nint*, nint*, int>)Create)(
            destination, source, 2, &p, dcomp, &visual, &id);
        if (hr < 0 || visual == 0) return null;
        var iid = new Guid("117E202D-A859-4C89-873B-C2AA566788E3"); // IVisual
        hr = Marshal.QueryInterface(visual, ref iid, out var projected);
        Marshal.Release(visual);
        if (hr < 0) { DwmUnregisterThumbnail(id); return null; }
        try { return new(id, Visual.FromAbi(projected), bounds); }
        finally { Marshal.Release(projected); }
    }

    public void Resize(Rect r)
    {
        if (r.Width == width && r.Height == height) return;
        (width, height) = (r.Width, r.Height);
        var p = Props(width, height);
        DwmUpdateThumbnailProperties(id, ref p);
    }

    /// <summary>Настоящий размер картинки: у свёрнутого окна его нельзя узнать заранее.</summary>
    public System.Numerics.Vector2 FitSource()
    {
        if (DwmQueryThumbnailSourceSize(id, out var s) >= 0 && s.X > 0 && s.Y > 0) Resize(new() { Right = s.X, Bottom = s.Y });
        return new(Math.Max(1, width), Math.Max(1, height));
    }

    static Properties Props(int w, int h) => new()
    {
        Flags = 0x1F, Opacity = 255, Visible = 1, ClientOnly = 0,
        Source = new() { Right = w, Bottom = h }, Destination = new() { Right = w, Bottom = h },
    };

    // Visual принадлежит DWM, его Dispose кидает «Отказано в доступе».
    public void Dispose() => DwmUnregisterThumbnail(id);
}
