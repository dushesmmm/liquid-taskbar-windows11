using Microsoft.Win32;

namespace WindowsBar.Sys;

/// <summary>Запуск вместе с Windows: строка в разделе Run текущего пользователя.</summary>
static class Autostart
{
    const string Name = "WindowsBar", Run = @"Software\Microsoft\Windows\CurrentVersion\Run",
        Approved = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";

    static string Command => $"\"{Environment.ProcessPath}\" --autostart";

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
        }
    }
}
