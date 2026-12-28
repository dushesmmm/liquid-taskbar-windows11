using System.Runtime.InteropServices.WindowsRuntime;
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
    readonly Timer? demo;

    /// <summary>null - ничего не включали.</summary>
    public Track? Track => track;

    readonly uint side;

    /// <param name="cover">Сторона обложки в точках. Просят крупнее обычной - значит, рисуют обои, им нужно и время песни.</param>
    public Player(Action changed, int cover = CoverSize)
    {
        (this.changed, side) = (changed, (uint)cover);
        if (Demo.On) // настоящие плееры не слушаем
        {
            DemoSong.Read();
            track = DemoSong.Now(cover);
            Run(ShowDemo);
            demo = new(_ => { if (DemoSong.Read()) Run(ShowDemo); }, null, 100, 100);
            return;
        }
        Run(async () =>
        {
            manager = await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
            manager.SessionsChanged += (_, _) => Run(Listen);
            await Listen();
        });
    }

    async Task ShowDemo()
    {
        var now = DemoSong.Now((int)side);
        if (DemoSong.CoverFile() is { } file && await Decode(file) is { } art) now = now with { Cover = art };
        if (track?.Cover is { } old && now.Cover.AsSpan().SequenceEqual(old)) now = now with { Cover = old };
        track = now;
        changed();
    }

    public void Toggle()
    {
        if (Demo.On) { DemoSong.Toggle(); return; }
        Run(async () => { if (session != null) await session.TryTogglePlayPauseAsync(); });
    }
    public void Next() => Run(async () => { if (Demo.On) DemoSong.Skip(1); else if (session != null) await session.TrySkipNextAsync(); });
    public void Previous() => Run(async () => { if (Demo.On) DemoSong.Skip(-1); else if (session != null) await session.TrySkipPreviousAsync(); });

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
            s.TimelinePropertiesChanged -= OnTimeline;
        }
        heard.Clear();
        heard.AddRange(manager!.GetSessions());
        foreach (var s in heard)
        {
            s.MediaPropertiesChanged += OnProperties;
            s.PlaybackInfoChanged += OnPlayback;
            if (side != CoverSize) s.TimelinePropertiesChanged += OnTimeline;
        }
        await Update();
    }

    static bool FromSpotify(GlobalSystemMediaTransportControlsSession s) => s.SourceAppUserModelId.StartsWith("Spotify", StringComparison.OrdinalIgnoreCase);

    static bool Plays(GlobalSystemMediaTransportControlsSession s) =>
        s.GetPlaybackInfo()?.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;

    async Task Update()
    {
        // Spotify, потом кто играет, среди равных - тот, что показывали.
        session = null;
        Track? now = null;
        foreach (var s in heard.OrderByDescending(FromSpotify)
            .ThenByDescending(Plays).ThenByDescending(s => s.SourceAppUserModelId == track?.Source).ToList())
        {
            var p = await s.TryGetMediaPropertiesAsync();
            if (!string.IsNullOrEmpty(p?.Title)) // только что открыт, трека ещё нет - смотрим следующего
            {
                session = s;
                var key = session.SourceAppUserModelId + "\n" + p.Title + "\n" + p.Artist + "\n" + p.AlbumTitle;
                // Новое название приходит раньше новой обложки, поэтому перечитываем каждый раз. Та же картинка - прежний массив.
                var (cover, file) = await ReadCover(p.Thumbnail);
                if (key == coverOf && track?.Cover is { } old && (cover == null || cover.AsSpan().SequenceEqual(old))) cover = old;
                coverOf = key;
                // Одна обложка на весь альбом: пришла к одной песне - годится остальным.
                var disc = p.AlbumTitle.Length > 0 ? p.AlbumArtist + "\n" + p.AlbumTitle : "";
                if (disc != "" && cover != null)
                {
                    if (discs.Count > 60) discs.Clear();
                    // Название приходит раньше обложки, и картинка может быть ещё от прошлой песни. На диск кладём, когда устоится.
                    if (file != null && FromSpotify(session)) Keep(key, disc, file);
                    discs[disc] = cover;
                }
                else if (cover == null && disc != "") cover = discs.GetValueOrDefault(disc) ?? await Kept(disc);
                if (cover == null && found.TryGetValue(key, out var spare)) cover = spare;
                else if (cover == null && Settings.Current.FindCovers && FromSpotify(session))
                    Search(key, p.Title, p.Artist, p.AlbumTitle);
                now = new(p.Title, p.Artist, Plays(session), cover, session.SourceAppUserModelId);
                break;
            }
        }
        ReadTime();
        if (now == track) return;
        track = now;
        changed();
    }

    // Обложки из сети: ид песни и картинка, null - ищем или не нашлась.
    readonly System.Collections.Concurrent.ConcurrentDictionary<string, byte[]?> found = [];

    readonly Dictionary<string, byte[]> discs = []; // только под gate

    (string Key, byte[] File) latest;

    // Через три секунды песня та же и картинка та же - значит, обложка точно её.
    async void Keep(string key, string disc, byte[] file)
    {
        latest = (key, file);
        await Task.Delay(3000);
        if (latest.Key == key && ReferenceEquals(latest.File, file)) CoverStore.Save(disc, file);
    }

    async Task<byte[]?> Kept(string disc)
    {
        if (CoverStore.Load(disc) is not { } file) return null;
        try { return discs[disc] = await Decode(file) ?? throw new IOException(); }
        catch (Exception e) when (e is System.Runtime.InteropServices.COMException or IOException) { discs.Remove(disc); return null; }
    }

    async void Search(string key, string title, string artist, string album)
    {
        if (found.Count > 60) found.Clear();
        found[key] = null;
        try
        {
            await Task.Delay(700); // Spotify часто отдаёт настоящую чуть позже названия
            if (coverOf != key || track?.Cover != null) { found.TryRemove(key, out _); return; }
            if (await CoverSearch.Find(title, artist, album) is not { } file) return;
            found[key] = await Decode(file);
            Run(Update);
        }
        catch (Exception e)
        {
            found.TryRemove(key, out _); // сеть моргнула - спросим в следующий раз
            if (e is not (HttpRequestException or TaskCanceledException)) Log.Error(e);
        }
    }

    sealed record Place(float At, float Length, long Read, bool Runs);
    volatile Place? place;

    /// <summary>Длина песни в секундах, 0 - плеер её не говорит.</summary>
    public float Length => Demo.On ? DemoSong.Length : place?.Length ?? 0;

    /// <summary>Секунда песни. Плеер сообщает её изредка, между сообщениями считаем сами.</summary>
    public float Position
    {
        get
        {
            if (Demo.On) return DemoSong.Position;
            if (place is not { } p) return 0;
            return Math.Clamp(p.At + (p.Runs ? (Environment.TickCount64 - p.Read) / 1000f : 0), 0, p.Length);
        }
    }

    /// <param name="Shuffle">null - плеер так не умеет.</param>
    /// <param name="Repeat">0 - нет, 1 - одну песню, 2 - всё. null - не умеет.</param>
    /// <param name="Seek">Можно перемотать.</param>
    public sealed record Can(bool? Shuffle, int? Repeat, bool Seek);
    volatile Can able = new(null, null, false);
    public Can Able => able;

    /// <summary>Спросить место в песне. Обоям его сообщает плеер, а бару оно нужно, только пока открыта панель песни.</summary>
    public void AskTime() => Run(() => { ReadTime(true); return Task.CompletedTask; });

    public void Seek(float second)
    {
        if (Demo.On) { DemoSong.Seek(second); return; }
        if (place is { } p) place = p with { At = second, Read = Environment.TickCount64 };
        Run(async () => { if (session?.GetTimelineProperties() is { } t) await session.TryChangePlaybackPositionAsync((t.StartTime + TimeSpan.FromSeconds(second)).Ticks); });
    }

    int demoShuffle;
    /// <summary>Умное перемешивание, есть только у Spotify.</summary>
    public bool Smart => Demo.On ? demoShuffle == 2 : Track?.FromSpotify == true && able.Shuffle == true && SpotifyVolume.Smart;

    /// <summary>У Spotify по кругу: обычное, умное, нет. У остальных - включить и выключить.</summary>
    public void Shuffle()
    {
        if (Demo.On) { demoShuffle = (demoShuffle + 1) % 3; AskTime(); return; }
        if (Track?.FromSpotify != true || !SpotifyVolume.Shuffle()) SwitchShuffle();
    }

    void SwitchShuffle() => Run(async () => { if (session != null && able.Shuffle is { } on && await session.TryChangeShuffleActiveAsync(!on)) able = able with { Shuffle = !on }; });

    /// <summary>По кругу: нет, всё, одну песню.</summary>
    public void Repeat() => Run(async () =>
    {
        if (session == null || able.Repeat is not { } now) return;
        var next = now switch { 0 => 2, 2 => 1, _ => 0 };
        if (await session.TryChangeAutoRepeatModeAsync((Windows.Media.MediaPlaybackAutoRepeatMode)next)) able = able with { Repeat = next };
    });

    void ReadTime(bool asked = false)
    {
        if (Demo.On) { able = new(demoShuffle > 0, 0, true); return; }
        if (side == CoverSize && !asked) return;
        if (session?.GetPlaybackInfo() is { } info)
            able = new(info.Controls.IsShuffleEnabled ? info.IsShuffleActive ?? false : null,
                info.Controls.IsRepeatEnabled ? (int)(info.AutoRepeatMode ?? 0) : null, info.Controls.IsPlaybackPositionEnabled);
        if (session?.GetTimelineProperties() is not { } t || t.EndTime <= t.StartTime) { place = null; return; }
        var runs = Plays(session);
        var at = t.Position - t.StartTime;
        // Сообщение могло пролежать: добавляем, сколько прошло с тех пор. Нелепую дату плеера не слушаем.
        var late = DateTimeOffset.UtcNow - t.LastUpdatedTime;
        if (runs && late > TimeSpan.Zero && late < TimeSpan.FromHours(3)) at += late;
        place = new((float)at.TotalSeconds, (float)(t.EndTime - t.StartTime).TotalSeconds, Environment.TickCount64, runs);
    }

    /// <summary>Больше не слушать плееры.</summary>
    public void Stop() => Run(() =>
    {
        demo?.Dispose();
        foreach (var s in heard)
        {
            s.MediaPropertiesChanged -= OnProperties;
            s.PlaybackInfoChanged -= OnPlayback;
            s.TimelinePropertiesChanged -= OnTimeline;
        }
        heard.Clear();
        return Task.CompletedTask;
    });

    void OnTimeline(GlobalSystemMediaTransportControlsSession s, TimelinePropertiesChangedEventArgs e) => Run(() => { ReadTime(); return Task.CompletedTask; });
    void OnProperties(GlobalSystemMediaTransportControlsSession s, MediaPropertiesChangedEventArgs e) => Run(Update);
    void OnPlayback(GlobalSystemMediaTransportControlsSession s, PlaybackInfoChangedEventArgs e) => Run(Update);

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

    async Task<byte[]?> Decode(byte[] file)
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
