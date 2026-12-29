using System.Diagnostics;

namespace WindowsBar;

/// <summary>Перезапуск бара самим собой, когда Windows перестала показывать его картинку, например после сброса видеодрайвера.</summary>
static class Again
{
    const string Flag = "--again";
    const int Settle = 30_000; // чаще не перезапускаемся: если и новому не рисуется, дело не в нас

    public static bool Start(string[] args)
    {
        using var me = Process.GetCurrentProcess();
        if ((DateTime.Now - me.StartTime).TotalMilliseconds < Settle) return false;
        var at = Array.IndexOf(args, Flag);
        var same = at < 0 ? args : [.. args[..at], .. args[Math.Min(args.Length, at + 2)..]];
        var start = new ProcessStartInfo(Environment.ProcessPath!) { UseShellExecute = false, WorkingDirectory = AppContext.BaseDirectory };
        foreach (var a in same.Where(a => a != "--autostart")) start.ArgumentList.Add(a);
        start.ArgumentList.Add(Flag);
        start.ArgumentList.Add(me.Id.ToString());
        Process.Start(start)?.Dispose();
        return true;
    }

    /// <summary>Новый ждёт, пока старый вернёт панель и выйдет.</summary>
    public static void Wait(string[] args)
    {
        if (Array.IndexOf(args, Flag) is not (>= 0 and var at) || at + 1 >= args.Length || !int.TryParse(args[at + 1], out var pid)) return;
        try
        {
            using var old = Process.GetProcessById(pid);
            old.WaitForExit(10_000);
        }
        catch (ArgumentException) { } // уже вышел
    }
}
