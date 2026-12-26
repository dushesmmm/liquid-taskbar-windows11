using System.Runtime.InteropServices;

namespace WindowsBar.Native;

/// <summary>Место спрятанной родной панели отдать окнам, чтобы бар лежал поверх них. Включаем ей автоскрытие - обычную настройку Windows, потом возвращаем как было.</summary>
static class TaskbarSpace
{
    const uint GetState = 4, SetState = 10;
    const nint AutoHide = 1;
    [DllImport("shell32.dll")] static extern nint SHAppBarMessage(uint message, ref AppBar data);

    // Есть файл - настройку сменили мы, внутри прежнее значение.
    static string Record => Path.Combine(Settings.Folder, "taskbar-space.txt");

    public static bool Given => File.Exists(Record);

    static nint Tell(uint message, nint state = 0)
    {
        nint answer = 0;
        TrayWindow.Aside(() =>
        {
            var d = new AppBar { Size = Marshal.SizeOf<AppBar>(), Window = Taskbar.MainWindow, Extra = state };
            if (d.Window != 0) answer = SHAppBarMessage(message, ref d);
        });
        return answer;
    }

    /// <summary>Звать можно сколько угодно.</summary>
    public static void Give()
    {
        if (Given || Taskbar.MainWindow == 0) return;
        var before = Tell(GetState);
        // Сначала запись, потом дело, как и у самой панели.
        Directory.CreateDirectory(Settings.Folder);
        File.WriteAllText(Record, before.ToString());
        Tell(SetState, before | AutoHide);
    }

    public static void TakeBack()
    {
        if (!Given || Taskbar.MainWindow == 0) return;
        try
        {
            Tell(SetState, nint.TryParse(File.ReadAllText(Record), out var before) ? before : 0);
            File.Delete(Record);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Log.Error(e); }
    }
}
