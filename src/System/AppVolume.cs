using System.Runtime.InteropServices;

namespace WindowsBar.Sys;

/// <summary>Громкость одной программы на текущем устройстве вывода: та же, что в микшере Windows. У браузера звук бывает в нескольких кусках, крутим все сразу.</summary>
sealed class AppVolume : ISongVolume
{
    public int Top => 100;
    readonly List<ISimpleAudioVolume> parts = [];
    int demo = 70;

    /// <param name="exe">Имя файла программы, например Spotify.exe.</param>
    /// <returns>null - программа ещё не звучала, крутить нечего.</returns>
    public static AppVolume? Of(string? exe)
    {
        if (Demo.On) return new();
        if (exe == null) return null;
        var found = new AppVolume();
        try { found.Find(exe); }
        catch (COMException) { } // звук отключили посреди запроса
        return found.parts.Count > 0 ? found : null;
    }

    void Find(string exe)
    {
        var all = (IMMDeviceEnumerator)new MMDeviceEnumerator();
        IMMDevice? device = null;
        object? manager = null;
        IAudioSessionEnumerator? sessions = null;
        try
        {
            if (all.GetDefaultAudioEndpoint(0, 1, out device) < 0 || device == null) return;
            if (device.Activate(typeof(IAudioSessionManager2).GUID, 23, 0, out manager) < 0) return;
            if (((IAudioSessionManager2)manager).GetSessionEnumerator(out sessions) < 0) return;
            sessions.GetCount(out var n);
            for (var i = 0; i < n; i++)
            {
                if (sessions.GetSession(i, out var o) < 0) continue;
                // В идентификаторе лежит путь: ...\Spotify.exe%b{...}
                if (((IAudioSessionControl2)o).GetSessionIdentifier(out var id) >= 0 && id?.Contains('\\' + exe + '%', StringComparison.OrdinalIgnoreCase) == true) parts.Add((ISimpleAudioVolume)o);
                else Marshal.ReleaseComObject(o);
            }
        }
        finally
        {
            foreach (var o in new object?[] { sessions, manager, device, all }) if (o != null) Marshal.ReleaseComObject(o);
        }
    }

    public int Level
    {
        get
        {
            if (Demo.On) return demo;
            var top = 0f;
            foreach (var p in parts) if (p.GetMute(out var off) >= 0 && !off && p.GetMasterVolume(out var v) >= 0) top = MathF.Max(top, v);
            return (int)MathF.Round(top * 100);
        }
    }

    public void Set(int level)
    {
        demo = level;
        var ctx = Guid.Empty;
        foreach (var p in parts)
        {
            p.SetMasterVolume(Math.Clamp(level, 0, 100) / 100f, ref ctx);
            if (level > 0) p.SetMute(false, ref ctx);
        }
    }

    public void Dispose()
    {
        foreach (var p in parts) Marshal.ReleaseComObject(p);
        parts.Clear();
    }
}
