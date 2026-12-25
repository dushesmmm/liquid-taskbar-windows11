namespace WindowsBar;

/// <summary>Только ошибки, только локально: %LOCALAPPDATA%\WindowsBar\errors.log.</summary>
static class Log
{
    static string Dir => Settings.Folder;
    static int written;

    public static void Error(Exception e)
    {
        if (written++ > 50) return; // повторяющаяся ошибка не должна забить диск
        try
        {
            Directory.CreateDirectory(Dir);
            File.AppendAllText(Path.Combine(Dir, "errors.log"), $"{DateTime.Now:s} {e}\n");
        }
        catch (IOException) { }
    }
}
