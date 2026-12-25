using System.Runtime.InteropServices;

namespace WindowsBar.Native;

/// <summary>Выключение, перезагрузка, сон.</summary>
static class Power
{
    [DllImport("powrprof.dll")] static extern bool SetSuspendState(bool hibernate, bool force, bool noWake);

    // Засыпание держит вызов до пробуждения, поэтому в своём потоке.
    public static void Sleep() => Task.Run(() => SetSuspendState(false, false, false));
    public static void Restart() => Shell.Open("shutdown.exe", args: "/r /t 0");
    public static void Off() => Shell.Open("shutdown.exe", args: "/s /t 0");
}
