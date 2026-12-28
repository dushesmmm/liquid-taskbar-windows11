namespace WindowsBar.Sys;

/// <summary>Выдуманный плеер для --demo. Что играет, записано в demo.txt рядом с настройками: «номер песни, 1 - играет». Файл один на бар и обои, поэтому они не расходятся.</summary>
static class DemoSong
{
    static readonly (string Title, string Artist, int Length)[] songs =
    [
        ("Get Lucky", "Daft Punk", 248), ("The Less I Know The Better", "Tame Impala", 217), ("Levitating", "Dua Lipa", 203),
        ("On Melancholy Hill", "Gorillaz", 233), ("Heartless", "Kanye West", 210),
    ];
    static readonly string file = Path.Combine(Settings.Folder, "demo.txt");
    static string text = "0,1";
    static float at = 74;
    static long read = Environment.TickCount64;

    static int Number => Math.Clamp(text[0] - '0', 0, songs.Length - 1);
    static bool Playing => text.EndsWith('1');

    public static Track Now(int cover) => new(songs[Number].Title, songs[Number].Artist, Playing, Cover(Number, cover), "Spotify.exe");
    /// <summary>Настоящая обложка: её кладёт рядом сценарий съёмки, в программе их нет. null - рисуем свою.</summary>
    public static byte[]? CoverFile()
    {
        try { return File.ReadAllBytes(Path.Combine(Settings.Folder, $"cover-{Number}.jpg")); } catch (IOException) { return null; }
    }

    /// <summary>Чем заняты гнёзда до первой песни.</summary>
    public static IEnumerable<byte[]> Covers(int n) => Enumerable.Range(1, songs.Length - 1).Select(i => Cover((Number + i) % songs.Length, n));

    public static float Length => songs[Number].Length;
    public static float Position => (at + (Playing ? (Environment.TickCount64 - read) / 1000f : 0)) % Length;

    public static void Toggle() => Write($"{Number},{(Playing ? 0 : 1)}");
    public static void Skip(int by) => Write($"{(Number + by + songs.Length) % songs.Length},1");

    public static void Seek(float second) => (at, read) = (second, Environment.TickCount64);

    static void Write(string s)
    {
        try { File.WriteAllText(file, s); } catch (IOException) { }
    }

    /// <summary>true - с прошлого раза что-то сменилось.</summary>
    public static bool Read()
    {
        string now;
        try { now = File.ReadAllText(file).Trim(); } catch (IOException) { return false; }
        if (now == text || now.Length != 3 || !char.IsAsciiDigit(now[0])) return false;
        at = now[0] == text[0] ? Position : 41;
        read = Environment.TickCount64;
        text = now;
        return true;
    }

    // Обложки на случай, если настоящих рядом нет.
    static byte[] Cover(int song, int n)
    {
        var p = new byte[n * n * 4];
        for (var y = 0; y < n; y++)
            for (var x = 0; x < n; x++)
            {
                var (r, g, b) = Paint(song, (x + 0.5) / n - 0.5, (y + 0.5) / n - 0.5);
                var i = (y * n + x) * 4;
                (p[i], p[i + 1], p[i + 2], p[i + 3]) = (Byte(b), Byte(g), Byte(r), 255);
            }
        return p;

        static byte Byte(double v) => (byte)(255 * Math.Clamp(v, 0, 1));
    }

    // u, v - от середины, от -0.5 до 0.5, v вниз.
    static (double, double, double) Paint(int song, double u, double v)
    {
        var r = Math.Sqrt(u * u + v * v);
        switch (song)
        {
            case 1: // горы и луна
                if (Math.Sqrt((u - 0.16) * (u - 0.16) + (v + 0.2) * (v + 0.2)) < 0.12) return (0.93, 0.97, 1);
                var far = 0.02 + 0.1 * Math.Abs(Math.Sin(u * 9 + 1));
                var near = 0.2 + 0.12 * Math.Abs(Math.Sin(u * 7 - 0.6));
                return v > near ? (0.05, 0.14, 0.3) : v > far ? (0.12, 0.36, 0.62) : (0.32 + 0.3 * (v + 0.5), 0.66 + 0.2 * (v + 0.5), 0.92);
            case 2: // бирюзовые дуги на тёмном
                var ring = Math.Sqrt((u + 0.5) * (u + 0.5) + (v - 0.5) * (v - 0.5));
                return ring % 0.2 < 0.1 ? (0.04, 0.55 + 0.4 * ring, 0.6 + 0.2 * ring) : (0.03, 0.07, 0.14);
            case 3: // солнце с лучами
                if (r < 0.16) return (1, 0.86, 0.45);
                return Math.Sin(Math.Atan2(v, u) * 12) > 0 ? (0.86, 0.24, 0.6) : (0.42, 0.16, 0.66);
            case 4: // красное, чёрное, белое
                return u + v < -0.18 ? (0.05, 0.05, 0.06) : u + v < 0.02 ? (0.95, 0.94, 0.92) : (0.8, 0.07, 0.1);
            default: // пластинка
                var disc = r < 0.07 ? 0.1 : r < 0.17 ? 1 : r < 0.44 ? 0.12 + 0.05 * Math.Sin(r * 160) : -1;
                return disc < 0 ? (0.95 - 0.3 * v, 0.45 + 0.35 * u, 0.35 - 0.3 * v) : disc > 0.9 ? (0.98, 0.78, 0.3) : (disc, disc, disc + 0.02);
        }
    }
}
