using System.Numerics;
using System.Runtime.InteropServices;
using WindowsBar.Graphics;
using WindowsBar.Native;
using WindowsBar.Sys;

namespace WindowsBar.Bar;

/// <summary>Пробел в проводнике показывает крупно картинку под мышкой, а если там пусто - выбранную. Стрелки листают, пробел или Esc закрывают.
/// Проводник спрашивает свой поток, рисует поток окон.</summary>
sealed class PicturePeek : Window
{
    const uint ReadyMessage = 0x8012;
    const int FollowMs = 70;
    const float Part = 0.7f; // какую часть экрана может занять

    static PicturePeek? current;
    readonly AutoResetEvent wake = new(false);
    volatile nint explorer; // за каким окном следим, 0 - закрыто
    volatile bool stop;
    volatile Found? found;
    Point mouse; // где была мышь, когда нажали пробел
    PictureWindow? window;

    sealed record Found(Picture Picture, Screen Screen);

    PicturePeek() : base(ExToolWindow | ExNoActivate, "Бар: картинки")
    {
        var t = new Thread(Follow) { IsBackground = true, Name = "Картинки проводника" };
        t.SetApartmentState(ApartmentState.STA);
        t.Start();
    }

    /// <summary>Нажали пробел: открыть или закрыть.</summary>
    public static void Toggle()
    {
        current ??= new();
        if (current.explorer != 0) { Close(); return; }
        if (Demo.On)
        {
            if (Load(Path.Combine(Settings.Folder, "photo.png"), 0) is not { } photo) return;
            current.explorer = current.Hwnd;
            current.window = new(photo.Picture, photo.Screen, fade: true);
            return;
        }
        Win32.GetCursorPos(out current.mouse);
        current.explorer = Win32.GetForegroundWindow();
        SystemKeys.Looking = true;
        current.wake.Set();
    }

    public static void Close()
    {
        SystemKeys.Looking = false;
        if (current == null) return;
        current.explorer = 0;
        current.window?.Dispose();
        current.window = null;
    }

    public static void Stop()
    {
        Close();
        current?.Dispose();
        current = null;
    }

    void Follow()
    {
        while (true)
        {
            wake.WaitOne();
            string? chosen = null;
            var first = true;
            while (!stop && explorer is not 0 and var from)
            {
                try
                {
                    if (!ExplorerFiles.IsExplorer(from) || Win32.GetForegroundWindow() != from) { Send(from, null, close: true); break; }
                    var now = ExplorerFiles.Selected(from);
                    if (first)
                    {
                        first = false;
                        chosen = now;
                        var path = ExplorerFiles.Under(from, mouse) is { } under && Pictures.IsPicture(under) ? under : now;
                        if (path == null || !Pictures.IsPicture(path)) { Send(from, null, close: true); break; }
                        Send(from, Load(path, from), close: false);
                    }
                    else if (now != chosen) // на папке или тексте картинка прячется, листать дальше можно
                    {
                        chosen = now;
                        Send(from, now == null ? null : Load(now, from), close: false);
                    }
                }
                catch (Exception e) { Log.Error(e); Send(from, null, close: true); break; }
                Thread.Sleep(FollowMs);
            }
            if (stop) return;
        }
    }

    static Found? Load(string path, nint explorer)
    {
        var monitor = Win32.MonitorFromWindow(explorer, 1 /* PRIMARY */);
        if (Screen.All().Find(s => s.Handle == monitor) is not { } screen) return null;
        return Pictures.Load(path, (int)(screen.Work.Width * Part), (int)(screen.Work.Height * Part)) is { } p ? new(p, screen) : null;
    }

    void Send(nint from, Found? f, bool close)
    {
        found = f;
        Win32.PostMessageW(Hwnd, ReadyMessage, from, close ? 1 : 0);
    }

    protected override nint? OnMessage(uint msg, nint w, nint l)
    {
        if (msg != ReadyMessage) return null;
        if (w != explorer) return 0; // пока читали, уже закрыли
        if (l == 1) { Close(); return 0; }
        var old = window;
        window = found is { } f ? new(f.Picture, f.Screen, fade: old == null) : null; // новая встаёт поверх старой, без мигания
        old?.Dispose();
        return 0;
    }

    public override void Dispose()
    {
        stop = true;
        wake.Set();
        base.Dispose();
    }
}

/// <summary>Стекло с картинкой посреди экрана. Фокус остаётся у проводника, клик закрывает.</summary>
sealed class PictureWindow : GlassWindow
{
    const float Inset = 8;

    public PictureWindow(Picture picture, Screen screen, bool fade)
        : base(ExNoActivate, "Бар: картинка", BoundsFor(SizeOf(picture, screen), screen), screen.Scale, lens: false)
    {
        var size = SizeOf(picture, screen);
        var look = Theme.Current;
        var panel = new Island(size.Y, look.Panel, look, Scale, null);
        panel.SetRect(new(Metrics.ShadowRoom), size);
        Group.Children.InsertAtTop(panel.Shadow);
        Group.Children.InsertAtTop(panel.Root);
        var c = Gfx.Compositor;
        var image = c.CreateSpriteVisual();
        image.Size = new Vector2(picture.Width, picture.Height) / Scale;
        var middle = (size - image.Size) / 2 * Scale;
        image.Offset = new(new Vector2(MathF.Round(middle.X), MathF.Round(middle.Y)) / Scale, 0);
        image.Brush = c.CreateSurfaceBrush(Gfx.FromPixels(picture.Pixels, picture.Width, picture.Height));
        image.Clip = c.CreateGeometricClip(Island.Rounded(image.Size, Math.Min(Metrics.Radius - Inset, Math.Min(image.Size.X, image.Size.Y) / 2)));
        panel.Content.Children.InsertAtTop(image);
        if (fade) Group.Opacity = 0;
        Show();
        if (fade) Motion.Fade(Group, 1, 110);
    }

    // Совсем мелкой картинке нужна панель, на которой помещаются скругления.
    static Vector2 SizeOf(Picture p, Screen s) =>
        Vector2.Max(new Vector2(p.Width, p.Height) / s.Scale + new Vector2(2 * Inset), new(2 * Metrics.Radius));

    static Rect BoundsFor(Vector2 size, Screen s)
    {
        int w = (int)MathF.Ceiling((size.X + 2 * Metrics.ShadowRoom) * s.Scale), h = (int)MathF.Ceiling((size.Y + 2 * Metrics.ShadowRoom) * s.Scale);
        int x = (s.Work.Left + s.Work.Right - w) / 2, y = (s.Work.Top + s.Work.Bottom - h) / 2;
        return new() { Left = x, Top = y, Right = x + w, Bottom = y + h };
    }

    protected override nint? OnMessage(uint msg, nint w, nint l)
    {
        if (msg == 0x21) return 3; // MOUSEACTIVATE: фокус не берём
        if (msg != 0x202) return null;
        PicturePeek.Close();
        return 0;
    }
}
