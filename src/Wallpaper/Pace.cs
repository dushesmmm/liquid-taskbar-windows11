using Vortice.Direct3D11;
using WindowsBar.Graphics;
using WindowsBar.Sys;

namespace WindowsBar.Wallpaper;

/// <summary>Следит, чтобы кадр обоев не занимал видеокарту надолго. Пока она занята, Windows не может обновить экран, и подтормаживает всё на всех мониторах.</summary>
sealed class Pace : IDisposable
{
    sealed record Clock(ID3D11Query Frame, ID3D11Query Start, ID3D11Query End);

    const float Share = 0.33f;     // какую часть времени между обновлениями экрана можно занять
    const int Enough = 20;         // замеров до решения
    const int CalmMs = 30_000;     // не чаще добавляем обратно
    const float Lowest = 0.4f;

    readonly WallGpu gpu;
    readonly Clock[] clocks;       // ответ приходит через пару кадров, ждать его нельзя
    readonly List<float> times = [];
    readonly Dictionary<WallScene, float> known = []; // у песни меняется фон, второй раз не подбираем
    readonly float budget;
    readonly int[] hz = GlassCost.Rates();
    WallScene scene;
    int asked, answered;
    long changed;

    /// <summary>Во сколько раз ещё мельче считать фон.</summary>
    public float Scale { get; private set; } = 1;
    /// <summary>Мельче некуда, а кадр всё равно долгий: рисуем реже.</summary>
    public bool Slow { get; private set; }

    public Pace(WallGpu gpu)
    {
        this.gpu = gpu;
        clocks = [.. Enumerable.Range(0, 4).Select(_ => new Clock(gpu.Device.CreateQuery(QueryType.TimestampDisjoint), gpu.Device.CreateQuery(QueryType.Timestamp), gpu.Device.CreateQuery(QueryType.Timestamp)))];
        budget = Share * 1000 / Math.Max(60, hz.DefaultIfEmpty().Max());
    }

    /// <summary>Ближайшая частота кадров, которая ровно ложится на все мониторы. 48 кадров на экране 60 Гц дёргаются: каждый четвёртый показан дважды. Такой нет - остаётся прежняя.</summary>
    public int Even(int rate)
    {
        if (Slow) rate = Math.Min(rate, 30);
        if (hz.Length < 2 || hz.Any(h => h < 30)) return rate;
        return Enumerable.Range(1, 12).Select(k => (float)hz[0] / k).Where(r => r >= rate * 0.6f && r <= rate * 1.3f && hz.All(h => Fits(h / r)))
            .OrderBy(r => MathF.Abs(r - rate)).Select(r => (int)MathF.Round(r)).FirstOrDefault(rate);
        static bool Fits(float times) => MathF.Abs(times - MathF.Round(times)) < 0.03f; // 59,94 и 60 - одно и то же
    }

    public void Use(WallScene s)
    {
        if (s == scene) return;
        scene = s;
        Scale = known.GetValueOrDefault(s, 1);
        (Slow, changed) = (false, 0);
        Forget();
    }

    public void Begin()
    {
        if (asked - answered == clocks.Length) return;
        gpu.Context.Begin(clocks[asked % clocks.Length].Frame);
        gpu.Context.End(clocks[asked % clocks.Length].Start);
    }

    /// <returns>true - пора пересчитать размер фона и частоту.</returns>
    public bool End()
    {
        if (asked - answered < clocks.Length)
        {
            var c = clocks[asked++ % clocks.Length];
            gpu.Context.End(c.End);
            gpu.Context.End(c.Frame);
        }
        Read();
        return times.Count >= Enough && Decide();
    }

    void Read()
    {
        while (answered < asked)
        {
            var c = clocks[answered % clocks.Length];
            if (!gpu.Context.GetData(c.Frame, AsyncGetDataFlags.DoNotFlush, out QueryDataTimestampDisjoint f)
                || !gpu.Context.GetData(c.Start, AsyncGetDataFlags.DoNotFlush, out ulong from) || !gpu.Context.GetData(c.End, AsyncGetDataFlags.DoNotFlush, out ulong to)) return;
            answered++;
            if (!f.Disjoint && to > from) times.Add((to - from) * 1000f / f.Frequency);
        }
    }

    bool Decide()
    {
        times.Sort();
        var ms = times[times.Count / 2]; // середина: один долгий кадр ни о чём не говорит
        times.Clear();
        var (scale, slow) = (Scale, Slow);
        if (ms > budget)
        {
            // Комната вся из мелких деталей, мельче она мылится. Жертвуем частотой.
            if (Scale > Lowest && !Room.Is(scene)) Scale = MathF.Max(Lowest, Scale * Math.Clamp(MathF.Sqrt(budget / ms) * 0.95f, 0.6f, 0.95f));
            else Slow = true;
        }
        // Видеокарту занимала игра, теперь свободна. С запасом, иначе размер прыгал бы туда-сюда.
        else if ((Scale < 1 || Slow) && Environment.TickCount64 - changed > CalmMs && ms * 1.5f < budget * 0.6f) (Scale, Slow) = (MathF.Min(1, Scale * 1.2f), false);
        if (Demo.On) File.AppendAllText(Path.Combine(Settings.Folder, "pace.txt"), FormattableString.Invariant($"{scene} {ms:0.00} {budget:0.00} {Scale:0.00} {Slow} {Even(48)}\n"));
        if (scale == Scale && slow == Slow) return false;
        changed = Environment.TickCount64;
        known[scene] = Scale;
        Forget();
        return true;
    }

    // Кадры, которые ещё считаются, нарисованы по-старому.
    void Forget() => times.Clear();

    public void Dispose()
    {
        foreach (var c in clocks) { c.Frame.Dispose(); c.Start.Dispose(); c.End.Dispose(); }
    }
}
