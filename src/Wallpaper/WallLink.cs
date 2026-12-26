using System.Diagnostics;

namespace WindowsBar.Wallpaper;

/// <summary>Связь бара и обоев: два процесса, между ними два сигнала - «настройки сменились» и «пора закрываться».</summary>
static class WallLink
{
    public const string Single = @"Local\WindowsBar.Wallpaper";
    const string LookEvent = Single + ".Look", QuitEvent = Single + ".Quit";

    static readonly List<(EventWaitHandle Signal, RegisteredWaitHandle Wait)> heard = [];

    /// <summary>Привести обои к настройкам: запустить, обновить вид или закрыть. Зовёт бар.</summary>
    public static void Sync()
    {
        if (!Program.CanReplace) return; // пробный запуск рядом с настоящим баром его обои не трогает
        if (!Settings.Current.Wallpaper) Quit();
        else if (!Signal(LookEvent)) Process.Start(new ProcessStartInfo(Environment.ProcessPath!, "--wallpaper") { UseShellExecute = false })?.Dispose();
    }

    public static void Quit() => Signal(QuitEvent);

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
