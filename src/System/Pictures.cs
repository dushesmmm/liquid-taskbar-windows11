using System.Runtime.InteropServices;
using Windows.Graphics.Imaging;
using Windows.Storage.Streams;

namespace WindowsBar.Sys;

/// <summary>Картинка в пикселях BGRA с умноженной альфой.</summary>
sealed record Picture(byte[] Pixels, int Width, int Height, int FullWidth, int FullHeight);

static class Pictures
{
    static readonly HashSet<string> Kinds = new(StringComparer.OrdinalIgnoreCase)
        { ".png", ".jpg", ".jpeg", ".jfif", ".bmp", ".gif", ".webp", ".heic", ".heif", ".avif", ".tif", ".tiff", ".ico" };

    public static bool IsPicture(string path) => Kinds.Contains(Path.GetExtension(path));

    /// <summary>Вписать в прямоугольник. Мелкие не растягиваем.</summary>
    public static async Task<Picture> Read(IRandomAccessStream stream, int width, int height)
    {
        var d = await BitmapDecoder.CreateAsync(stream);
        uint fw = d.OrientedPixelWidth, fh = d.OrientedPixelHeight;
        var k = Math.Min(1, Math.Min((double)width / fw, (double)height / fh));
        uint w = Math.Max(1, (uint)Math.Round(fw * k)), h = Math.Max(1, (uint)Math.Round(fh * k));
        var turned = fw != d.PixelWidth; // сжимают до поворота, поэтому стороны меняем местами
        var p = await d.GetPixelDataAsync(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Premultiplied,
            new() { ScaledWidth = turned ? h : w, ScaledHeight = turned ? w : h, InterpolationMode = BitmapInterpolationMode.Fant },
            ExifOrientationMode.RespectExifOrientation, ColorManagementMode.DoNotColorManage);
        return new(p.DetachPixelData(), (int)w, (int)h, (int)fw, (int)fh);
    }

    /// <summary>null - не картинка, битая или лежит в облаке: качать её ради подгляда не надо.</summary>
    public static Picture? Load(string path, int width, int height)
    {
        const FileAttributes cloud = FileAttributes.Offline | (FileAttributes)0x400000; // RECALL_ON_DATA_ACCESS
        try
        {
            if (!IsPicture(path) || (File.GetAttributes(path) & cloud) != 0) return null;
            using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var stream = file.AsRandomAccessStream();
            return Read(stream, width, height).GetAwaiter().GetResult();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or COMException or ArgumentException) { return null; }
    }
}
