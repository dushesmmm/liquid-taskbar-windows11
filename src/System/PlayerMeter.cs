using System.Runtime.InteropServices;

namespace WindowsBar.Sys;

/// <summary>Насколько громко прямо сейчас звучит музыка. Сам звук не читает, только уровень от Windows.</summary>
sealed class PlayerMeter
{
    const int RetryMs = 2000;
    IAudioMeterInformation? meter;
    long nextTry;

    bool all;

    /// <summary>0..1. У Spotify слушаем только его, у остальных - всё устройство: вкладку браузера отдельно не найти.</summary>
    public float Level(bool spotify)
    {
        if (Demo.On) return Demo.Level;
        if (all == spotify) (all, nextTry) = (!spotify, 0);
        if (Environment.TickCount64 >= nextTry)
        {
            // Перезапуск Spotify или смена наушников меняют источник, поэтому ищем заново.
            nextTry = Environment.TickCount64 + RetryMs;
            Drop();
            try { meter = Find(all); }
            catch (COMException) { meter = null; }
        }
        return meter != null && meter.GetPeakValue(out var v) >= 0 ? v : 0;
    }

    public void Drop()
    {
        if (meter != null) Marshal.ReleaseComObject(meter);
        meter = null;
    }

    static IAudioMeterInformation? Find(bool whole)
    {
        var all = (IMMDeviceEnumerator)new MMDeviceEnumerator();
        IMMDevice? device = null;
        object? manager = null;
        IAudioSessionEnumerator? sessions = null;
        try
        {
            if (all.GetDefaultAudioEndpoint(0, 1, out device) < 0 || device == null) return null;
            if (whole) return device.Activate(typeof(IAudioMeterInformation).GUID, 23, 0, out var o0) < 0 ? null : (IAudioMeterInformation)o0;
            if (device.Activate(typeof(IAudioSessionManager2).GUID, 23, 0, out manager) < 0) return null;
            if (((IAudioSessionManager2)manager).GetSessionEnumerator(out sessions) < 0) return null;
            sessions.GetCount(out var n);
            IAudioMeterInformation? best = null;
            for (var i = 0; i < n; i++)
            {
                if (sessions.GetSession(i, out var o) < 0) continue;
                // Идентификатор содержит путь к exe, процесс открывать не нужно.
                if (((IAudioSessionControl2)o).GetSessionIdentifier(out var id) >= 0 && id?.Contains("Spotify", StringComparison.OrdinalIgnoreCase) == true
                    && ((IAudioSessionControl2)o).GetState(out var state) >= 0 && (best == null || state == 1 /* активна */))
                {
                    if (best != null) Marshal.ReleaseComObject(best);
                    best = (IAudioMeterInformation)o;
                }
                else Marshal.ReleaseComObject(o);
            }
            return best;
        }
        finally
        {
            foreach (var o in new object?[] { sessions, manager, device, all }) if (o != null) Marshal.ReleaseComObject(o);
        }
    }

    [ComImport, Guid("C02216F6-8C67-4B5B-9D00-D008E73E0064"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioMeterInformation { [PreserveSig] int GetPeakValue(out float v); }
}
