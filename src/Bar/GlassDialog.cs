using System.Numerics;
using Vortice.DirectWrite;
using Windows.UI.Composition;
using WindowsBar.Graphics;
using WindowsBar.Native;

namespace WindowsBar.Bar;

/// <summary>Окошко посреди экрана с кнопками в ряд внизу. Фокус у работы не отбирает, само не закрывается.</summary>
abstract class GlassDialog : GlassWindow
{
    protected const float Inset = 24, ButtonTall = 44, Between = 12;
    readonly float wide, tall;
    readonly List<ShapeVisual> marks = [];
    readonly int count;
    int pressed = -1;

    protected static Theme Look => Theme.Current;
    protected VisualCollection Content { get; }
    float ButtonWide => (wide - 2 * Inset - (count - 1) * Between) / count;
    float ButtonTop => tall - Inset - ButtonTall;

    /// <param name="buttons">Слева направо, последняя - главная.</param>
    protected GlassDialog(string title, Screen screen, Vector2 size, params string[] buttons) : base(ExNoActivate, title, BoundsOn(screen, size), screen.Scale)
    {
        (wide, tall, count) = (size.X, size.Y, buttons.Length);
        var panel = new Island(tall, Look.Solid with { A = 236 }, Look, Scale, Backdrop);
        panel.SetRect(new(Metrics.ShadowRoom), size);
        Group.Children.InsertAtTop(panel.Shadow);
        Group.Children.InsertAtTop(panel.Root);
        Content = panel.Content.Children;
        for (var i = 0; i < count; i++) Button(i, buttons[i], i == count - 1);
    }

    protected void Appear()
    {
        Group.Opacity = 0;
        Show();
        Motion.Fade(Group, 1, 200);
    }

    void Button(int i, string text, bool main)
    {
        var size = new Vector2(ButtonWide, ButtonTall);
        var at = new Vector2(Inset + i * (ButtonWide + Between), ButtonTop);
        var back = Island.Fill(size, ButtonTall / 2, Gfx.Compositor.CreateColorBrush(main ? Look.Text : Look.Hover));
        back.Offset = new(at, 0);
        Content.InsertAtTop(back);
        var mark = Island.Fill(size, ButtonTall / 2, Gfx.Compositor.CreateColorBrush(Look.Hover));
        mark.Offset = new(at, 0);
        mark.Opacity = 0;
        marks.Add(mark);
        Content.InsertAtTop(mark);
        var t = new TextVisual(15, FontWeight.SemiBold, main ? Look.Ink : Look.Text, Scale);
        t.Set(text);
        t.Place(at.X + (ButtonWide - t.Size.X) / 2, at.Y + (ButtonTall - t.Size.Y) / 2);
        Content.InsertAtTop(t.Root);
    }

    protected void Write(string text, float size, FontWeight weight, Windows.UI.Color color, float x, float y, int lines = 1, bool icon = false)
    {
        var t = new TextVisual(size, weight, color, Scale, icon);
        t.Set(text, wide - x - Inset, lines);
        t.Place(x, y);
        Content.InsertAtTop(t.Root);
    }

    static Rect BoundsOn(Screen s, Vector2 size)
    {
        int w = (int)((size.X + 2 * Metrics.ShadowRoom) * s.Scale), h = (int)((size.Y + 2 * Metrics.ShadowRoom) * s.Scale);
        int x = (s.Bounds.Left + s.Bounds.Right - w) / 2, y = (s.Bounds.Top + s.Bounds.Bottom - h) / 2;
        return new() { Left = x, Top = y, Right = x + w, Bottom = y + h };
    }

    int At(nint l)
    {
        var p = new Vector2((short)(l & 0xFFFF), (short)((l >> 16) & 0xFFFF)) / Scale - new Vector2(Metrics.ShadowRoom);
        if (p.Y < ButtonTop || p.Y >= ButtonTop + ButtonTall) return -1;
        for (var i = 0; i < count; i++)
            if (p.X >= Inset + i * (ButtonWide + Between) && p.X < Inset + i * (ButtonWide + Between) + ButtonWide) return i;
        return -1;
    }

    protected abstract void Press(int button);

    protected override nint? OnMessage(uint msg, nint w, nint l)
    {
        switch (msg)
        {
            case 0x21: return 3; // MOUSEACTIVATE: фокус у работы не отбираем
            case 0x200:
                for (var i = 0; i < count; i++) marks[i].Opacity = At(l) == i ? 1 : 0;
                return 0;
            case 0x201: pressed = At(l); return 0;
            case 0x202:
                var hit = At(l);
                if (hit >= 0 && hit == pressed) Press(hit); else pressed = -1;
                return 0;
        }
        return null;
    }
}
