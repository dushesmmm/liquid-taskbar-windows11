using System.Runtime.InteropServices;

namespace WindowsBar.Sys;

/// <summary>Громкость текущего устройства вывода (Core Audio).</summary>
sealed class Volume
{
    readonly Action changed; // зовётся из чужого потока
    readonly Callback callback;
    IAudioEndpointVolume? endpoint;
    IMMDeviceEnumerator? all; // держим: создавать его заново стоит 4 мс, а зовут каждые две секунды
    string device = "";

    public Volume(Action changed)
    {
        this.changed = changed;
        callback = new(changed);
        Reconnect();
    }

    public bool Available => endpoint != null;
    public int Level { get { var v = 0f; return endpoint?.GetMasterVolumeLevelScalar(out v) >= 0 ? (int)MathF.Round(v * 100) : 0; } }
    public bool Muted { get { var m = false; return endpoint?.GetMute(out m) >= 0 && m; } }

    public string Icon => Muted || !Available || Level == 0 ? "\uE74F" : Level < 34 ? "\uE993" : Level < 67 ? "\uE994" : "\uE995";

    public void Set(int level)
    {
        var ctx = Guid.Empty;
        endpoint?.SetMasterVolumeLevelScalar(Math.Clamp(level, 0, 100) / 100f, ref ctx);
        if (level > 0 && Muted) endpoint?.SetMute(false, ref ctx);
    }

    public void Change(int delta)
    {
        if (endpoint == null) return;
        var ctx = Guid.Empty;
        endpoint.SetMasterVolumeLevelScalar(Math.Clamp(Level + delta, 0, 100) / 100f, ref ctx);
        if (delta > 0 && Muted) endpoint.SetMute(false, ref ctx);
    }

    public void ToggleMute()
    {
        var ctx = Guid.Empty;
        endpoint?.SetMute(!Muted, ref ctx);
    }

    /// <summary>Наушники подключили или отключили: переходим на новое устройство.</summary>
    public void Reconnect()
    {
        all ??= (IMMDeviceEnumerator)new MMDeviceEnumerator();
        IMMDevice? found = null;
        try
        {
            if (all.GetDefaultAudioEndpoint(0, 1, out found) < 0 || found == null)
            {
                Drop();
                Marshal.ReleaseComObject(all); // служба звука могла перезапуститься
                all = null;
                return;
            }
            found.GetId(out var id);
            if (id == device) return;
            Drop();
            if (found.Activate(typeof(IAudioEndpointVolume).GUID, 23, 0, out var o) < 0) return;
            endpoint = (IAudioEndpointVolume)o;
            endpoint.RegisterControlChangeNotify(callback);
            device = id;
            changed();
        }
        finally
        {
            if (found != null) Marshal.ReleaseComObject(found);
        }
    }

    void Drop()
    {
        if (endpoint == null) return;
        endpoint.UnregisterControlChangeNotify(callback);
        Marshal.ReleaseComObject(endpoint);
        (endpoint, device) = (null, "");
        changed();
    }

    sealed class Callback(Action changed) : IAudioEndpointVolumeCallback
    {
        public int OnNotify(nint data) { changed(); return 0; }
    }
}
