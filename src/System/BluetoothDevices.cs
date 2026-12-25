using System.Runtime.InteropServices;
using Windows.Devices.Enumeration;

namespace WindowsBar.Sys;

sealed record BluetoothItem(DeviceInformation Info, string Name, ulong Address, bool Paired, bool Connected, bool LowEnergy);

/// <summary>Устройства Bluetooth: сопряжённые и те, что сейчас рядом. Ищет, пока не закрыли.</summary>
sealed class BluetoothDevices : IDisposable
{
    const string Connected = "System.Devices.Aep.IsConnected", Paired = "System.Devices.Aep.IsPaired";
    const string Query = "(System.Devices.Aep.ProtocolId:=\"{e0cbf06c-cd8b-4647-bb8a-263b43f0f974}\" OR System.Devices.Aep.ProtocolId:=\"{bb7bb05e-5972-42b5-94fc-76eaa7084d49}\")";
    readonly Dictionary<string, DeviceInformation> found = [];
    readonly DeviceWatcher watcher;

    public BluetoothDevices(Action changed)
    {
        watcher = DeviceInformation.CreateWatcher(Query, [Connected, Paired], DeviceInformationKind.AssociationEndpoint);
        watcher.Added += (_, d) => { lock (found) found[d.Id] = d; changed(); };
        watcher.Updated += (_, u) => { lock (found) if (found.TryGetValue(u.Id, out var d)) d.Update(u); changed(); };
        watcher.Removed += (_, u) => { lock (found) found.Remove(u.Id); changed(); };
        watcher.Start();
    }

    public List<BluetoothItem> List()
    {
        lock (found)
            return found.Values.Where(d => d.Name.Trim().Length > 0)
                .Select(d => new BluetoothItem(d, d.Name, AddressOf(d.Id), d.Pairing.IsPaired, Is(d, Connected), d.Id.StartsWith("BluetoothLE")))
                .GroupBy(d => d.Address) // обычный и LE одного устройства
                .Select(g => g.OrderByDescending(d => d.Connected).ThenByDescending(d => d.Paired).ThenBy(d => d.LowEnergy).First())
                .OrderByDescending(d => d.Connected).ThenByDescending(d => d.Paired).ThenBy(d => d.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
    }

    static bool Is(DeviceInformation d, string property) => d.Properties.TryGetValue(property, out var v) && v is true;

    // Bluetooth#Bluetooth<свой адрес>-<адрес устройства>
    static ulong AddressOf(string id) => ulong.TryParse(id[(id.LastIndexOf('-') + 1)..].Replace(":", ""), System.Globalization.NumberStyles.HexNumber, null, out var a) ? a : 0;

    /// <param name="confirm">Показать код и спросить, совпадает ли он на устройстве.</param>
    /// <param name="show">Код, который надо набрать на устройстве.</param>
    public static async Task<bool> Pair(BluetoothItem d, Func<string, Task<bool>> confirm, Action<string> show)
    {
        var pairing = d.Info.Pairing.Custom;
        pairing.PairingRequested += async (_, e) =>
        {
            using var wait = e.GetDeferral();
            if (e.PairingKind == DevicePairingKinds.ConfirmPinMatch && !await confirm(e.Pin)) return;
            if (e.PairingKind == DevicePairingKinds.DisplayPin) show(e.Pin);
            e.Accept();
        };
        var r = await pairing.PairAsync(DevicePairingKinds.ConfirmOnly | DevicePairingKinds.DisplayPin | DevicePairingKinds.ConfirmPinMatch);
        return r.Status is DevicePairingResultStatus.Paired or DevicePairingResultStatus.AlreadyPaired;
    }

    public static async Task Forget(BluetoothItem d) => await d.Info.Pairing.UnpairAsync();

    [DllImport("bthprops.cpl")] static extern nint BluetoothFindFirstRadio(in int size, out nint radio);
    [DllImport("bthprops.cpl")] static extern bool BluetoothFindRadioClose(nint find);
    [DllImport("kernel32.dll")] static extern bool DeviceIoControl(nint h, uint code, in ulong data, int size, nint output, int outSize, out int got, nint overlapped);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(nint h);

    /// <summary>Для LE у Windows такого способа нет.</summary>
    public static bool Disconnect(ulong address)
    {
        var find = BluetoothFindFirstRadio(4, out var radio);
        if (find == 0) return false;
        var ok = DeviceIoControl(radio, 0x41000C /* IOCTL_BTH_DISCONNECT_DEVICE */, address, 8, 0, 0, out _, 0);
        CloseHandle(radio);
        BluetoothFindRadioClose(find);
        return ok;
    }

    public void Dispose()
    {
        if (watcher.Status is DeviceWatcherStatus.Started or DeviceWatcherStatus.EnumerationCompleted) watcher.Stop();
    }
}
