using System.Runtime.InteropServices;
using WindowsBar.Graphics;
using WindowsBar.Native;
using WindowsBar.Sys;

namespace WindowsBar.Bar;

/// <summary>Клавиши громкости. Забираем их у Windows, чтобы вместо её плашки показать свою. Выйдет бар - вернутся сами.</summary>
static class VolumeKeys
{
    const int Mute = 1, Down = 2, Up = 3;
    [DllImport("user32.dll")] static extern bool RegisterHotKey(nint h, int id, uint modifiers, uint key);
    [DllImport("user32.dll")] static extern bool UnregisterHotKey(nint h, int id);

    public static void Sync(nint hwnd)
    {
        foreach (var (id, key) in new (int, uint)[] { (Mute, 0xAD), (Down, 0xAE), (Up, 0xAF) })
        {
            UnregisterHotKey(hwnd, id);
            if (Settings.Current.VolumeKeys) RegisterHotKey(hwnd, id, 0, key);
        }
    }

    public static void Press(nint id, Volume volume, Screen screen)
    {
        if (id == Mute) volume.ToggleMute(); else volume.Change(id == Up ? 2 : -2);
        VolumeToast.Show(volume, screen);
    }
}

/// <summary>Стеклянная плашка громкости над баром. Мышь сквозь неё проходит, через полторы секунды тает.</summary>
sealed class VolumeToast : GlassWindow
{
    const float Wide = 280, Tall = 52, Inset = 8;
    const nint FadeTimer = 1, EndTimer = 2;
    static VolumeToast? current;
    readonly Slider bar;

    public static void Show(Volume volume, Screen screen)
    {
        if (!volume.Available) return;
        current ??= new(screen);
        current.Update(volume);
    }

    public static void Drop() => current?.Dispose();

    VolumeToast(Screen screen) : base(ExNoActivate | ExLayered | ExTransparent, "Бар: громкость", BoundsOn(screen), screen.Scale, lens: false)
    {
        var look = Theme.Current;
        var panel = new Island(Tall, look.Panel, look, Scale, null);
        panel.SetRect(new(Metrics.ShadowRoom), new(Wide, Tall));
        Group.Children.InsertAtTop(panel.Shadow);
        Group.Children.InsertAtTop(panel.Root);
        bar = new(new(Inset), Wide - 2 * Inset, Tall - 2 * Inset, 0, 100, 0, look, Scale, _ => { });
        panel.Content.Children.InsertAtTop(bar.Root);
        Group.Opacity = 0;
        Show();
    }

    static Rect BoundsOn(Screen s)
    {
        int w = (int)((Wide + 2 * Metrics.ShadowRoom) * s.Scale), h = (int)((Tall + 2 * Metrics.ShadowRoom) * s.Scale);
        var left = (s.Bounds.Left + s.Bounds.Right - w) / 2;
        var o = Settings.Current;
        var bottom = s.Floor - (int)((o.BarHeight + o.BarGap + 14 - Metrics.ShadowRoom) * s.Scale);
        return new() { Left = left, Top = bottom - h, Right = left + w, Bottom = bottom };
    }

    void Update(Volume v)
    {
        bar.Show(v.Muted ? 0 : v.Level);
        bar.SetIcon(v.Icon);
        bar.ShowNumber(v.Level.ToString(), v.Muted ? 0.5f : 1);
        Motion.Fade(Group, 1, 100);
        Win32.KillTimer(Hwnd, EndTimer);
        Win32.SetTimer(Hwnd, FadeTimer, 1500, 0);
    }

    protected override nint? OnMessage(uint msg, nint w, nint l)
    {
        if (msg != 0x113) return null;
        Win32.KillTimer(Hwnd, w);
        if (w == EndTimer) { Dispose(); return 0; }
        Motion.Fade(Group, 0, 200);
        Win32.SetTimer(Hwnd, EndTimer, 260, 0);
        return 0;
    }

    public override void Dispose()
    {
        if (current == this) current = null;
        base.Dispose();
    }
}
