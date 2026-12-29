using System.Diagnostics;
using System.Security;
using System.Text;

namespace WindowsBar.Sys;

/// <summary>Задача планировщика «при входе в Windows». Программы из Run проводник запускает через полминуты и по очереди, бар ждал своей больше минуты.
/// Строка в Run остаётся: её видно в диспетчере задач, она и решает, включён ли автозапуск. Прав администратора не нужно.</summary>
static class LogonTask
{
    const string Name = "WindowsBar";

    /// <summary>Привести задачу к автозапуску. Медленно, звать из чужого потока.</summary>
    public static void Sync()
    {
        try
        {
            if (Demo.On || !Autostart.Mine) return; // в автозапуске другая копия бара, её задачу не трогаем
            var (code, now) = Run("/query", "/tn", Name, "/xml");
            if (code == 0 && now.Contains(SecurityElement.Escape(Environment.ProcessPath!)!, StringComparison.OrdinalIgnoreCase)) return;
            var file = Path.Combine(Settings.Folder, "logon-task.xml");
            Directory.CreateDirectory(Settings.Folder);
            File.WriteAllText(file, Text(), Encoding.Unicode);
            (code, now) = Run("/create", "/f", "/tn", Name, "/xml", file);
            File.Delete(file);
            if (code != 0) Log.Error(new InvalidOperationException("Задача при входе не создалась, остаётся обычный автозапуск: " + now.Trim()));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception) { Log.Error(e); }
    }

    public static void Remove()
    {
        try { Run("/delete", "/f", "/tn", Name); }
        catch (System.ComponentModel.Win32Exception e) { Log.Error(e); }
    }

    static (int Code, string Text) Run(params string[] args)
    {
        var start = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "schtasks.exe"), args) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
        using var p = Process.Start(start)!;
        var error = p.StandardError.ReadToEndAsync();
        var text = p.StandardOutput.ReadToEnd();
        p.WaitForExit();
        return (p.ExitCode, text + error.Result);
    }

    // Приоритет 5 - обычный: по умолчанию у задач он ниже, и диск им достаётся последним.
    static string Text()
    {
        string user = SecurityElement.Escape(Environment.UserDomainName + "\\" + Environment.UserName)!, exe = SecurityElement.Escape(Environment.ProcessPath!)!;
        return $"""
            <?xml version="1.0" encoding="UTF-16"?>
            <Task version="1.2" xmlns="http://schemas.microsoft.com/windows/2004/02/mit/task">
              <Triggers><LogonTrigger><Enabled>true</Enabled><UserId>{user}</UserId></LogonTrigger></Triggers>
              <Principals><Principal id="Author"><UserId>{user}</UserId><LogonType>InteractiveToken</LogonType><RunLevel>LeastPrivilege</RunLevel></Principal></Principals>
              <Settings>
                <MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy>
                <DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>
                <StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>
                <ExecutionTimeLimit>PT0S</ExecutionTimeLimit>
                <Priority>5</Priority>
              </Settings>
              <Actions Context="Author"><Exec><Command>{exe}</Command><Arguments>--autostart</Arguments></Exec></Actions>
            </Task>
            """;
    }
}
