using WindowsBar.Sys;

namespace WindowsBar.Wallpaper;

// Что лежит в гнёздах чейнджера и в стопке у вертушки.
sealed partial class Room
{
    readonly byte[]?[] discs = new byte[]?[Slots];
    readonly List<string>?[] songs = new List<string>?[Slots]; // чейнджер: какие песни на диске в этом гнезде
    readonly List<(int Slot, byte[] From, byte[] To, float T)> fades = [];
    readonly List<int> pile = []; // вертушка: сыгранные альбомы, свежий последним
    (int Slot, byte[] Cover)? late; // диск, который подменим, когда каретка его накроет

    byte[]? waiting; // вертушка: сменили песню, пока меняли пластинку

    static bool Same(byte[]? a, byte[] b) => Covers.Same(a, b);

    /// <summary>Заиграла песня с такой обложкой.</summary>
    /// <param name="song">Её ключ, см. Upcoming.Key.</param>
    /// <param name="sure">Обложка точно этой песни. Иначе та же, что у прошлой, значит «ещё не пришла»: название плеер говорит раньше.</param>
    public void Play(byte[] cover, string song = "", bool sure = false)
    {
        if (now != WallScene.Vinyl) { Load(cover, song, sure); return; }
        if (current >= 0 && Same(discs[current], cover)) { waiting = null; return; }
        if (current >= 0 && mix < 1) { waiting = cover; return; }
        var slot = Array.FindIndex(discs, d => Same(d, cover));
        if (slot < 0)
        {
            // Место отдаёт самый давний альбом стопки.
            slot = filled < Slots ? filled : pile.Count > 0 ? pile[0] : (current + 1) % Slots;
            Put(slot, cover);
        }
        // Под новой обложкой ещё лежит прошлая, в стопку уходит та, что была до неё.
        if (current < 0 && stack == slot) stack = slot - 1;
        Go(slot);
        if (before != slot) stack = before;
        pile.Remove(slot);
        if (before != slot) { pile.Remove(before); pile.Add(before); }
        if (before == slot) mix = 0.46f; // первая пластинка: убирать ещё нечего
    }

    // Чейнджер: загружены шесть дисков, играют с первого по шестой, сыгранные лежат где лежали. Дальше шестого - новая загрузка с первого гнезда.
    void Load(byte[] cover, string song, bool sure)
    {
        var slot = Find(song);
        if (slot >= 0)
        {
            // Диск известен заранее: каретка едет сразу, настоящую картинку подложим, когда она его накроет.
            var stale = current >= 0 && !sure && Same(discs[slot == current ? before : current], cover) && (slot != current || before != current);
            if (slot != current) { Settle(); Upload(discs[slot]!, Spare); Go(slot); }
            if (!stale && !Same(discs[slot], cover)) { late = (slot, cover); discs[slot] = cover; }
            return;
        }
        if (current >= 0 && Same(discs[current], cover))
        {
            if (sure) (songs[current] ??= []).Add(song); // другая песня того же альбома
            return;
        }
        Settle();
        // Очереди не видно - просто следующее гнездо. Видно, а песни в ней нет - включили другое, загружаем заново.
        var blind = !songs.Skip(current + 1).Any(s => s is { Count: > 0 });
        slot = current < Slots - 1 && blind ? current + 1 : 0;
        if (slot == 0) Array.Clear(songs);
        if (slot > 0 && discs[slot] is { } old)
        {
            fades.RemoveAll(f => f.Slot == slot);
            Upload(old, Spare);
            (late, discs[slot]) = ((slot, cover), cover);
        }
        else Put(slot, cover);
        songs[slot] = [song];
        Go(slot);
    }

    // Ближайшее гнездо с этой песней: сначала это и дальше, потом назад.
    int Find(string song)
    {
        if (song == "") return -1;
        for (var i = Math.Max(0, current); i < Slots; i++) if (songs[i]?.Contains(song) == true) return i;
        for (var i = current - 1; i >= 0; i--) if (songs[i]?.Contains(song) == true) return i;
        return -1;
    }

    /// <summary>Песня уже на том диске, что играет: можно раскладывать следующие.</summary>
    public bool Plays(string song) => now == WallScene.Beosound && current >= 0 && songs[current]?.Contains(song) == true;

    /// <summary>Есть ли диск с этой песней, и какая у него обложка.</summary>
    public byte[]? CoverOf(string song) => Find(song) is >= 0 and var slot ? discs[slot] : null;

    /// <summary>Что заиграет дальше, по порядку: в гнёзда справа от играющего. Что слева - уже сыграно, не трогаем.</summary>
    public void Plan(List<NextDisc> next)
    {
        if (current < 0 || now != WallScene.Beosound || next.Count == 0) return;
        var slot = current + 1;
        foreach (var disc in next)
        {
            if (slot == Slots) break;
            if (!disc.Drawn && Same(discs[current], disc.Cover)) continue;
            songs[slot] = disc.Songs;
            if (!Same(discs[slot], disc.Cover)) Change(slot, disc.Cover, (slot - current - 1) * 0.16f);
            slot++;
        }
        // Очередь кончилась раньше гнёзд: что там лежало, пусть лежит, пустые доложит Stock.
        for (var i = slot; i < Slots; i++) songs[i] = null;
        while (slot < Slots && discs[slot] != null) slot++;
        filled = slot;
    }

    /// <summary>Очереди не видно: чтобы чейнджер не стоял пустым, докладываем альбомы, которые уже играли.</summary>
    public void Stock(List<byte[]> covers)
    {
        if (now != WallScene.Beosound || current < 0) return;
        var slot = Math.Max(filled, current + 1);
        foreach (var c in covers)
        {
            if (slot >= Slots) break;
            if (discs.Any(d => Same(d, c))) continue;
            Change(slot++, c, 0);
        }
        filled = Math.Max(filled, slot);
    }

    /// <summary>Сменился фон: лежит только то, что играет. Остальное разложат заново.</summary>
    void Unload()
    {
        var playing = current >= 0 ? discs[current] : null;
        var its = current >= 0 ? songs[current] : null;
        Array.Clear(discs);
        Array.Clear(songs);
        fades.Clear();
        pile.Clear();
        late = null;
        waiting = null;
        stack = -1;
        (discs[0], songs[0], filled, current, before) = (playing, its, playing == null ? 0 : 1, playing == null ? -1 : 0, playing == null ? -1 : 0);
    }

    void Go(int slot)
    {
        (before, current) = (current < 0 ? slot : current, slot);
        if (now == null) sled = slot;
        mix = 0;
    }

    // Новый диск проявляется из того, что лежало в гнезде.
    void Put(int slot, byte[] cover)
    {
        fades.RemoveAll(f => f.Slot == slot);
        Upload(discs[slot] ?? cover, Spare);
        Upload(cover, slot);
        discs[slot] = cover;
        filled = Math.Max(filled, slot + 1);
    }

    void Settle()
    {
        if (late is { } l) { fades.RemoveAll(f => f.Slot == l.Slot); Upload(l.Cover, l.Slot); Upload(l.Cover, Spare); }
        late = null;
    }

    // Диск в гнезде сменяется плавно, пустое гнездо заполняется сразу.
    void Change(int slot, byte[] cover, float wait)
    {
        fades.RemoveAll(f => f.Slot == slot);
        if (discs[slot] is { } old && art != null) fades.Add((slot, old, cover, -wait / 0.7f));
        else Upload(cover, slot);
        discs[slot] = cover;
    }

    void Fade(float dt)
    {
        for (var i = fades.Count - 1; i >= 0; i--)
        {
            var (slot, from, to, t) = fades[i];
            t = MathF.Min(1, t + dt / 0.7f);
            if (t > 0) Upload(t < 1 ? Covers.Mix(from, to, t) : to, slot);
            if (t < 1) fades[i] = (slot, from, to, t); else fades.RemoveAt(i);
        }
    }
}
