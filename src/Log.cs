namespace WindowsBar;

/// <summary>Только ошибки, только локально: %LOCALAPPDATA%\WindowsBar\errors.log.</summary>
static class Log
{
    static string Dir => Settings.Folder;
    static int written, notes;

    /// <summary>Почему бар спрятался или вернулся: bar.log рядом. Названий окон не пишем.</summary>
    public static void Note(string text)
    {
        if (notes++ > 500) return;
        try
        {
            var file = Path.Combine(Dir, "bar.log");
            Directory.CreateDirectory(Dir);
            if (File.Exists(file) && new FileInfo(file).Length > 200_000) File.Delete(file);
            File.AppendAllText(file, $"{DateTime.Now:s} {text}\n");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }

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
