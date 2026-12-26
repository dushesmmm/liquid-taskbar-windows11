using System.Diagnostics;
using System.Net.NetworkInformation;

namespace WindowsBar.Sys;

/// <summary>Скорость сети за последнюю минуту. Берёт счётчики Windows, какие программы качают - не знает.</summary>
sealed class Traffic
{
    public const int Length = 60;
    readonly float[] down = new float[Length], up = new float[Length]; // байт в секунду, новое в конце
    NetworkInterface? card;
    volatile bool stale = true;
    long lastDown, lastUp, lastTime;

    public ReadOnlySpan<float> Down => down;
    public ReadOnlySpan<float> Up => up;

    int demoSecond;

    public Traffic()
    {
        NetworkChange.NetworkAddressChanged += (_, _) => stale = true;
        if (Demo.On) for (var i = 0; i < Length; i++) Update();
    }

    /// <summary>Раз в секунду.</summary>
    public void Update()
    {
        if (Demo.On) { var v = Demo.Speed(demoSecond++); Push(down, v.Down); Push(up, v.Up); return; }
        try
        {
            if (stale) { stale = false; card = Find(); lastTime = 0; }
            var s = card?.GetIPStatistics();
            var now = Stopwatch.GetTimestamp();
            float d = 0, u = 0;
            if (s != null && lastTime != 0)
            {
                var seconds = (float)Stopwatch.GetElapsedTime(lastTime, now).TotalSeconds;
                (d, u) = (Math.Max(0, s.BytesReceived - lastDown) / seconds, Math.Max(0, s.BytesSent - lastUp) / seconds);
            }
            if (s != null) (lastDown, lastUp, lastTime) = (s.BytesReceived, s.BytesSent, now);
            Push(down, d);
            Push(up, u);
        }
        catch (NetworkInformationException) { stale = true; }
    }

    // Настоящая карта, а не VPN: через неё идёт и он.
    static NetworkInterface? Find() => NetworkInterface.GetAllNetworkInterfaces()
        .Where(n => n.OperationalStatus == OperationalStatus.Up && n.NetworkInterfaceType is NetworkInterfaceType.Wireless80211 or NetworkInterfaceType.Ethernet
            && n.GetIPProperties().GatewayAddresses.Count > 0)
        .OrderByDescending(n => n.NetworkInterfaceType == NetworkInterfaceType.Wireless80211).ThenByDescending(n => n.GetIPStatistics().BytesReceived).FirstOrDefault();

    static void Push(float[] a, float v)
    {
        Array.Copy(a, 1, a, 0, Length - 1);
        a[^1] = v;
    }

    public static string Text(float bytes) => bytes switch
    {
        >= 1024 * 1024 => T("{0:0.0} МБ/с", bytes / 1024 / 1024),
        >= 1024 => T("{0:0} КБ/с", bytes / 1024),
        _ => T("{0:0} Б/с", bytes),
    };
}
