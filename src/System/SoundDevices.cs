using System.Runtime.InteropServices;
using Windows.Devices.Enumeration;
using Windows.Media.Devices;

namespace WindowsBar.Sys;

/// <summary>Колонки, наушники и микрофоны: список и переключение.</summary>
static class SoundDevices
{
    public static async Task<List<(string Name, string Id, bool Current)>> Read(bool microphones)
    {
        if (Demo.On) return Demo.Sound(microphones);
        var now = microphones ? MediaDevice.GetDefaultAudioCaptureId(AudioDeviceRole.Default) : MediaDevice.GetDefaultAudioRenderId(AudioDeviceRole.Default);
        return (await DeviceInformation.FindAllAsync(microphones ? DeviceClass.AudioCapture : DeviceClass.AudioRender)).Where(d => d.IsEnabled).Select(d => (d.Name, d.Id, d.Id == now)).ToList();
    }

    /// <summary>Открытого способа у Windows нет, этот не менялся с Windows 7. Не сработает - просто ничего не произойдёт.</summary>
    public static void Use(string id)
    {
        // \\?\SWD#MMDEVAPI#{0.0.0.00000000}.{...}#{...}
        var parts = id.Split('#');
        if (parts.Length < 3) return;
        try
        {
            var policy = (IPolicyConfig)new PolicyConfig();
            for (var role = 0; role < 3; role++) policy.SetDefaultEndpoint(parts[2], role);
            Marshal.ReleaseComObject(policy);
        }
        catch (Exception e) when (e is COMException or InvalidCastException) { Log.Error(e); }
    }

    [ComImport, Guid("870AF99C-171D-4F9E-AF0D-E63DF40C2BC9")] class PolicyConfig;

    [ComImport, Guid("F8679F50-850A-41CF-9C72-430F290290C8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IPolicyConfig
    {
        void Slot1(); void Slot2(); void Slot3(); void Slot4(); void Slot5();
        void Slot6(); void Slot7(); void Slot8(); void Slot9(); void Slot10();
        [PreserveSig] int SetDefaultEndpoint([MarshalAs(UnmanagedType.LPWStr)] string id, int role);
    }
}
