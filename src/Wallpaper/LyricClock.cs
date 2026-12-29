using WindowsBar.Sys;

namespace WindowsBar.Wallpaper;

/// <summary>Какая строка песни сейчас и где мы внутри неё. Один на все мониторы, рисует LyricSheet.</summary>
sealed class LyricClock(Action came) : IDisposable
{
    const float Early = 0.28f;          // строка встаёт на место чуть раньше, чем её запоют
    const float Pause = 5.5f;           // дольше такого молчания текст прячется
    static readonly LyricLine[] none = [];
    volatile LyricLine[] lines = none;
    volatile string song = "";
    bool title; // вместо слов название и исполнитель
    (string, string) named;
    bool disposed;

    /// <summary>Наша секунда песни: плеер свою шлёт изредка и рывками.</summary>
    public float Time { get; private set; }
    /// <summary>Номер строки, к которой едем, с долями по дороге. -1 - до первой.</summary>
    public float Focus { get; private set; } = -1;
    public float Veil { get; private set; }
    public LyricLine[] Lines => lines;
    /// <summary>Меняется вместе с текстом: картинки строк пора перерисовать.</summary>
    public int Version { get; private set; }
    public bool Moving { get; private set; }
    /// <summary>Вместо слов название и исполнитель.</summary>
    public bool Titled => title;
    /// <summary>Какая часть строки спета, от нуля до единицы.</summary>
    public float Sung(LyricLine l) => title ? 2 : (Time - l.At) / MathF.Max(0.05f, l.End - l.At);

    /// <param name="words">Искать слова.</param>
    /// <param name="room">В комнате плашки нет: пока слов нет, на их месте название песни.</param>
    public void Want(Track? track, float length, bool words, bool room)
    {
        var name = room && track != null ? (track.Title, track.Artist) : ("", "");
        if (name != named)
        {
            named = name;
            if (title || lines.Length == 0) Name();
        }
        if (track == null || !words) { if (song != "") Take("", none); return; }
        if (length <= 0) return; // длину плеер говорит чуть позже, без неё легко взять другую запись
        var key = $"{track.Title}\n{track.Artist}\n{(int)length}";
        if (key == song) return;
        Take(key, none);
        if (Demo.On) { Take(key, Invented(length)); return; }
        Load(key, track, length);
    }

    // Название крупно, под ним исполнитель - места те же, что у текущей и следующей строки.
    void Name()
    {
        title = named.Item1 != "";
        lines = title ? [LyricSearch.Guess(named.Item1, 0, 1), .. named.Item2 == "" ? none : [LyricSearch.Guess(named.Item2, 0, 1)]] : none;
        (Focus, Veil) = (title ? 0 : -1, 0);
        Version++;
    }

    void Take(string key, LyricLine[] found)
    {
        song = key;
        if (found.Length == 0) Name();
        else
        {
            (lines, title, Focus) = (found, false, -1);
            Version++;
        }
        came();
    }

    async void Load(string key, Track t, float length)
    {
        for (var wait = 2; wait < 60 && !disposed && song == key; wait *= 3)
            try
            {
                await Task.Delay(400); // листают песни подряд - не спрашиваем про каждую
                if (song != key) return;
                var found = await Task.Run(() => LyricSearch.Find(t.Title, t.Artist, length));
                if (song == key && found != null) Take(key, found);
                return;
            }
            catch (Exception e)
            {
                if (e is not (HttpRequestException or TaskCanceledException)) { Log.Error(e); return; }
                await Task.Delay(wait * 1000); // сеть моргнула
            }
    }

    public void Step(float dt, float at, bool playing)
    {
        // Мелкие рывки плеера сглаживаем, перемотку повторяем сразу.
        var off = at - (Time + (playing ? dt : 0));
        Time = MathF.Abs(off) > 0.30f || !playing ? at : Time + dt + off * (1 - MathF.Exp(-dt * 3));
        if (title)
        {
            (Time, Focus) = (at, 0);
            Veil = MathF.Min(1, Veil + dt * 1.6f);
            Moving = Veil < 1;
            return;
        }
        var all = lines;
        var now = -1;
        for (var i = 0; i < all.Length && all[i].At - Early <= Time; i++) now = i;
        // Далеко перемотали - не листаем всю песню, а встаём рядом.
        if (MathF.Abs(now - Focus) > 1.5f) Focus = now - 0.6f;
        Focus += (now - Focus) * (1 - MathF.Exp(-dt * 9));
        if (MathF.Abs(now - Focus) < 0.002f) Focus = now;

        var next = now + 1 < all.Length ? all[now + 1].At : float.MaxValue;
        var sings = now >= 0 && Time < all[now].End + 1.6f || next - Time < 3 || now >= 0 && next - all[now].End < Pause;
        var to = all.Length > 0 && sings ? 1f : 0;
        Veil += (to - Veil) * (1 - MathF.Exp(-dt * (to > Veil ? 5 : 2.2f)));
        if (MathF.Abs(to - Veil) < 0.004f) Veil = to;
        Moving = Veil != to || Focus != now;
    }

    // Слова выдуманные: чужие тексты в программу и на видео не кладём.
    static LyricLine[] Invented(float length)
    {
        string[] words = ["City lights are fading slow", "and the needle finds the groove,", "every window has a glow", "every shadow starts to move", "Turn it up and let it spin,", "let the quiet corners sing", "Мы не спим, и город тоже,", "до утра звучит винил"];
        // Проверка: влезает ли длинная строка и слово шире своего места.
        if (Environment.GetEnvironmentVariable("WINDOWSBAR_DEMO_LONG") != null) words = ["Turn it up and let it spin until the morning comes around and all the neighbours start to sing along", "Supercalifragilisticexpialidocious", "every window has a glow and nobody remembers who was dancing there before the lights went out again", "every shadow starts to move"];
        return Enumerable.Range(0, (int)(length / 4) - 1).Select(i => LyricSearch.Guess(words[i % words.Length], 2 + i * 4, 4)).ToArray();
    }

    public void Dispose() { disposed = true; song = ""; }
}
