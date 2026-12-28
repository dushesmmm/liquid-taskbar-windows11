using System.Runtime.InteropServices.WindowsRuntime;
using Windows.Graphics.Imaging;
using Windows.Media.Control;
using Windows.Storage.Streams;

namespace WindowsBar.Sys;

// Обложки: прочитать, что отдал плеер, и привести к одному размеру.
sealed partial class Player
{
    async Task<(byte[]? Pixels, byte[]? File)> ReadCover(IRandomAccessStreamReference? source)
    {
        if (source == null) return default;
        try
        {
            using var stream = await source.OpenReadAsync();
            var file = new byte[stream.Size];
            await stream.ReadAsync(file.AsBuffer(), (uint)file.Length, InputStreamOptions.None);
            return (await Decode(file), file);
        }
        catch (Exception e) when (e is System.Runtime.InteropServices.COMException or IOException) { return default; } // обложку ещё не отдали
    }

    /// <summary>Обложки последних альбомов, свежие первыми.</summary>
    public async Task<List<byte[]>> Recent(int count)
    {
        var all = new List<byte[]>();
        foreach (var file in CoverStore.Recent(count))
            try { if (await Decode(file) is { } p) all.Add(p); } catch (System.Runtime.InteropServices.COMException) { }
        return all;
    }

    public async Task<byte[]?> Decode(byte[] file)
    {
        using var stream = new InMemoryRandomAccessStream();
        await stream.WriteAsync(file.AsBuffer());
        stream.Seek(0);
        var decoder = await BitmapDecoder.CreateAsync(stream);
        // У видео картинка широкая: берём квадрат из середины.
        var (w, h) = (decoder.PixelWidth, decoder.PixelHeight);
        if (w == 0 || h == 0) return null;
        var k = (double)side / Math.Min(w, h);
        var (wide, tall) = (Math.Max(side, (uint)Math.Round(w * k)), Math.Max(side, (uint)Math.Round(h * k)));
        var size = new BitmapTransform
        {
            ScaledWidth = wide, ScaledHeight = tall, InterpolationMode = BitmapInterpolationMode.Fant,
            Bounds = new() { X = (wide - side) / 2, Y = (tall - side) / 2, Width = side, Height = side },
        };
        var data = await decoder.GetPixelDataAsync(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Premultiplied, size,
            ExifOrientationMode.IgnoreExifOrientation, ColorManagementMode.DoNotColorManage);
        var pixels = data.DetachPixelData();
        // Spotify не смог скачать обложку и отдаёт свой логотип на прозрачном. Настоящие обложки непрозрачны.
        return pixels[3] == 0 && pixels[^1] == 0 ? null : pixels;
    }
}
