using Windows.Graphics.Imaging;
using Windows.Media.Control;
using Windows.Storage.Streams;

namespace WindowsBar.Sys;

/// <param name="Source">Ид программы, которая играет.</param>
sealed record Track(string Title, string Artist, bool Playing, byte[]? Cover, string Source)
{
    public bool FromSpotify => Source.StartsWith("Spotify", StringComparison.OrdinalIgnoreCase);
}

/// <summary>Что сейчас играет. Открыт Spotify - показываем его даже на паузе: музыку включают и поверх стрима. Остальных - когда его нет. Спрашивает Windows.</summary>
sealed class Player
{
    public const int CoverSize = 72;
    readonly Action changed; // зовётся из чужого потока
    readonly SemaphoreSlim gate = new(1, 1);
    readonly List<GlobalSystemMediaTransportControlsSession> heard = [];
    GlobalSystemMediaTransportControlsSessionManager? manager;
    GlobalSystemMediaTransportControlsSession? session;
    volatile Track? track;
    string coverOf = "";

    /// <summary>null - ничего не включали.</summary>
    public Track? Track => track;

    public Player(Action changed)
    {
        this.changed = changed;
        if (Demo.On) track = Demo.Song;
        Run(async () =>
        {
            manager = await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
            manager.SessionsChanged += (_, _) => Run(Listen);
            await Listen();
        });
    }

    public void Toggle()
    {
        if (Demo.On) { track = track! with { Playing = !track.Playing }; changed(); return; } // настоящий плеер не трогаем
        Run(async () => { if (session != null) await session.TryTogglePlayPauseAsync(); });
    }
    public void Next() => Run(async () => { if (session != null) await session.TrySkipNextAsync(); });
    public void Previous() => Run(async () => { if (session != null) await session.TrySkipPreviousAsync(); });

    void Run(Func<Task> work) => Task.Run(async () =>
    {
        await gate.WaitAsync();
        try { await work(); }
        // Плеер закрыли посреди запроса - не ошибка бара.
        catch (Exception e) { if (e is not System.Runtime.InteropServices.COMException) Log.Error(e); }
        finally { gate.Release(); }
    });

    // Слушаем всех: иначе не узнаем, что заиграл другой.
    async Task Listen()
    {
        foreach (var s in heard)
        {
            s.MediaPropertiesChanged -= OnProperties;
            s.PlaybackInfoChanged -= OnPlayback;
        }
        heard.Clear();
        heard.AddRange(manager!.GetSessions());
        foreach (var s in heard)
        {
            s.MediaPropertiesChanged += OnProperties;
            s.PlaybackInfoChanged += OnPlayback;
        }
        await Update();
    }

    static bool Plays(GlobalSystemMediaTransportControlsSession s) =>
        s.GetPlaybackInfo()?.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;

    async Task Update()
    {
        // Spotify, потом кто играет, среди равных - тот, что показывали.
        session = null;
        Track? now = null;
        foreach (var s in heard.OrderByDescending(s => s.SourceAppUserModelId.StartsWith("Spotify", StringComparison.OrdinalIgnoreCase))
            .ThenByDescending(Plays).ThenByDescending(s => s.SourceAppUserModelId == track?.Source).ToList())
        {
            var p = await s.TryGetMediaPropertiesAsync();
            if (!string.IsNullOrEmpty(p?.Title)) // только что открыт, трека ещё нет - смотрим следующего
            {
                session = s;
                var key = session.SourceAppUserModelId + "\n" + p.Title + "\n" + p.Artist + "\n" + p.AlbumTitle;
                var cover = key == coverOf && track?.Cover != null ? track.Cover : await ReadCover(p.Thumbnail);
                coverOf = key;
                now = new(p.Title, p.Artist, Plays(session), cover, session.SourceAppUserModelId);
                break;
            }
        }
        if (Demo.On && now?.Title.Contains(Demo.Title) != true) return; // на видео - только эта песня
        if (Demo.On) now = now! with { Playing = track!.Playing };
        if (now == track) return;
        track = now;
        changed();
    }

    void OnProperties(GlobalSystemMediaTransportControlsSession s, MediaPropertiesChangedEventArgs e) => Run(Update);
    void OnPlayback(GlobalSystemMediaTransportControlsSession s, PlaybackInfoChangedEventArgs e) => Run(Update);

    static async Task<byte[]?> ReadCover(IRandomAccessStreamReference? source)
    {
        if (source == null) return null;
        try
        {
            using var stream = await source.OpenReadAsync();
            var decoder = await BitmapDecoder.CreateAsync(stream);
            // У видео картинка широкая: берём квадрат из середины.
            var (w, h) = (decoder.PixelWidth, decoder.PixelHeight);
            if (w == 0 || h == 0) return null;
            var k = (double)CoverSize / Math.Min(w, h);
            var (wide, tall) = (Math.Max(CoverSize, (uint)Math.Round(w * k)), Math.Max(CoverSize, (uint)Math.Round(h * k)));
            var size = new BitmapTransform
            {
                ScaledWidth = wide, ScaledHeight = tall, InterpolationMode = BitmapInterpolationMode.Fant,
                Bounds = new() { X = (wide - CoverSize) / 2, Y = (tall - CoverSize) / 2, Width = CoverSize, Height = CoverSize },
            };
            var data = await decoder.GetPixelDataAsync(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Premultiplied, size,
                ExifOrientationMode.IgnoreExifOrientation, ColorManagementMode.DoNotColorManage);
            return data.DetachPixelData();
        }
        catch (Exception e) when (e is System.Runtime.InteropServices.COMException or IOException) { return null; } // обложку ещё не отдали
    }
}
