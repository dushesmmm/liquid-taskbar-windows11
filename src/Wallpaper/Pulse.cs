using System.Diagnostics;
using Vortice.DXGI;

namespace WindowsBar.Wallpaper;

/// <summary>Ровный шаг кадров: ждёт развёртку экрана и зовёт на каждую вторую, третью и так далее. Обычный таймер Windows ходит рывками по 15 мс, и медленное движение от этого дрожит.</summary>
sealed class Pulse : IDisposable
{
    readonly Action beat;
    double period;
    readonly ManualResetEventSlim on = new(false);
    volatile bool closed;
    int waiting; // кадр ещё не нарисован - новый не просим, иначе очередь копится

    /// <param name="beat">Зовётся из своего потока.</param>
    public Pulse(Action beat)
    {
        this.beat = beat;
        new Thread(Loop) { IsBackground = true, Priority = ThreadPriority.AboveNormal }.Start();
    }

    /// <summary>Кадров в секунду.</summary>
    public int Rate { set => Volatile.Write(ref period, 1.0 / value); }

    public void Start() => on.Set();
    public void Stop() => on.Reset();
    public void Done() => Volatile.Write(ref waiting, 0);

    void Loop()
    {
        long last = 0, before = 0;
        var gap = 1 / 60.0; // между развёртками
        using var screen = Primary();
        while (!closed)
        {
            if (!on.IsSet) { on.Wait(); (last, before) = (0, 0); continue; }
            // Монитор спит или его выдернули - ждать нечего, идём по часам.
            try { if (screen == null) Thread.Sleep(15); else screen.WaitForVBlank(); }
            catch (SharpGen.Runtime.SharpGenException) { Thread.Sleep(15); }
            var now = Stopwatch.GetTimestamp();
            if (before != 0 && Stopwatch.GetElapsedTime(before, now).TotalSeconds is var g and < 0.05) gap += (g - gap) * 0.05;
            before = now;
            if (last != 0 && Stopwatch.GetElapsedTime(last, now).TotalSeconds < Volatile.Read(ref period) - gap / 2) continue;
            last = now;
            if (Interlocked.Exchange(ref waiting, 1) == 0) beat();
        }
    }

    // Ждём именно главный экран: у dwm шаг общий, и второй монитор с другой частотой его сбивает.
    static IDXGIOutput? Primary()
    {
        using var factory = DXGI.CreateDXGIFactory1<IDXGIFactory1>();
        for (uint a = 0; factory.EnumAdapters1(a, out var adapter).Success; a++)
            using (adapter)
                for (uint o = 0; adapter.EnumOutputs(o, out var output).Success; o++)
                {
                    if (output.Description.DesktopCoordinates is { Left: 0, Top: 0 }) return output;
                    output.Dispose();
                }
        return null;
    }

    public void Dispose()
    {
        closed = true;
        on.Set();
    }
}
