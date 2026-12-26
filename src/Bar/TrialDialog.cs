using System.Diagnostics;
using System.Numerics;
using Vortice.DirectWrite;
using Windows.UI.Composition;
using WindowsBar.Graphics;
using WindowsBar.Native;
using WindowsBar.Sys;

namespace WindowsBar.Bar;

/// <summary>Проба на 15 минут из установщика. Время вышло - спрашиваем посреди экрана, оставить бар или удалить.</summary>
sealed class TrialDialog : GlassWindow
{
    const float Wide = 420, Tall = 196, Inset = 24, ButtonTall = 44, Between = 12;
    const float ButtonWide = (Wide - 2 * Inset - Between) / 2, ButtonTop = Tall - Inset - ButtonTall;
    static TrialDialog? current;
    readonly ShapeVisual[] marks = new ShapeVisual[2];
    int pressed = -1;

    /// <summary>Сколько минут осталось, null - бар стоит насовсем.</summary>
    public static int? MinutesLeft => Settings.Current.TrialEnds is { } end ? Math.Max(0, (int)Math.Ceiling((end.ToUniversalTime() - DateTime.UtcNow).TotalMinutes)) : null;

    /// <summary>Зовёт ежесекундный таймер бара.</summary>
    public static void Check(Screen screen)
    {
        if (current == null && Settings.Current.TrialEnds is { } end && end.ToUniversalTime() <= DateTime.UtcNow) current = new(screen);
    }

    public static void Keep()
    {
        var s = Settings.Current;
        if (s.TrialEnds == null) return;
        if (s.TrialAutostart) Autostart.On = true;
        (s.TrialEnds, s.TrialAutostart, s.TrialForget) = (null, false, false);
        s.Save();
        current?.Dispose();
    }

    static void Delete()
    {
        // Программа удаления сама закроет бар и вернёт родную панель.
        var file = Path.Combine(AppContext.BaseDirectory, "Uninstall.exe");
        if (File.Exists(file))
            Process.Start(new ProcessStartInfo(file, Settings.Current.TrialForget ? "/silent /forget" : "/silent") { UseShellExecute = false })?.Dispose();
        Win32.PostQuitMessage(0);
    }

    TrialDialog(Screen screen) : base(ExNoActivate, "Бар: проба", BoundsOn(screen), screen.Scale)
    {
        var look = Theme.Current;
        var panel = new Island(Tall, look.Solid with { A = 200 }, look, Scale, Backdrop);
        panel.SetRect(new(Metrics.ShadowRoom), new(Wide, Tall));
        Group.Children.InsertAtTop(panel.Shadow);
        Group.Children.InsertAtTop(panel.Root);
        var all = panel.Content.Children;
        Write(all, T("15 минут прошли. Оставить бар?"), 20, FontWeight.SemiBold, look.Text, Inset, Inset);
        Write(all, T("Если удалить, вернётся обычная панель задач."), 14, FontWeight.Normal, look.TextDim, Inset, Inset + 36);
        Button(all, 0, T("Удалить"), look.Hover, look.Text, look);
        Button(all, 1, T("Оставить"), look.Text, look.Ink, look);
        Group.Opacity = 0;
        Show();
        Motion.Fade(Group, 1, 200);
    }

    void Button(VisualCollection to, int i, string text, Windows.UI.Color fill, Windows.UI.Color ink, Theme look)
    {
        var size = new Vector2(ButtonWide, ButtonTall);
        var at = new Vector2(Inset + i * (ButtonWide + Between), ButtonTop);
        var back = Island.Fill(size, ButtonTall / 2, Gfx.Compositor.CreateColorBrush(fill));
        back.Offset = new(at, 0);
        to.InsertAtTop(back);
        marks[i] = Island.Fill(size, ButtonTall / 2, Gfx.Compositor.CreateColorBrush(look.Hover));
        marks[i].Offset = new(at, 0);
        marks[i].Opacity = 0;
        to.InsertAtTop(marks[i]);
        var t = new TextVisual(15, FontWeight.SemiBold, ink, Scale);
        t.Set(text);
        t.Place(at.X + (ButtonWide - t.Size.X) / 2, at.Y + (ButtonTall - t.Size.Y) / 2);
        to.InsertAtTop(t.Root);
    }

    void Write(VisualCollection to, string text, float size, FontWeight weight, Windows.UI.Color color, float x, float y)
    {
        var t = new TextVisual(size, weight, color, Scale);
        t.Set(text, Wide - 2 * Inset);
        t.Place(x, y);
        to.InsertAtTop(t.Root);
    }

    static Rect BoundsOn(Screen s)
    {
        int w = (int)((Wide + 2 * Metrics.ShadowRoom) * s.Scale), h = (int)((Tall + 2 * Metrics.ShadowRoom) * s.Scale);
        int x = (s.Bounds.Left + s.Bounds.Right - w) / 2, y = (s.Bounds.Top + s.Bounds.Bottom - h) / 2;
        return new() { Left = x, Top = y, Right = x + w, Bottom = y + h };
    }

    int At(nint l)
    {
        var p = new Vector2((short)(l & 0xFFFF), (short)((l >> 16) & 0xFFFF)) / Scale - new Vector2(Metrics.ShadowRoom);
        if (p.Y < ButtonTop || p.Y >= ButtonTop + ButtonTall) return -1;
        for (var i = 0; i < 2; i++)
            if (p.X >= Inset + i * (ButtonWide + Between) && p.X < Inset + i * (ButtonWide + Between) + ButtonWide) return i;
        return -1;
    }

    protected override nint? OnMessage(uint msg, nint w, nint l)
    {
        switch (msg)
        {
            case 0x21: return 3; // MOUSEACTIVATE: фокус у работы не отбираем
            case 0x200:
                for (var i = 0; i < 2; i++) marks[i].Opacity = At(l) == i ? 1 : 0;
                return 0;
            case 0x201: pressed = At(l); return 0;
            case 0x202:
                var hit = At(l);
                if (hit < 0 || hit != pressed) { pressed = -1; return 0; }
                if (hit == 1) Keep(); else Delete();
                return 0;
        }
        return null;
    }

    public override void Dispose()
    {
        if (current == this) current = null;
        base.Dispose();
    }
}
