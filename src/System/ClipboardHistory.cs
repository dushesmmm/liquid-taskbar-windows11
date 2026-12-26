using System.Collections.Concurrent;
using Windows.ApplicationModel.DataTransfer;

namespace WindowsBar.Sys;

/// <summary>Строка буфера: текст или картинка (BGRA). Item - запись журнала, Pin - закреплённая.</summary>
sealed record Clip(ClipboardHistoryItem? Item, string Text, (byte[] Pixels, int Width, int Height)? Image, PinnedClip? Pin = null);

/// <summary>Журнал буфера обмена самой Windows. Свой не ведём, храним только закреплённое.</summary>
static class ClipboardHistory
{
    // Уменьшенные картинки того, что сейчас в журнале. Только в памяти.
    static readonly ConcurrentDictionary<(string Id, int Box), (string Title, (byte[], int, int) Image)> Small = [];

    public static bool Enabled => Demo.On || Clipboard.IsHistoryEnabled();

    /// <summary>Закреплённое, в журнал для этого лезть не надо.</summary>
    public static async Task<List<Clip>> Pinned(int box)
    {
        if (Demo.On) return [new(null, Demo.Clips[0], null, new(Demo.Clips[0], null, ""))];
        var list = new List<Clip>();
        foreach (var p in ClipboardPins.All.ToArray())
        {
            if (p.Png == null) { list.Add(new(null, p.Text!, null, p)); continue; }
            using var stream = new MemoryStream(p.Png).AsRandomAccessStream();
            var (title, image) = Titled(await Pictures.Read(stream, box, box));
            list.Add(new(null, title, image, p));
        }
        return list;
    }

    /// <summary>Windows отдаёт журнал только окну, которое сейчас впереди. null - не отдала.</summary>
    /// <param name="box">Во что вписать картинки, пиксели.</param>
    public static async Task<List<Clip>?> Read(int box)
    {
        if (Demo.On) return Demo.Clips.Skip(1).Select(t => new Clip(null, t, null)).ToList();
        var r = await Clipboard.GetHistoryItemsAsync();
        if (r.Status != ClipboardHistoryItemsResultStatus.Success) return null;
        // Картинки бывают во весь экран, по одной на них уходила почти секунда.
        using var turns = new SemaphoreSlim(6);
        var clips = await Task.WhenAll(r.Items.Select(i => Task.Run(async () =>
        {
            await turns.WaitAsync();
            try { return await One(i, box); }
            finally { turns.Release(); }
        })));
        foreach (var gone in Small.Keys.Except(r.Items.Select(i => (i.Id, box))).ToList()) Small.TryRemove(gone, out _);
        return clips.OfType<Clip>().ToList();
    }

    static async Task<Clip?> One(ClipboardHistoryItem i, int box)
    {
        try
        {
            if (i.Content.Contains(StandardDataFormats.Text))
            {
                var text = await i.Content.GetTextAsync();
                return text.Trim().Length > 0 ? new(i, text, null) : null;
            }
            if (!i.Content.Contains(StandardDataFormats.Bitmap)) return null;
            if (!Small.TryGetValue((i.Id, box), out var ready)) Small[(i.Id, box)] = ready = await Shrink(i, box);
            return new(i, ready.Title, ready.Image);
        }
        catch (Exception e) when (e is System.Runtime.InteropServices.COMException or UnauthorizedAccessException) { return null; } // запись успела пропасть
    }

    static async Task<(string Title, (byte[], int, int) Image)> Shrink(ClipboardHistoryItem i, int box)
    {
        var file = await i.Content.GetBitmapAsync();
        using var stream = await file.OpenReadAsync();
        return Titled(await Pictures.Read(stream, box, box));
    }

    static (string Title, (byte[], int, int) Image) Titled(Picture p) => (T("Картинка {0}x{1}", p.FullWidth, p.FullHeight), (p.Pixels, p.Width, p.Height));

    public static bool Take(Clip c) => c.Pin is { } p ? ClipboardPins.Take(p) : Clipboard.SetHistoryItemAsContent(c.Item!) == SetHistoryItemAsContentStatus.Success;
    public static void Delete(Clip c) => Clipboard.DeleteItemFromHistory(c.Item!);
    public static void Clear() => Clipboard.ClearHistory();
}
