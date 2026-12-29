using Microsoft.Win32;

namespace WindowsBar.Sys;

/// <summary>Запуск вместе с Windows: строка в разделе Run текущего пользователя.</summary>
static class Autostart
{
    const string Name = "WindowsBar", Run = @"Software\Microsoft\Windows\CurrentVersion\Run",
        Approved = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";

    static string Command => $"\"{Environment.ProcessPath}\" --autostart";

    /// <summary>Включён, и запускает именно этот файл.</summary>
    public static bool Mine
    {
        get
        {
            using var run = Registry.CurrentUser.OpenSubKey(Run);
            return On && string.Equals(run?.GetValue(Name) as string, Command, StringComparison.OrdinalIgnoreCase);
        }
    }

    public static bool On
    {
        get
        {
            using var run = Registry.CurrentUser.OpenSubKey(Run);
            using var approved = Registry.CurrentUser.OpenSubKey(Approved);
            var off = approved?.GetValue(Name) is byte[] { Length: > 0 } b && (b[0] & 1) == 1; // выключили в диспетчере задач
            return run?.GetValue(Name) is string && !off;
        }
        set
        {
            using var run = Registry.CurrentUser.CreateSubKey(Run);
            using var approved = Registry.CurrentUser.CreateSubKey(Approved);
            approved.DeleteValue(Name, false);
            if (value) run.SetValue(Name, Command);
            else run.DeleteValue(Name, false);
            Task.Run(value ? LogonTask.Sync : LogonTask.Remove);
        }
    }
}
