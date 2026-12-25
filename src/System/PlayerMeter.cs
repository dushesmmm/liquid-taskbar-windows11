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

    [ComImport, Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioSessionManager2
    {
        [PreserveSig] int GetAudioSessionControl(nint id, int flags, out nint o);
        [PreserveSig] int GetSimpleAudioVolume(nint id, int flags, out nint o);
        [PreserveSig] int GetSessionEnumerator(out IAudioSessionEnumerator sessions);
    }

    [ComImport, Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioSessionEnumerator
    {
        [PreserveSig] int GetCount(out int n);
        [PreserveSig] int GetSession(int i, [MarshalAs(UnmanagedType.IUnknown)] out object session);
    }

    [ComImport, Guid("BFB7FF88-7239-4FC9-8FA2-07C950BE9C6D"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioSessionControl2
    {
        [PreserveSig] int GetState(out int state);
        [PreserveSig] int GetDisplayName(out nint s);
        [PreserveSig] int SetDisplayName(nint s, nint ctx);
        [PreserveSig] int GetIconPath(out nint s);
        [PreserveSig] int SetIconPath(nint s, nint ctx);
        [PreserveSig] int GetGroupingParam(out Guid g);
        [PreserveSig] int SetGroupingParam(nint g, nint ctx);
        [PreserveSig] int RegisterAudioSessionNotification(nint n);
        [PreserveSig] int UnregisterAudioSessionNotification(nint n);
        [PreserveSig] int GetSessionIdentifier([MarshalAs(UnmanagedType.LPWStr)] out string? id);
    }

    [ComImport, Guid("C02216F6-8C67-4B5B-9D00-D008E73E0064"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioMeterInformation { [PreserveSig] int GetPeakValue(out float v); }
}
