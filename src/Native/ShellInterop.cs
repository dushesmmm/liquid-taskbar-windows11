using System.Runtime.InteropServices;
using System.Text;

namespace WindowsBar.Native;

[StructLayout(LayoutKind.Sequential, Pack = 4)]
readonly struct PropertyKey(string format, int id)
{
    readonly Guid format = new(format);
    readonly int id = id;

    public static readonly PropertyKey AppId = new("9F4C2855-9F79-4B39-A8D0-E1D42DE1D5F3", 5);
    public static readonly PropertyKey Title = new("F29F85E0-4FF9-1068-AB91-08002B27B3D9", 2);
    public static readonly PropertyKey LinkTarget = new("B9B4B3FC-2B51-4A42-B5D8-324146AFCF25", 2);
}

[StructLayout(LayoutKind.Sequential)]
struct PropVariant { public ushort Type; ushort r1, r2, r3; public nint Value, Extra; }

[ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IPropertyStore
{
    void GetCount(out int count);
    void GetAt(int i, out PropertyKey key);
    [PreserveSig] int GetValue(in PropertyKey key, out PropVariant value);
}

[ComImport, Guid("BCC18B79-BA16-442F-80C4-8A59C30C463B"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IShellItemImageFactory
{
    [PreserveSig] int GetImage(long size, int flags, out nint bitmap);
}

static class Shell
{
    [DllImport("shell32.dll")]
    static extern int SHGetPropertyStoreForWindow(nint h, in Guid iid, [MarshalAs(UnmanagedType.Interface)] out IPropertyStore? store);
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    static extern int SHGetPropertyStoreFromParsingName(string path, nint ctx, int flags, in Guid iid, [MarshalAs(UnmanagedType.Interface)] out IPropertyStore? store);
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    static extern int SHCreateItemFromParsingName(string path, nint ctx, in Guid iid, [MarshalAs(UnmanagedType.Interface)] out IShellItemImageFactory? item);
    [DllImport("ole32.dll")] static extern int PropVariantClear(ref PropVariant v);
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    static extern nint ShellExecuteW(nint h, string? verb, string file, string? args, string? dir, int show);
    [DllImport("kernel32.dll")] static extern nint OpenProcess(int access, bool inherit, int pid);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(nint h);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool QueryFullProcessImageNameW(nint h, int flags, StringBuilder s, ref int n);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern int GetApplicationUserModelId(nint h, ref int n, StringBuilder s);
    [DllImport("user32.dll")] static extern int GetWindowThreadProcessId(nint h, out int pid);
    [DllImport("gdi32.dll")] static extern int GetObjectW(nint h, int n, out Bitmap b);
    [DllImport("gdi32.dll")] static extern int GetDIBits(nint dc, nint bmp, int start, int lines, byte[] bits, ref BitmapInfo info, int usage);
    [DllImport("user32.dll")] static extern nint GetDC(nint h);
    [DllImport("user32.dll")] static extern int ReleaseDC(nint h, nint dc);

    [StructLayout(LayoutKind.Sequential)] struct Bitmap { public int Type, Width, Height, Stride; public short Planes, Bits; public nint Data; }
    [StructLayout(LayoutKind.Sequential)]
    struct BitmapInfo { public int Size, Width, Height; public short Planes, Bits; public int Compression, ImageSize, X, Y, Used, Important, Color; }

    public static string? Read(IPropertyStore? store, in PropertyKey key)
    {
        if (store == null) return null;
        try
        {
            if (store.GetValue(key, out var v) < 0) return null;
            var s = v.Type == 31 /* VT_LPWSTR */ ? Marshal.PtrToStringUni(v.Value) : null;
            PropVariantClear(ref v);
            return string.IsNullOrEmpty(s) ? null : s;
        }
        finally { Marshal.ReleaseComObject(store); }
    }

    public static string? WindowAppId(nint hwnd) =>
        SHGetPropertyStoreForWindow(hwnd, typeof(IPropertyStore).GUID, out var s) < 0 ? null : Read(s, PropertyKey.AppId);

    public static string? FileProperty(string path, in PropertyKey key) =>
        SHGetPropertyStoreFromParsingName(path, 0, 0, typeof(IPropertyStore).GUID, out var s) < 0 ? null : Read(s, key);

    public static (string? Path, string? AppId) ProcessOf(nint hwnd)
    {
        GetWindowThreadProcessId(hwnd, out var pid);
        var p = OpenProcess(0x1000 /* QUERY_LIMITED_INFORMATION */, false, pid);
        if (p == 0) return default;
        try
        {
            var s = new StringBuilder(1024);
            var n = s.Capacity;
            var path = QueryFullProcessImageNameW(p, 0, s, ref n) ? s.ToString() : null;
            n = s.Clear().Capacity;
            return (path, GetApplicationUserModelId(p, ref n, s) == 0 ? s.ToString() : null);
        }
        finally { CloseHandle(p); }
    }

    /// <summary>В своём потоке: пока висит вопрос UAC, бар не должен замирать.</summary>
    public static void Open(string target, bool admin = false, string? args = null, string? dir = null)
    {
        var t = new Thread(() => ShellExecuteW(0, admin ? "runas" : null, target, args, dir, 1)) { IsBackground = true };
        t.SetApartmentState(ApartmentState.STA);
        t.Start();
    }

    /// <summary>Значок файла, ярлыка или shell:AppsFolder\ид, BGRA сверху вниз.</summary>
    public static (byte[] Pixels, int Width, int Height)? Icon(string path, int size)
    {
        // Сразу после запуска Windows часто отвечает «ещё не готово» (E_PENDING), а через 20 мс тот же значок отдаёт.
        for (var i = 0; ; i++)
        {
            var hr = Icon(path, size, out var icon);
            if (hr >= 0) return icon;
            if (i == 15 || hr == unchecked((int)0x80070002) /* нет такого файла */) return null;
            Thread.Sleep(20);
        }
    }

    static int Icon(string path, int size, out (byte[] Pixels, int Width, int Height)? icon)
    {
        icon = null;
        var hr = SHCreateItemFromParsingName(path, 0, typeof(IShellItemImageFactory).GUID, out var item);
        if (hr < 0 || item == null) return Math.Min(hr, -1);
        try
        {
            hr = item.GetImage(((long)size << 32) | (uint)size, 0x4 /* ICONONLY */, out var bmp);
            if (hr < 0) return hr;
            try
            {
                GetObjectW(bmp, Marshal.SizeOf<Bitmap>(), out var b);
                var info = new BitmapInfo { Size = 40, Width = b.Width, Height = -b.Height, Planes = 1, Bits = 32 };
                var data = new byte[b.Width * b.Height * 4];
                var dc = GetDC(0);
                var lines = GetDIBits(dc, bmp, 0, b.Height, data, ref info, 0);
                ReleaseDC(0, dc);
                if (lines == 0) return -1;
                icon = (data, b.Width, b.Height);
                return 0;
            }
            finally { Win32.DeleteObject(bmp); }
        }
        finally { Marshal.ReleaseComObject(item); }
    }
}
