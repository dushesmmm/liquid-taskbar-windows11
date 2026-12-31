using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.Win32;

namespace WindowsBar.Sys;

/// <summary>Новые версии с GitHub. Спрашивает по кнопке или раз в день, если включили. Скачивает и ставит только по щелчку.</summary>
static class Updates
{
    public enum Stage { Idle, Asking, Latest, Found, Loading, Failed }

    const string Repo = "dushesmmm/liquid-taskbar-windows11", File = "LiquidTaskbarSetup.exe";
    public const string Page = $"https://github.com/{Repo}/releases/latest";
    public static string PageOf(Version v) => $"https://github.com/{Repo}/releases/tag/v{v.ToString(3)}";
    static readonly HttpClient http = Client();

    public static Stage Now { get; private set; }
    public static string Version { get; private set; } = "";
    public static int Percent { get; private set; }
    static string link = "", hash = "";

    /// <summary>Что-то сменилось. Зовётся из чужого потока.</summary>
    public static Action Changed = () => { };

    public static Version Own => typeof(Updates).Assembly.GetName().Version!;

    /// <summary>Бар стоит там, куда его положил установщик. Собранный руками сам себя не заменяет: вышло бы две копии.</summary>
    public static bool Installed
    {
        get
        {
            using var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Uninstall\LiquidTaskbar");
            return k?.GetValue("InstallLocation") is string at && string.Equals(Path.TrimEndingDirectorySeparator(at),
                Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory), StringComparison.OrdinalIgnoreCase);
        }
    }

    static HttpClient Client()
    {
        var c = new HttpClient { Timeout = TimeSpan.FromMinutes(10) };
        c.DefaultRequestHeaders.UserAgent.ParseAdd("LiquidTaskbar"); // без имени программы GitHub не отвечает
        return c;
    }

    static void Set(Stage s) { Now = s; Changed(); }

    public static async void Check()
    {
        if (Now is Stage.Asking or Stage.Loading) return;
        Set(Stage.Asking);
        try { Set(await Ask() ? Stage.Found : Stage.Latest); }
        catch (Exception e) when (Expected(e)) { Set(Stage.Failed); }
    }

    static bool Expected(Exception e) => e is HttpRequestException or TaskCanceledException or JsonException or KeyNotFoundException
        or InvalidOperationException or IOException or UnauthorizedAccessException or FormatException or System.ComponentModel.Win32Exception;

    static async Task<bool> Ask()
    {
        using var patience = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        using var doc = JsonDocument.Parse(await http.GetStringAsync($"https://api.github.com/repos/{Repo}/releases/latest", patience.Token).ConfigureAwait(false));
        var tag = doc.RootElement.GetProperty("tag_name").GetString()!.TrimStart('v');
        var fresh = System.Version.Parse(tag);
        if (new Version(fresh.Major, fresh.Minor, Math.Max(0, fresh.Build)) <= new Version(Own.Major, Own.Minor, Own.Build)) return false;
        var asset = doc.RootElement.GetProperty("assets").EnumerateArray().First(a => a.GetProperty("name").GetString() == File);
        var at = asset.GetProperty("browser_download_url").GetString()!;
        if (!at.StartsWith($"https://github.com/{Repo}/releases/download/", StringComparison.Ordinal)) throw new FormatException("чужая ссылка");
        // Сумму GitHub считает сам, когда принимает файл.
        var sum = asset.GetProperty("digest").GetString() ?? "";
        if (!sum.StartsWith("sha256:") || sum.Length != 71) throw new FormatException("нет контрольной суммы");
        (Version, link, hash) = (tag, at, sum[7..]);
        return true;
    }

    /// <summary>Скачать, сверить и отдать установщику. Он закроет этот бар, заменит файлы и запустит новый.</summary>
    public static async void Install()
    {
        if (Now != Stage.Found) return;
        Percent = 0;
        Set(Stage.Loading);
        try
        {
            var file = await Download();
            Process.Start(new ProcessStartInfo(file, "/silent /update") { UseShellExecute = false, WorkingDirectory = Path.GetTempPath() })?.Dispose();
        }
        catch (Exception e) when (Expected(e)) { Log.Error(e); Set(Stage.Failed); }
    }

    internal static async Task<string> Download()
    {
        // Папка каждый раз новая: подложить в неё файл заранее нельзя.
        var folder = Directory.CreateTempSubdirectory("LiquidTaskbar").FullName;
        var file = Path.Combine(folder, File);
        using (var answer = await http.GetAsync(link, HttpCompletionOption.ResponseHeadersRead).ConfigureAwait(false))
        {
            answer.EnsureSuccessStatusCode();
            var all = answer.Content.Headers.ContentLength ?? 0;
            await using var from = await answer.Content.ReadAsStreamAsync().ConfigureAwait(false);
            await using var to = System.IO.File.Create(file);
            var part = new byte[1 << 16];
            long done = 0;
            for (int n; (n = await from.ReadAsync(part).ConfigureAwait(false)) > 0;)
            {
                await to.WriteAsync(part.AsMemory(0, n)).ConfigureAwait(false);
                done += n;
                var now = all > 0 ? (int)(done * 100 / all) : 0;
                if (now / 5 != Percent / 5) { Percent = now; Changed(); }
            }
        }
        await using (var ready = System.IO.File.OpenRead(file))
            if (Convert.ToHexString(await SHA256.HashDataAsync(ready).ConfigureAwait(false)).Equals(hash, StringComparison.OrdinalIgnoreCase)) return file;
        Directory.Delete(folder, true);
        throw new IOException("контрольная сумма не сошлась");
    }
}
