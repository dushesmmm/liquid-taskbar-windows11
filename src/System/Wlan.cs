using System.Runtime.InteropServices;
using System.Security;
using System.Text;

namespace WindowsBar.Sys;

/// <param name="Profile">Имя сохранённой сети, пусто - пароля Windows не знает.</param>
sealed record WifiNetwork(string Name, string Hex, int Quality, int Auth, int Cipher, bool Connected, string Profile)
{
    public bool Known => Profile.Length > 0;
    public bool Free => Auth is 1 or 10;            // открытая, OWE
    public bool ByPassword => Auth is 4 or 7 or 9;  // WPA, WPA2, WPA3 с одним паролем. Остальное - с логином, как на работе
}

/// <summary>Список сетей Wi-Fi и подключение. Пароль сразу уходит в Windows, она хранит его зашифрованным.</summary>
sealed class Wlan : IDisposable
{
    [DllImport("wlanapi.dll")] static extern int WlanOpenHandle(int version, nint r, out int got, out nint handle);
    [DllImport("wlanapi.dll")] static extern int WlanCloseHandle(nint h, nint r);
    [DllImport("wlanapi.dll")] static extern int WlanEnumInterfaces(nint h, nint r, out nint list);
    [DllImport("wlanapi.dll")] static extern int WlanGetAvailableNetworkList(nint h, in Guid card, int flags, nint r, out nint list);
    [DllImport("wlanapi.dll")] static extern int WlanScan(nint h, in Guid card, nint ssid, nint data, nint r);
    [DllImport("wlanapi.dll")] static extern int WlanConnect(nint h, in Guid card, in Request request, nint r);
    [DllImport("wlanapi.dll")] static extern int WlanDisconnect(nint h, in Guid card, nint r);
    [DllImport("wlanapi.dll", CharSet = CharSet.Unicode)] static extern int WlanDeleteProfile(nint h, in Guid card, string name, nint r);
    [DllImport("wlanapi.dll", CharSet = CharSet.Unicode)] static extern int WlanGetProfile(nint h, in Guid card, string name, nint r, out nint xml, ref int flags, out int access);
    [DllImport("wlanapi.dll", CharSet = CharSet.Unicode)] static extern int WlanSetProfile(nint h, in Guid card, int flags, string xml, string? security, bool overwrite, nint r, out int reason);
    [DllImport("wlanapi.dll")] static extern int WlanRegisterNotification(nint h, int source, bool skipSame, Notify? cb, nint ctx, nint r, nint old);
    [DllImport("wlanapi.dll")] static extern void WlanFreeMemory(nint p);
    delegate void Notify(nint data, nint context);

    [StructLayout(LayoutKind.Sequential)]
    struct Request { public int Mode; public nint Profile, Ssid, Bssids; public int Kind, Flags; }

    const int AccessDenied = 5, UserProfile = 2;
    readonly nint handle;
    readonly Guid card;
    readonly Notify notify; // держим, иначе сборщик мусора уберёт
    readonly Action<string?, bool> changed;
    // Новый пароль ещё проверяется. Before - что было сохранено раньше, вернём, если не подойдёт.
    (string Name, string? Before, int Flags)? trial;
    bool closing;

    public bool HasCard { get; }

    /// <param name="changed">Имя сети и вышло ли подключиться, или null - просто обновился список. Из чужого потока.</param>
    public Wlan(Action<string?, bool> changed)
    {
        this.changed = changed;
        notify = OnNotify;
        if (WlanOpenHandle(2, 0, out _, out handle) != 0 || WlanEnumInterfaces(handle, 0, out var list) != 0) return;
        if (Marshal.ReadInt32(list) > 0) (HasCard, card) = (true, Marshal.PtrToStructure<Guid>(list + 8));
        WlanFreeMemory(list);
        WlanRegisterNotification(handle, 8 /* ACM */, false, notify, 0, 0, 0);
    }

    public void Scan() { if (HasCard) WlanScan(handle, card, 0, 0, 0); }

    /// <returns>null - Windows не разрешает смотреть список: выключен доступ к местоположению.</returns>
    public List<WifiNetwork>? List()
    {
        if (Demo.On) return Demo.Wifi.Select((n, i) => new WifiNetwork(n, i.ToString(), 95 - 18 * i, i == 3 ? 1 : 7, 4, i == 0, i < 2 ? n : "")).ToList();
        if (!HasCard) return [];
        var error = WlanGetAvailableNetworkList(handle, card, 0, 0, out var list);
        if (error == AccessDenied) return null;
        if (error != 0) return [];
        var all = new List<WifiNetwork>();
        const int size = 628;
        for (var i = 0; i < Marshal.ReadInt32(list); i++)
        {
            var p = list + 8 + i * size;
            var ssid = new byte[Math.Clamp(Marshal.ReadInt32(p + 512), 0, 32)];
            Marshal.Copy(p + 516, ssid, 0, ssid.Length);
            var name = Encoding.UTF8.GetString(ssid).Trim('\0');
            if (name.Trim().Length == 0) continue; // скрытая
            var flags = Marshal.ReadInt32(p + 620);
            all.Add(new(name, Convert.ToHexString(ssid), Marshal.ReadInt32(p + 604), Marshal.ReadInt32(p + 612), Marshal.ReadInt32(p + 616),
                (flags & 1) != 0, (flags & 2) != 0 ? Marshal.PtrToStringUni(p) ?? "" : ""));
        }
        WlanFreeMemory(list);
        // Одна сеть приходит дважды: сама по себе и сохранённая.
        return all.GroupBy(n => n.Hex).Select(g => g.OrderByDescending(n => n.Connected).ThenByDescending(n => n.Known).ThenByDescending(n => n.Quality).First())
            .OrderByDescending(n => n.Connected).ThenByDescending(n => n.Known).ThenByDescending(n => n.Quality).ToList();
    }

    public bool Connect(string profile)
    {
        var name = Marshal.StringToHGlobalUni(profile);
        var error = WlanConnect(handle, card, new() { Profile = name, Kind = 1 /* обычная точка доступа */ }, 0);
        Marshal.FreeHGlobal(name);
        return error == 0;
    }

    /// <summary>Сохранить сеть с паролем и подключиться. Не выйдет - сохранённое вернётся как было.</summary>
    public bool Join(WifiNetwork n, string? password)
    {
        string? before = null;
        var flags = 0;
        if (n.Known && WlanGetProfile(handle, card, n.Profile, 0, out var xml, ref flags, out _) == 0)
        {
            before = Marshal.PtrToStringUni(xml);
            WlanFreeMemory(xml);
        }
        var name = n.Known ? n.Profile : n.Name;
        var text = Describe(n, name, password);
        flags &= UserProfile;
        var error = WlanSetProfile(handle, card, flags, text, null, true, 0, out _);
        if (error == AccessDenied) error = WlanSetProfile(handle, card, flags = UserProfile, text, null, true, 0, out _);
        if (error != 0) return false;
        trial = (name, before, flags);
        if (Connect(name)) return true;
        Undo();
        return false;
    }

    static string Describe(WifiNetwork n, string name, string? password)
    {
        var auth = n.Auth switch { 4 => "WPAPSK", 7 => "WPA2PSK", 9 => "WPA3SAE", 10 => "OWE", _ => "open" };
        var cipher = n.Auth == 1 ? "none" : n.Cipher == 2 ? "TKIP" : "AES";
        var key = password == null ? "" : $"<sharedKey><keyType>{(password.Length == 64 ? "networkKey" : "passPhrase")}</keyType><protected>false</protected><keyMaterial>{SecurityElement.Escape(password)}</keyMaterial></sharedKey>";
        return $"""
            <?xml version="1.0"?><WLANProfile xmlns="http://www.microsoft.com/networking/WLAN/profile/v1"><name>{SecurityElement.Escape(name)}</name>
            <SSIDConfig><SSID><hex>{n.Hex}</hex></SSID></SSIDConfig><connectionType>ESS</connectionType><connectionMode>auto</connectionMode>
            <MSM><security><authEncryption><authentication>{auth}</authentication><encryption>{cipher}</encryption><useOneX>false</useOneX></authEncryption>{key}</security></MSM></WLANProfile>
            """;
    }

    void Undo()
    {
        if (trial is not var (name, before, flags)) return;
        trial = null;
        if (before == null) WlanDeleteProfile(handle, card, name, 0);
        else WlanSetProfile(handle, card, flags, before, null, true, 0, out _);
    }

    public void Disconnect() => WlanDisconnect(handle, card, 0);
    public void Forget(string profile) => WlanDeleteProfile(handle, card, profile, 0);

    void OnNotify(nint data, nint context)
    {
        var code = Marshal.ReadInt32(data + 4);
        if (code is 7 or 21) changed(null, true); // список обновился, отключились
        if (code != 10) return;                   // попытка кончилась
        var info = Marshal.ReadIntPtr(data + 32);
        var name = Marshal.PtrToStringUni(info + 4) ?? "";
        var ok = Marshal.ReadInt32(info + 560) == 0;
        // Из самого уведомления звать WLAN нельзя, повиснет.
        Task.Run(() =>
        {
            if (trial is { } t && t.Name == name) { if (ok) trial = null; else Undo(); }
            changed(name, ok);
            if (closing && trial == null) Free();
        });
    }

    int freed;
    void Free() { if (Interlocked.Exchange(ref freed, 1) == 0) WlanCloseHandle(handle, 0); }

    /// <summary>Если пароль ещё проверяется, ждём ответа: неподошедший надо убрать.</summary>
    public void Dispose()
    {
        closing = true;
        if (trial == null) Free();
    }
}
