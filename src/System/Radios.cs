using Windows.Devices.Radios;

namespace WindowsBar.Sys;

/// <summary>Wi-Fi и Bluetooth: включены ли, включить, выключить. Долго, поэтому всё не в потоке окна.</summary>
static class Radios
{
    /// <summary>null - такого передатчика нет.</summary>
    public static async Task<bool?> IsOn(RadioKind kind) => await Find(kind) is { } r ? r.State == RadioState.On : null;

    public static async Task Set(RadioKind kind, bool on)
    {
        if (await Find(kind) is { } r) await r.SetStateAsync(on ? RadioState.On : RadioState.Off);
    }

    static async Task<Radio?> Find(RadioKind kind)
    {
        if (await Radio.RequestAccessAsync() != RadioAccessStatus.Allowed) return null;
        return (await Radio.GetRadiosAsync()).FirstOrDefault(r => r.Kind == kind);
    }
}
