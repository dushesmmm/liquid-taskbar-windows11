using System.Runtime.InteropServices;

namespace WindowsBar.Native;

/// <summary>Чужой HICON в пиксели. Рисуем его на чёрном и на белом: по разнице видна прозрачность, даже у старых значков с маской.</summary>
static class IconPixels
{
    [StructLayout(LayoutKind.Sequential)] struct IconInfo { public int IsIcon, X, Y; public nint Mask, Color; }
    [StructLayout(LayoutKind.Sequential)] struct Bitmap { public int Type, Width, Height, Stride; public short Planes, Bits; public nint Data; }
    [StructLayout(LayoutKind.Sequential)] struct Header { public int Size, Width, Height; public short Planes, Bits; public int Compression, ImageSize, Px, Py, Used, Important; }

    [DllImport("user32.dll")] static extern bool GetIconInfo(nint icon, out IconInfo info);
    [DllImport("user32.dll")] static extern bool DrawIconEx(nint dc, int x, int y, nint icon, int w, int h, int step, nint brush, int flags);
    [DllImport("gdi32.dll")] static extern int GetObjectW(nint o, int size, out Bitmap b);
    [DllImport("gdi32.dll")] static extern nint CreateCompatibleDC(nint dc);
    [DllImport("gdi32.dll")] static extern bool DeleteDC(nint dc);
    [DllImport("gdi32.dll")] static extern nint SelectObject(nint dc, nint o);
    [DllImport("gdi32.dll")] static extern nint CreateDIBSection(nint dc, ref Header info, int usage, out nint bits, nint section, int offset);

    public static (byte[] Pixels, int Width, int Height)? Read(nint icon)
    {
        if (icon == 0 || !GetIconInfo(icon, out var info)) return null;
        var known = GetObjectW(info.Color != 0 ? info.Color : info.Mask, Marshal.SizeOf<Bitmap>(), out var b) != 0;
        if (info.Color != 0) Win32.DeleteObject(info.Color);
        if (info.Mask != 0) Win32.DeleteObject(info.Mask);
        if (!known) return null;
        var (w, h) = (b.Width, info.Color != 0 ? b.Height : b.Height / 2);
        if (w <= 0 || h <= 0 || w > 256 || h > 256) return null;
        if (Draw(icon, w, h, 0) is not { } black || Draw(icon, w, h, 255) is not { } white) return null;
        for (var i = 0; i < black.Length; i += 4)
        {
            var a = (byte)Math.Clamp(255 - (white[i + 1] - black[i + 1]), 0, 255);
            black[i + 3] = a;
            for (var k = 0; k < 3; k++) black[i + k] = Math.Min(black[i + k], a);
        }
        return (black, w, h);
    }

    /// <summary>Копия без пустых полей: у одних значков рисунок во весь размер, у других вполовину, а стоять они должны ровно.</summary>
    public static (byte[] Pixels, int Width, int Height) Trim((byte[] Pixels, int Width, int Height) icon)
    {
        var (p, w, h) = icon;
        int left = w, top = h, right = -1, bottom = -1;
        for (var i = 0; i < w * h; i++)
        {
            if (p[i * 4 + 3] < 24) continue;
            (left, right) = (Math.Min(left, i % w), Math.Max(right, i % w));
            (top, bottom) = (Math.Min(top, i / w), Math.Max(bottom, i / w));
        }
        var side = Math.Max(right - left, bottom - top) + 1;
        if (right < 0 || side > 0.9f * Math.Max(w, h)) return ((byte[])p.Clone(), w, h);
        var (x0, y0) = ((left + right + 1 - side) / 2, (top + bottom + 1 - side) / 2);
        var cut = new byte[side * side * 4];
        for (var y = 0; y < side; y++)
            for (var x = 0; x < side; x++)
                if (x0 + x is >= 0 and var sx && sx < w && y0 + y is >= 0 and var sy && sy < h) Array.Copy(p, (sy * w + sx) * 4, cut, (y * side + x) * 4, 4);
        return (cut, side, side);
    }

    static byte[]? Draw(nint icon, int w, int h, byte back)
    {
        var dc = CreateCompatibleDC(0);
        var header = new Header { Size = 40, Width = w, Height = -h, Planes = 1, Bits = 32 };
        var bmp = CreateDIBSection(dc, ref header, 0, out var bits, 0, 0);
        if (bmp == 0) { DeleteDC(dc); return null; }
        var old = SelectObject(dc, bmp);
        var data = new byte[w * h * 4];
        Array.Fill(data, back);
        Marshal.Copy(data, 0, bits, data.Length);
        var ok = DrawIconEx(dc, 0, 0, icon, w, h, 0, 0, 3 /* NORMAL */);
        Marshal.Copy(bits, data, 0, data.Length);
        SelectObject(dc, old);
        Win32.DeleteObject(bmp);
        DeleteDC(dc);
        return ok ? data : null;
    }
}
