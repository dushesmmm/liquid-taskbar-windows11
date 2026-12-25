using System.Runtime.InteropServices;

namespace WindowsBar.Sys;

/// <summary>Глушит микрофон для всех программ сразу. Для звонков в Windows может быть выбран другой, поэтому глушим оба.</summary>
static class Microphone
{
    /// <summary>null - микрофона нет.</summary>
    public static bool? Muted
    {
        get
        {
            bool? result = null;
            Each(v => { if (v.GetMute(out var m) >= 0) result = (result ?? true) && m; });
            return result;
        }
    }

    public static void Mute(bool on)
    {
        var ctx = Guid.Empty;
        Each(v => v.SetMute(on, ref ctx));
    }

    static void Each(Action<IAudioEndpointVolume> act)
    {
        var all = (IMMDeviceEnumerator)new MMDeviceEnumerator();
        try
        {
            foreach (var role in new[] { 0, 2 }) // обычный и для звонков
            {
                if (all.GetDefaultAudioEndpoint(1 /* CAPTURE */, role, out var device) < 0 || device == null) continue;
                if (device.Activate(typeof(IAudioEndpointVolume).GUID, 23, 0, out var o) >= 0)
                {
                    act((IAudioEndpointVolume)o);
                    Marshal.ReleaseComObject(o);
                }
                Marshal.ReleaseComObject(device);
            }
        }
        finally { Marshal.ReleaseComObject(all); }
    }
}
