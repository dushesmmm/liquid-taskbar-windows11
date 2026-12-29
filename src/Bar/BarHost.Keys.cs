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
        if (GlassPopup.Showing<StartPopup>()) { summoned = 0; GlassPopup.CloseCurrent(); CheckFullscreen(); return; }
        var front = Screen.FrontMonitor;
        var bar = bars.Find(b => b.Screen.Handle == front) ?? bars[0];
        if (bar.Hidden) Summon(bar);
        StartPopup.Open(bar, bar.AnchorOf(null));
    }

    void CheckFullscreen()
    {
        var busy = Fullscreen.Find(bars.ConvertAll(b => b.Screen));
        bars.ForEach(b => b.SetHidden(busy.Contains(b.Screen.Handle) && Lasts(b) && !StaysOver(b)));
        foreach (var b in bars) if (!busy.Contains(b.Screen.Handle)) covered.Remove(b.Screen.Handle);
        CheckBeat();
    }

    const int LingerMs = 4000;
    nint summoned; // монитор, где бар позвали поверх игры или видео
    long touched;

    // Win поверх полноэкранного окна: показываем бар вместе с «Пуском», чтобы достать Wi-Fi, звук и остальное.
    void Summon(BarWindow bar)
    {
        (summoned, touched) = (bar.Screen.Handle, Environment.TickCount64);
        bar.SetHidden(false);
    }

    /// <summary>Бар позвали поверх полного экрана, и он ещё нужен. Открыта панель или держат кнопку - нужен. Просто мышь на баре - несколько секунд: игра прячет курсор где попало.</summary>
    bool StaysOver(BarWindow bar)
    {
        if (summoned != bar.Screen.Handle) return false;
        var now = Environment.TickCount64;
        if (bar.Pointer.Busy) touched = now;
        if (GlassPopup.AnyOpen || bar.Pointer.Busy) return true;
        if (bar.Pointer.Over && now - touched < LingerMs) return true;
        summoned = 0;
        return false;
    }
}
