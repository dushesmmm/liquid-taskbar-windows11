using System.Security.Cryptography;
using System.Text;

namespace WindowsBar.Sys;

/// <summary>Обложки, которые уже приходили: файл на альбом в папке настроек. Spotify отдаёт их через раз, а нужны они всегда. Наружу не уходит.</summary>
static class CoverStore
{
    const int Most = 300;
    static string Folder => Path.Combine(Settings.Folder, "covers");

    // Названия альбомов в именах файлов не светим, да и знаки в них бывают любые.
    static string FileOf(string album) => Path.Combine(Folder, Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(album)))[..24]);

    public static byte[]? Load(string album)
    {
        try { return File.Exists(FileOf(album)) ? File.ReadAllBytes(FileOf(album)) : null; }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return null; }
    }

    public static void Save(string album, byte[] picture)
    {
        try
        {
            var file = FileOf(album);
            if (File.Exists(file)) return;
            Directory.CreateDirectory(Folder);
            // Бар и обои пишут одну и ту же картинку: кто успел, тот и прав.
            var draft = file + "." + Environment.ProcessId;
            File.WriteAllBytes(draft, picture);
            File.Move(draft, file, true);
            foreach (var old in new DirectoryInfo(Folder).GetFiles().OrderByDescending(f => f.LastWriteTimeUtc).Skip(Most)) old.Delete();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { } // не сохранили - придёт ещё раз
    }
}
