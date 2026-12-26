using System.Diagnostics;
using WindowsBar.Native;

namespace WindowsBar.Apps;

/// <summary>Чьё это окно. По ид и пути окна собираются в одну программу.</summary>
sealed record AppIdentity(string? AppId, string? Exe)
{
    public const string ExplorerId = "Microsoft.Windows.Explorer";
    public static readonly string ExplorerPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe");

    public static AppIdentity Of(nint hwnd)
    {
        var (exe, processId) = Shell.ProcessOf(hwnd);
        return new(Shell.WindowAppId(hwnd) ?? processId, exe);
    }

    // Ид важнее пути: второй профиль Chrome - тот же exe, но другая программа.
    public bool Matches(AppIdentity other) =>
        AppId != null && other.AppId != null && !IsExplorer
            ? AppId.Equals(other.AppId, StringComparison.OrdinalIgnoreCase)
            : Exe != null && Exe.Equals(other.Exe, StringComparison.OrdinalIgnoreCase);

    public bool IsExplorer => ExplorerPath.Equals(Exe, StringComparison.OrdinalIgnoreCase);
    public bool IsSpotify => Exe != null && Path.GetFileName(Exe).Equals("Spotify.exe", StringComparison.OrdinalIgnoreCase);
    // Сайты, поставленные через Chrome, живут в том же exe, но значок у них свой.
    public bool IsChrome => AppId?.Contains("_crx_") != true
        && (AppId == "Chrome" || (Exe != null && Path.GetFileName(Exe).Equals("chrome.exe", StringComparison.OrdinalIgnoreCase)));
    /// <summary>Приложение из магазина ещё не назвалось, надо спросить позже.</summary>
    public bool Unready => AppId == null && (Exe == null || Exe.EndsWith("ApplicationFrameHost.exe", StringComparison.OrdinalIgnoreCase));

    public bool IsPackaged => AppId?.Contains('!') == true;

    public Pin ToPin(string windowTitle)
    {
        var launch = IsPackaged ? @"shell:AppsFolder\" + AppId : Exe ?? "";
        return new(IsPackaged ? windowTitle : Describe() ?? windowTitle, launch, AppId, Exe);
    }

    string? Describe()
    {
        if (Exe == null) return null;
        if (IsExplorer) return T("Проводник");
        try
        {
            var d = FileVersionInfo.GetVersionInfo(Exe).FileDescription;
            return string.IsNullOrWhiteSpace(d) ? Path.GetFileNameWithoutExtension(Exe) : d;
        }
        catch (FileNotFoundException) { return null; }
    }
}
