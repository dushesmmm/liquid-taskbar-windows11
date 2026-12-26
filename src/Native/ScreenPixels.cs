using System.Runtime.InteropServices;

namespace WindowsBar.Native;

/// <summary>Застывший кусок экрана. Живёт доли секунды, никуда не пишется.</summary>
static class ScreenPixels
{
    [StructLayout(LayoutKind.Sequential)] struct Header { public int Size, Width, Height; public short Planes, Bits; public int Compression, ImageSize, Px, Py, Used, Important; }

    [DllImport("user32.dll")] static extern nint GetDC(nint h);
    [DllImport("user32.dll")] static extern int ReleaseDC(nint h, nint dc);
    [DllImport("gdi32.dll")] static extern nint CreateCompatibleDC(nint dc);
    [DllImport("gdi32.dll")] static extern bool DeleteDC(nint dc);
    [DllImport("gdi32.dll")] static extern nint SelectObject(nint dc, nint o);
    [DllImport("gdi32.dll")] static extern nint CreateDIBSection(nint dc, ref Header info, int usage, out nint bits, nint section, int offset);
    [DllImport("gdi32.dll")] static extern bool BitBlt(nint to, int x, int y, int w, int h, nint from, int fx, int fy, uint op);

    [DllImport("user32.dll")] static extern bool PrintWindow(nint h, nint dc, uint flags);

    /// <summary>Пиксели BGRA, сплошные. null - Windows не дала снять.</summary>
    public static byte[]? Read(Rect r) => Read(r.Width, r.Height, false, (dc, screen) =>
        BitBlt(dc, 0, 0, r.Width, r.Height, screen, r.Left, r.Top, 0x00CC0020 /* SRCCOPY */));

    /// <summary>Своё окно вместе с прозрачностью, без того, что лежит сверху. null - вышло пусто.</summary>
    public static byte[]? Read(nint window, int w, int h)
    {
        var data = Read(w, h, true, (dc, _) => PrintWindow(window, dc, 2 /* RENDERFULLCONTENT */));
        return data != null && data.AsSpan().ContainsAnyExcept((byte)0) ? data : null;
    }

    static byte[]? Read(int w, int h, bool alpha, Func<nint, nint, bool> paint)
    {
        if (w <= 0 || h <= 0) return null;
        var screen = GetDC(0);
        var dc = CreateCompatibleDC(screen);
        var header = new Header { Size = 40, Width = w, Height = -h, Planes = 1, Bits = 32 };
        var bmp = CreateDIBSection(dc, ref header, 0, out var bits, 0, 0);
        byte[]? data = null;
        if (bmp != 0)
        {
            var old = SelectObject(dc, bmp);
            if (paint(dc, screen))
            {
                data = new byte[w * h * 4];
                Marshal.Copy(bits, data, 0, data.Length);
                if (!alpha) for (var i = 3; i < data.Length; i += 4) data[i] = 255; // GDI альфу не пишет
            }
            SelectObject(dc, old);
            Win32.DeleteObject(bmp);
        }
        DeleteDC(dc);
        ReleaseDC(0, screen);
        return data;
    }
}
