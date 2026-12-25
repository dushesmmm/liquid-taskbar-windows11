using WindowsBar.Native;

namespace WindowsBar.Bar;

/// <summary>Что делают клавиши, которые бар забрал у Windows.</summary>
sealed partial class BarHost
{
    /// <summary>Поменяли, какие клавиши забирает бар.</summary>
    public static void KeysChanged()
    {
        VolumeKeys.Sync(current!.Hwnd);
        SystemKeys.Sync(current.Hwnd, KeyMessage);
        if (!Settings.Current.PicturePeek) PicturePeek.Stop();
    }

    void HotKey(nint id)
    {
        if (id == SystemKeys.StartKey) ToggleStart();
        else if (id == SystemKeys.ViewKey) TaskView.Toggle(services.Apps);
        else if (id == SystemKeys.ClipboardKey) ClipboardPanel.Toggle();
        else if (id < SystemKeys.ClipboardKey) VolumeKeys.Press(id, services.Volume, bars[0].Screen);
    }

    void ToggleStart()
    {
        if (GlassPopup.Showing<StartPopup>()) { GlassPopup.CloseCurrent(); return; }
        var front = Screen.FrontMonitor;
        var bar = bars.Find(b => b.Screen.Handle == front) ?? bars[0];
        StartPopup.Open(bar, bar.AnchorOf(null));
    }
}
