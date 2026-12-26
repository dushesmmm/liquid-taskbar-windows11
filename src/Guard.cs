using System.Diagnostics;
using System.Runtime.InteropServices;
using WindowsBar.Bar;
using WindowsBar.Native;

namespace WindowsBar;

/// <summary>Сторож: отдельный процесс, который ждёт конца бара и возвращает родную панель. Без живого сторожа бар её не прячет.</summary>
static class Guard
{
    const int CheckMs = 2000, HungChecks = 3;
    [DllImport("user32.dll")] static extern nint SendMessageTimeoutW(nint h, uint msg, nint w, nint l, uint flags, uint ms, out nint result);

    // IsHungAppWindow не годится: остановленный процесс, который ждал сообщений, она зависшим не считает.
    static bool Answers(nint host) => SendMessageTimeoutW(host, 0 /* NULL */, 0, 0, 0, 1000, out _) != 0;

    static string NameFor(int pid) => $@"Local\WindowsBarGuard-{pid}";
    static readonly string Mine = NameFor(Environment.ProcessId);
    static long started = long.MinValue / 2;

    public static bool Alive
    {
        get
        {
            if (!Mutex.TryOpenExisting(Mine, out var m)) return false;
            m.Dispose();
            return true;
        }
    }

    /// <summary>Запустить, если его ещё нет. false - запускали только что, ждём.</summary>
    public static void Start()
    {
        if (Environment.TickCount64 - started < 5000) return;
        started = Environment.TickCount64;
        // Имя у файла другое, чтобы команда «закрыть все WindowsBar.exe» не унесла и сторожа.
        var exe = Path.Combine(AppContext.BaseDirectory, "WindowsBarGuard.exe");
        Run(File.Exists(exe) ? exe : Environment.ProcessPath!, "--guard", Environment.ProcessId);
    }

    static void Run(string exe, string mode, int pid) =>
        Process.Start(new ProcessStartInfo(exe, $"{mode} {pid}") { UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = AppContext.BaseDirectory })?.Dispose();

    /// <summary>Первый запуск только запускает второй и выходит: так сторож не ребёнок бара, и «завершить дерево процессов» его не заденет.</summary>
    public static void Launch(int pid) => Run(Environment.ProcessPath!, "--guard-stay", pid);

    public static void Stay(int pid)
    {
        using var mutex = new Mutex(true, NameFor(pid), out var first);
        if (!first) return;
        try
        {
            using var bar = Process.GetProcessById(pid);
            for (var hung = 0; !bar.WaitForExit(CheckMs);)
            {
                // Завис - панель нужна уже сейчас. Оживёт - сам спрячет её снова.
                var host = Win32.FindWindowW(Window.ClassName, BarHost.Title);
                hung = host != 0 && !Answers(host) ? hung + 1 : 0;
                if (hung == HungChecks && Taskbar.Hidden) Taskbar.Show();
            }
        }
        catch (ArgumentException) { } // бар закрылся раньше, чем мы встали
        if (Win32.FindWindowW(Window.ClassName, BarHost.Title) != 0) return; // уже работает новый бар, у него свой сторож
        Settings.Load(); // пока ждали, яркость могли поменять
        Sys.Dimmer.Reset();
        if (!Taskbar.Hidden) return; // бар вышел сам и всё вернул
        Peek.Reset();
        Taskbar.Restore();
        Reserve.Forget();
        Thread.Sleep(700);
        Taskbar.Show(); // проводник мог не ответить сразу
    }
}
