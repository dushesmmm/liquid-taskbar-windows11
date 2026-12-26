using Windows.Networking.Connectivity;

namespace WindowsBar.Sys;

/// <summary>Чем подключены к сети. Спрашивает Windows, сам в сеть не ходит.</summary>
sealed class Network
{
    const string Wired = "\uE839", Off = "\uEB55";
    static readonly string[] Wifi = ["\uE871", "\uE872", "\uE873", "\uE874", "\uE701"];

    // Ответ идёт 15-30 мс, поэтому спрашиваем в стороне, а бар берёт готовое.
    static readonly Lazy<Task<(string, string, string)>> First = new(() => Task.Run(Ask));
    readonly Action changed; // зовётся из чужого потока
    readonly object gate = new();
    (string Glyph, string Kind, string Name)? now;
    bool busy, again;

    /// <summary>Спросить заранее, пока создаётся графика.</summary>
    public static void Warm() => _ = First.Value;

    public Network(Action changed)
    {
        this.changed = changed;
        Task.Run(() => NetworkInformation.NetworkStatusChanged += _ => Refresh());
    }

    /// <summary>Переспросить. Если что-то изменилось, позовёт changed.</summary>
    public void Refresh()
    {
        lock (gate)
        {
            if (busy) { again = true; return; }
            busy = true;
        }
        Task.Run(() =>
        {
            while (true)
            {
                var fresh = Ask();
                bool news, more;
                lock (gate)
                {
                    news = fresh != (now ?? First.Value.Result);
                    now = fresh;
                    busy = more = again;
                    again = false;
                }
                if (news) changed();
                if (!more) return;
            }
        });
    }

    public static string Nothing => T("Не подключено");

    public string Glyph() => Now().Glyph;

    /// <param name="quality">Уровень от 0 до 100.</param>
    public static string Bars(int quality) => Wifi[quality switch { >= 80 => 4, >= 60 => 3, >= 40 => 2, >= 20 => 1, _ => 0 }];

    /// <summary>Полный веер, который бледно виден под слабым сигналом: сам значок на две полоски слишком мелкий.</summary>
    public static string? Ghost(string glyph) => Array.IndexOf(Wifi, glyph) is >= 0 and < 4 ? Wifi[4] : null;

    /// <summary>Значок, чем подключены, имя сети.</summary>
    public (string Glyph, string Kind, string Name) Now()
    {
        lock (gate) if (now is { } n) return n;
        return First.Value.Result;
    }

    static (string Glyph, string Kind, string Name) Ask()
    {
        if (Demo.On) return (Wifi[4], "Wi-Fi", Demo.Wifi[0]);
        try
        {
            var p = NetworkInformation.GetInternetConnectionProfile();
            if (p == null) return (Off, T("Сеть"), Nothing);
            // VPN подменяет собой настоящее подключение: ищем то, поверх которого он работает.
            const int ethernet = 6, wifi = 71;
            if (p.NetworkAdapter?.IanaInterfaceType is not (ethernet or wifi))
                p = NetworkInformation.GetConnectionProfiles().FirstOrDefault(x => x.IsWlanConnectionProfile && x.GetNetworkConnectivityLevel() != NetworkConnectivityLevel.None) ?? p;
            return p.IsWlanConnectionProfile
                ? (Wifi[Math.Clamp((int)(p.GetSignalBars() ?? 4), 0, 4)], "Wi-Fi", p.ProfileName)
                : (Wired, T("Кабель"), T("Подключён"));
        }
        catch (Exception e) when (e is System.Runtime.InteropServices.COMException or UnauthorizedAccessException) { return (Off, T("Сеть"), Nothing); }
    }
}
