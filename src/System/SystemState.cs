using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace WindowsBar.Sys;

/// <summary>Тёмная тема, запись экрана, заряд, блокировка.</summary>
static class SystemState
{
    [DllImport("user32.dll")] public static extern bool LockWorkStation();
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern nint SendMessageTimeoutW(nint h, uint msg, nint w, string l, uint flags, uint ms, out nint result);
    [StructLayout(LayoutKind.Sequential)] struct PowerStatus { public byte Line, Flag, Percent, Saver; public int Left, Full; }
    [DllImport("kernel32.dll")] static extern bool GetSystemPowerStatus(out PowerStatus s);

    [DllImport("user32.dll")] static extern void keybd_event(byte key, byte scan, uint flags, nint extra);

    /// <summary>Запись экрана в «Ножницах»: у неё нет своей команды, есть только Win+Shift+R.</summary>
    public static async void Record()
    {
        await Task.Delay(200); // панель успевает закрыться
        byte[] keys = [0x5B, 0x10, 0x52];
        foreach (var k in keys) keybd_event(k, 0, 0, 0);
        foreach (var k in keys.Reverse()) keybd_event(k, 0, 2, 0);
    }

    /// <summary>null - батареи нет.</summary>
    public static int? Battery => GetSystemPowerStatus(out var s) && (s.Flag & 128) == 0 && s.Percent <= 100 ? s.Percent : null;

    const string Personalize = @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
    public static bool Dark => Registry.GetValue(Personalize, "AppsUseLightTheme", 1) is 0;

    /// <summary>Тема всей Windows, как в «Параметрах».</summary>
    public static void SetDark(bool dark) => Task.Run(() =>
    {
        foreach (var name in new[] { "AppsUseLightTheme", "SystemUsesLightTheme" })
            Registry.SetValue(Personalize, name, dark ? 0 : 1, RegistryValueKind.DWord);
        SendMessageTimeoutW(0xFFFF, 0x1A, 0, "ImmersiveColorSet", 2 /* ABORTIFHUNG */, 200, out _);
    });
}
