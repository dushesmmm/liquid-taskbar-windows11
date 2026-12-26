using System.Diagnostics;
using System.Text;
using System.Text.Json;
using Microsoft.Win32;
using WindowsBar.Native;

namespace WindowsBar.Apps;

/// <summary>Первый запуск: берём закреплённое с родной панели. Её саму только читаем.</summary>
static class PinImport
{
    public static List<Pin> FromTaskbar()
    {
        var source = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            @"Microsoft\Internet Explorer\Quick Launch\User Pinned\TaskBar");
        if (!Directory.Exists(source)) return [];
        // Ярлыки копируем: если их открепят от родной панели, наши не пропадут.
        var own = Directory.CreateDirectory(Path.Combine(Settings.Folder, "pins")).FullName;
        var order = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\Taskband",
            "Favorites", null) as byte[] ?? [];
        return Directory.GetFiles(source, "*.lnk")
            .OrderBy(f => Position(order, Path.GetFileName(f)))
            .Select(f =>
            {
                var copy = Path.Combine(own, Path.GetFileName(f));
                File.Copy(f, copy, true);
                return FromLink(copy);
            }).ToList();
    }

    /// <summary>Закреплённое в родном «Пуске». Читаем штатной командой Windows, она ничего не меняет. Пара секунд, не в потоке окна.</summary>
    public static List<Pin> FromStart(IReadOnlyList<Pin> apps)
    {
        var file = Path.Combine(Path.GetTempPath(), $"windows-bar-start-{Environment.ProcessId}.json");
        try
        {
            using var p = Process.Start(new ProcessStartInfo("powershell.exe", ["-NoProfile", "-NonInteractive", "-Command", $"Export-StartLayout -Path '{file.Replace("'", "''")}'"]) { CreateNoWindow = true });
            if (p == null || !p.WaitForExit(20_000) || !File.Exists(file)) return [];
            using var doc = JsonDocument.Parse(File.ReadAllText(file));
            var pins = new List<Pin>();
            foreach (var item in doc.RootElement.GetProperty("pinnedList").EnumerateArray())
            {
                string? Text(string name) => item.TryGetProperty(name, out var v) ? v.GetString() : null;
                if ((Text("packagedAppId") ?? Text("desktopAppId")) is { } id)
                {
                    if (apps.FirstOrDefault(a => a.AppId == id) is { } app) pins.Add(app);
                }
                else if (Text("desktopAppLink") is { } link && Environment.ExpandEnvironmentVariables(link) is var path && File.Exists(path))
                {
                    var own = FromLink(path);
                    pins.Add(apps.FirstOrDefault(a => new AppIdentity(a.AppId, a.Exe).Matches(new(own.AppId, own.Exe))) ?? own);
                }
            }
            return pins.DistinctBy(x => x.Launch).ToList();
        }
        catch (Exception e) when (e is IOException or JsonException or KeyNotFoundException or System.ComponentModel.Win32Exception or UnauthorizedAccessException)
        {
            Log.Error(e);
            return [];
        }
        finally { try { File.Delete(file); } catch (IOException) { } }
    }

    static Pin FromLink(string link)
    {
        var id = Shell.FileProperty(link, PropertyKey.AppId);
        var exe = Shell.FileProperty(link, PropertyKey.LinkTarget);
        var name = Path.GetFileNameWithoutExtension(link);
        if (id == AppIdentity.ExplorerId) return new(T("Проводник"), AppIdentity.ExplorerPath, id, AppIdentity.ExplorerPath);
        return new(name, link, id, exe != null && Path.IsPathRooted(exe) ? exe : null);
    }

    static int Position(byte[] blob, string name)
    {
        var i = blob.AsSpan().IndexOf(Encoding.Unicode.GetBytes(name));
        return i < 0 ? int.MaxValue : i;
    }
}
