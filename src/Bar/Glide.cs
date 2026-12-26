using System.Diagnostics;
using WindowsBar.Graphics;
using WindowsBar.Native;
using WindowsBar.Wallpaper;

namespace WindowsBar.Bar;

/// <summary>Плавно перевозит окно на новое место, по шагу на каждую развёртку экрана.</summary>
sealed class Glide : IDisposable
{
    const float Seconds = 0.45f;
    readonly nint window;
    readonly Rect from, to;
    readonly long started = Stopwatch.GetTimestamp();
    readonly Pulse? pulse;
    bool stopped;

    /// <param name="post">Выполнить в потоке окна.</param>
    public Glide(nint window, Rect to, Action<Action> post)
    {
        (this.window, this.to) = (window, to);
        Win32.GetWindowRect(window, out from);
        if (from.Left == to.Left && from.Top == to.Top) return;
        if (!Motion.Enabled) { Move(1); return; }
        pulse = new(() => post(Step)) { Rate = 240 }; // чаще экрана не бывает, значит на каждую развёртку
        pulse.Start();
    }

    void Step()
    {
        if (stopped) return;
        var t = MathF.Min(1, (float)Stopwatch.GetElapsedTime(started).TotalSeconds / Seconds);
        Move(1 - MathF.Pow(1 - t, 4)); // быстро трогается, мягко встаёт
        if (t < 1) pulse!.Done();
        else Dispose();
    }

    void Move(float k) => Win32.SetWindowPos(window, 0, (int)MathF.Round(from.Left + (to.Left - from.Left) * k), (int)MathF.Round(from.Top + (to.Top - from.Top) * k), 0, 0,
        0x0001 | 0x0004 | 0x0010 /* NOSIZE, NOZORDER, NOACTIVATE */);

    public void Dispose()
    {
        stopped = true;
        pulse?.Dispose();
    }
}
