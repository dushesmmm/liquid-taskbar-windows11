using System.Diagnostics;
using WindowsBar.Sys;

namespace WindowsBar.Wallpaper;

/// <summary>Связь бара и обоев: два процесса, между ними два сигнала - «настройки сменились» и «пора закрываться».</summary>
static class WallLink
{
    // Вторая копия для проверки: обои пользователя её не видят, она не видит их.
    public static readonly string Single = @"Local\WindowsBar.Wallpaper" + (Demo.On ? Environment.GetEnvironmentVariable("WINDOWSBAR_DEMO_TWIN") : "");
    static readonly string LookEvent = Single + ".Look", QuitEvent = Single + ".Quit";

    static readonly List<(EventWaitHandle Signal, RegisteredWaitHandle Wait)> heard = [];

    /// <summary>Привести обои к настройкам: запустить, обновить вид или закрыть. Зовёт бар.</summary>
    public static void Sync()
    {
        if (Demo.On) { Signal(LookEvent); return; }
        if (!Program.CanReplace) return; // пробный запуск рядом с настоящим баром его обои не трогает
        if (!Settings.Current.Wallpaper) Quit();
        else if (!Signal(LookEvent))
        {
            started?.Dispose();
            started = Process.Start(new ProcessStartInfo(Environment.ProcessPath!, "--wallpaper") { UseShellExecute = false });
        }
    }

    static Process? started;

    /// <summary>Только что запущенные обои сигнал ещё не слушают. Без ожидания они остались бы жить после бара.</summary>
    public static void Quit()
    {
        for (var i = 0; !Signal(QuitEvent) && i < 60 && started is { HasExited: false }; i++) Thread.Sleep(50);
    }

    static bool Signal(string name)
    {
        if (!EventWaitHandle.TryOpenExisting(name, out var e)) return false;
        using (e) e.Set();
        return true;
    }

    /// <summary>Обои слушают. Зовётся из чужого потока.</summary>
    public static void Listen(Action look, Action quit)
    {
        foreach (var (name, act) in new[] { (LookEvent, look), (QuitEvent, quit) })
        {
            var signal = new EventWaitHandle(false, EventResetMode.AutoReset, name);
            heard.Add((signal, ThreadPool.RegisterWaitForSingleObject(signal, (_, _) => act(), null, -1, false)));
        }
    }

    public static void Deafen()
    {
        foreach (var (signal, wait) in heard) { wait.Unregister(null); signal.Dispose(); }
        heard.Clear();
    }
}
