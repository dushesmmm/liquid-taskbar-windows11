using System.Runtime.InteropServices;

namespace WindowsBar.Sys;

/// <summary>Подключить колонку или наушники. Windows умеет звать только звуковые устройства, остальные подключаются сами.</summary>
static class BluetoothAudio
{
    static readonly Guid Set = new("7FA06C40-B8F6-4C7E-8556-E8C33A12E54D"); // KSPROPSETID_BtAudio

    [StructLayout(LayoutKind.Sequential)] struct Property { public Guid Set; public int Id, Flags; }

    /// <returns>false - у устройства нет звука.</returns>
    public static bool Connect(ulong address)
    {
        var mac = address.ToString("x12");
        var all = (IMMDeviceEnumerator)new MMDeviceEnumerator();
        var any = false;
        try
        {
            if (all.EnumAudioEndpoints(2 /* и вывод, и микрофоны */, 0xF, out var p) < 0) return false;
            var list = (IMMDeviceCollection)Marshal.GetObjectForIUnknown(p);
            Marshal.Release(p);
            list.GetCount(out var count);
            for (var i = 0; i < count; i++)
            {
                if (list.Item(i, out var end) < 0 || end == null || end.Activate(typeof(IDeviceTopology).GUID, 23, 0, out var o) < 0) continue;
                if (((IDeviceTopology)o).GetConnector(0, out var plug) < 0 || plug == null || plug.GetDeviceIdConnectedTo(out var id) < 0) continue;
                if (id == null || !id.Contains(mac, StringComparison.OrdinalIgnoreCase)) continue;
                if (all.GetDevice(id, out var device) < 0 || device == null || device.Activate(typeof(IKsControl).GUID, 23, 0, out var ks) < 0) continue;
                any |= ((IKsControl)ks).KsProperty(new Property { Set = Set, Id = 0 /* RECONNECT */, Flags = 1 }, Marshal.SizeOf<Property>(), 0, 0, out _) >= 0;
            }
        }
        catch (Exception e) when (e is COMException or InvalidCastException) { Log.Error(e); }
        return any;
    }

    [ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDeviceCollection
    {
        [PreserveSig] int GetCount(out int count);
        [PreserveSig] int Item(int i, out IMMDevice? device);
    }

    [ComImport, Guid("2A07407E-6497-4A18-9787-32F79BD0D98F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IDeviceTopology
    {
        [PreserveSig] int GetConnectorCount(out int count);
        [PreserveSig] int GetConnector(int i, out IConnector? connector);
    }

    [ComImport, Guid("9C2C4058-23F5-41DE-877A-DF3AF236A09E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IConnector
    {
        void Slot1(); void Slot2(); void Slot3(); void Slot4(); void Slot5(); void Slot6(); void Slot7();
        [PreserveSig] int GetDeviceIdConnectedTo([MarshalAs(UnmanagedType.LPWStr)] out string? id);
    }

    [ComImport, Guid("28F54685-06FD-11D2-B27A-00A0C9223196"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IKsControl
    {
        [PreserveSig] int KsProperty(in Property p, int size, nint data, int dataSize, out int got);
    }
}
