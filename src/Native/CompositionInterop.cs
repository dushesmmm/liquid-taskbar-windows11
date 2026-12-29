using System.Runtime.InteropServices;

namespace WindowsBar.Native;

// COM-мостики между Windows.UI.Composition, Win32-окном и Direct2D.

[ComImport, Guid("29E691FA-4567-4DCA-B319-D0F207EB6807"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface ICompositorDesktopInterop
{
    void CreateDesktopWindowTarget(nint hwnd, [MarshalAs(UnmanagedType.Bool)] bool topmost, out nint target);
    void EnsureOnThread(int threadId);
}

[ComImport, Guid("25297D5C-3AD4-4C9C-B5CF-E36A38512330"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface ICompositorInterop
{
    void CreateCompositionSurfaceForHandle(nint swapChain, out nint result);
    void CreateCompositionSurfaceForSwapChain(nint swapChain, out nint result);
    void CreateGraphicsDevice(nint renderingDevice, out nint result);
}

[ComImport, Guid("FD04E6E3-FE0C-4C3C-AB19-A07601A576EE"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface ICompositionDrawingSurfaceInterop
{
    void BeginDraw(nint updateRect, in Guid iid, out nint updateObject, out Point offset);
    void EndDraw();
}

static class ComCast
{
    // Встроенный Compositor.As<T>() для ICompositorInterop кидает InvalidCast, хотя объект его отдаёт.
    public static T Interop<T>(this WinRT.IWinRTObject o) where T : class
    {
        var iid = typeof(T).GUID;
        Marshal.ThrowExceptionForHR(Marshal.QueryInterface(o.NativeObject.ThisPtr, ref iid, out var p));
        try { return (T)Marshal.GetObjectForIUnknown(p); }
        finally { Marshal.Release(p); }
    }
}

static class DispatcherQueueInterop
{
    [StructLayout(LayoutKind.Sequential)]
    struct Options { public int Size, ThreadType, ApartmentType; }

    [DllImport("CoreMessaging.dll")]
    static extern int CreateDispatcherQueueController(Options o, out nint controller);

    // Compositor работает только на потоке с DispatcherQueue (2 = текущий поток).
    public static void EnsureOnCurrentThread() =>
        Marshal.ThrowExceptionForHR(CreateDispatcherQueueController(
            new Options { Size = 12, ThreadType = 2, ApartmentType = 0 }, out _));
}

/// <summary>Композитор, который отдаёт IDCompositionDevice. Изменения видны только после Commit.</summary>
static unsafe class InteropCompositor
{
    [DllImport("combase.dll")] static extern int RoGetActivationFactory(nint name, in Guid iid, out nint factory);
    [DllImport("combase.dll", CharSet = CharSet.Unicode)] static extern int WindowsCreateString(string s, int n, out nint h);
    [DllImport("combase.dll")] static extern int WindowsDeleteString(nint h);

    /// <summary>null - эта сборка Windows так не умеет, хватит обычного Compositor.</summary>
    public static Windows.UI.Composition.Compositor? TryCreate(out nint dcomp)
    {
        dcomp = 0;
        const string name = "Windows.UI.Composition.Compositor";
        WindowsCreateString(name, name.Length, out var text);
        var hr = RoGetActivationFactory(text, new Guid("22118ADF-23F1-4801-BCFA-66CBF48CC51B"), out var factory);
        WindowsDeleteString(text);
        if (hr < 0) return null;
        var iid = new Guid("B403CA50-7F8C-4E83-985F-CC45060036D8"); // ICompositor
        nint raw;
        hr = ((delegate* unmanaged[Stdcall]<nint, nint, nint, Guid*, nint*, int>)(*(nint**)factory)[6])(factory, 0, 0, &iid, &raw);
        Marshal.Release(factory);
        if (hr < 0) return null;
        var device = new Guid("C37EA93A-E7AA-450D-B16F-9746CB0407F3"); // IDCompositionDevice
        Marshal.QueryInterface(raw, ref device, out dcomp);
        try { return Windows.UI.Composition.Compositor.FromAbi(raw); }
        finally { Marshal.Release(raw); }
    }

    /// <summary>Меньше нуля - видеокарту сбросили, этот композитор больше ничего не покажет.</summary>
    public static int Commit(nint dcomp) =>
        ((delegate* unmanaged[Stdcall]<nint, int>)(*(nint**)dcomp)[3])(dcomp);
}
