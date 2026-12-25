using System.Text.Json;
using Windows.ApplicationModel.DataTransfer;
using Windows.Graphics.Imaging;
using Windows.Storage.Streams;
using WindowsBar.Native;
using Clipboard = Windows.ApplicationModel.DataTransfer.Clipboard;

namespace WindowsBar.Sys;

/// <summary>Закреплённая запись буфера. Png - картинка, тогда текста нет. Id - какой записью журнала была.</summary>
sealed record PinnedClip(string? Text, byte[]? Png, string Id);

/// <summary>Закреплённое в буфере: Windows чужим программам свои закрепы не показывает. Лежит в clips.dat, зашифровано.
/// Попадает сюда только то, что закрепил пользователь.</summary>
static class ClipboardPins
{
    static readonly string FilePath = Path.Combine(Settings.Folder, "clips.dat");
    static List<PinnedClip>? all;

    /// <summary>Последний закреплённый первый.</summary>
    public static IReadOnlyList<PinnedClip> All => all ??= Load();

    static List<PinnedClip> Load()
    {
        try
        {
            if (!File.Exists(FilePath)) return [];
            if (Secret.Unlock(File.ReadAllBytes(FilePath)) is { } data) return JsonSerializer.Deserialize(data, Json.Default.ListPinnedClip) ?? [];
            File.Move(FilePath, FilePath + ".bad", true); // не затираем: вдруг ещё прочитается
        }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException) { Log.Error(e); }
        return [];
    }

    static void Save()
    {
        try
        {
            if (Secret.Lock(JsonSerializer.SerializeToUtf8Bytes(all!, Json.Default.ListPinnedClip)) is not { } data) return;
            Directory.CreateDirectory(Settings.Folder);
            File.WriteAllBytes(FilePath + ".new", data);
            File.Move(FilePath + ".new", FilePath, true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Log.Error(e); }
    }

    public static async Task<PinnedClip> Make(ClipboardHistoryItem i)
    {
        if (i.Content.Contains(StandardDataFormats.Text)) return new(await i.Content.GetTextAsync(), null, i.Id);
        return new(null, await ToPng(await i.Content.GetBitmapAsync()), i.Id);
    }

    static async Task<byte[]> ToPng(RandomAccessStreamReference picture)
    {
        using var stream = await picture.OpenReadAsync();
        var decoder = await BitmapDecoder.CreateAsync(stream);
        using var bitmap = await decoder.GetSoftwareBitmapAsync();
        using var png = new InMemoryRandomAccessStream();
        var encoder = await BitmapEncoder.CreateAsync(BitmapEncoder.PngEncoderId, png);
        encoder.SetSoftwareBitmap(bitmap);
        await encoder.FlushAsync();
        var bytes = new byte[png.Size];
        await png.AsStreamForRead().ReadExactlyAsync(bytes);
        return bytes;
    }

    public static void Add(PinnedClip p)
    {
        _ = All;
        all!.RemoveAll(x => Same(x, p.Text, p.Id));
        all.Insert(0, p);
        Save();
    }

    public static void Remove(PinnedClip p)
    {
        if (all?.Remove(p) == true) Save();
    }

    /// <summary>Эта запись журнала уже висит закреплённой.</summary>
    public static bool Has(string? text, string id) => All.Any(p => Same(p, text, id));

    static bool Same(PinnedClip p, string? text, string id) => p.Text != null ? p.Text == text : p.Id == id;

    /// <summary>Положить в буфер. В журнал не просим: закреплённое и так сверху, а место там не бесконечное.</summary>
    public static bool Take(PinnedClip p)
    {
        var data = new DataPackage { RequestedOperation = DataPackageOperation.Copy };
        if (p.Text != null) data.SetText(p.Text);
        else
        {
            var stream = new MemoryStream(p.Png!).AsRandomAccessStream();
            data.SetBitmap(RandomAccessStreamReference.CreateFromStream(stream));
        }
        if (!Clipboard.SetContentWithOptions(data, new() { IsAllowedInHistory = false, IsRoamable = false })) return false;
        Clipboard.Flush(); // чтобы осталось в буфере и после выхода бара
        return true;
    }
}
