using System.Collections.Concurrent;
using Windows.UI.Composition;
using WindowsBar.Apps;
using WindowsBar.Graphics;
using WindowsBar.Native;

using Color = Windows.UI.Color;

namespace WindowsBar.Bar;

/// <summary>Значки программ. Вдвое крупнее, чем на баре, чтобы под курсором не мылились.</summary>
static class Icons
{
    static readonly Dictionary<(string, float, Color?), CompositionBrush> Cache = [];
    static readonly ConcurrentDictionary<(string, float, Color?), Task<(byte[], int, int)?>> Reading = [];

    // Чтобы от каждой высоты бара не копились свои картинки.
    static float Step(float scale) => MathF.Max(1, MathF.Round(scale * 2) / 2);

    /// <summary>Готовый значок или null, если его ещё не читали.</summary>
    public static CompositionBrush? Cached(Pin pin, Theme theme, float scale) =>
        Cache.GetValueOrDefault((pin.Launch, Step(scale), Settings.Current.GlassIcons ? theme.Text : null));

    public static CompositionBrush Get(Pin pin, Theme theme, float scale)
    {
        scale = Step(scale);
        Color? ink = Settings.Current.GlassIcons ? theme.Text : null;
        if (Cache.TryGetValue((pin.Launch, scale, ink), out var ready)) return ready;
        var icon = Reading.TryRemove((pin.Launch, scale, ink), out var job) ? job.Result : Read(pin, scale, ink);
        if (icon is not var (pixels, w, h)) return Cache[(pin.Launch, scale, ink)] = Gfx.Compositor.CreateColorBrush();
        return Cache[(pin.Launch, scale, ink)] = Gfx.Compositor.CreateSurfaceBrush(Gfx.FromPixels(pixels, w, h));
    }

    /// <summary>Начать читать значки сразу в нескольких потоках: по одному на запуске уходило 200 мс.</summary>
    public static void Prepare(IEnumerable<Pin> pins, Theme theme, float scale)
    {
        scale = Step(scale);
        Color? ink = Settings.Current.GlassIcons ? theme.Text : null;
        var queue = new ConcurrentQueue<Action>();
        foreach (var pin in pins)
        {
            var key = (pin.Launch, scale, ink);
            var done = new TaskCompletionSource<(byte[], int, int)?>();
            if (Cache.ContainsKey(key) || !Reading.TryAdd(key, done.Task)) continue;
            queue.Enqueue(() =>
            {
                try { done.SetResult(Read(pin, scale, ink)); }
                catch (Exception e) { Log.Error(e); done.SetResult(null); }
            });
        }
        for (var i = Math.Min(queue.Count, Math.Clamp(Environment.ProcessorCount / 2, 1, 4)); i > 0; i--)
        {
            var t = new Thread(() => { while (queue.TryDequeue(out var read)) read(); }) { IsBackground = true, Name = "Значки" };
            t.SetApartmentState(ApartmentState.STA); // значки отдаёт оболочка Windows, ей нужен STA
            t.Start();
        }
    }

    static (byte[] Pixels, int Width, int Height)? Read(Pin pin, float scale, Color? ink)
    {
        var size = (int)(Metrics.AppIcon * 2 * scale);
        var icon = Shell.Icon(pin.Launch, size) ?? (pin.Exe != null ? Shell.Icon(pin.Exe, size) : null)
            ?? Shell.Icon(AppIdentity.ExplorerPath, size);
        if (icon is not var (pixels, w, h) || ink is not { } color) return icon;
        var app = new AppIdentity(pin.AppId, pin.Exe);
        if (app.IsChrome) GlassIcon.Chrome(pixels, w, h, color, main: pin.AppId is null or "Chrome");
        else GlassIcon.Apply(pixels, w, h, color);
        return icon;
    }
}
