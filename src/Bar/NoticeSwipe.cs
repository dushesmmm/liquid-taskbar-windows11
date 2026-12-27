using System.Numerics;
using WindowsBar.Graphics;
using WindowsBar.Native;

namespace WindowsBar.Bar;

/// <summary>Смахивание карточки: мышью, пальцем или двумя пальцами по тачпаду. В любую сторону, далеко или быстро - убирает, иначе карточка возвращается.</summary>
sealed partial class NoticesPanel
{
    const float DragStart = 6, Far = 90, Fast = 0.6f; // точки и точки в миллисекунду
    const float WheelStep = 60;
    const nint WheelTimer = 21, ThrowTimer = 22;
    const int WheelMs = 140, ThrowMs = 150;

    Card? held, moved; // схвачена, уже едет
    readonly List<Card> thrown = [];
    Vector2 grabbed;
    float shift, speed;
    long at;

    protected override nint? OnMessage(uint msg, nint w, nint l)
    {
        switch (msg)
        {
            case 0x201: // нажали
                (held, grabbed, shift, speed, at) = (At(PointOf(l)), PointOf(l), 0, 0, Environment.TickCount64);
                if (held != null && thrown.Contains(held)) held = null;
                if (held != null) Win32.SetCapture(Hwnd);
                return 0;
            case 0x200 when held != null:
                var x = PointOf(l).X - grabbed.X;
                if (moved == null && MathF.Abs(x) < DragStart) return 0;
                Move(held, x);
                return 0;
            case 0x202 when held != null:
                var was = moved;
                held = null;
                Win32.ReleaseCapture();
                if (was == null) break; // просто клик
                Drop(was);
                return 0;
            case 0x215 when held != null: // мышь отобрали
                held = null;
                if (moved != null) Back(moved);
                return 0;
            case 0x20E when held == null && (moved ?? At(mouse)) is { } c && !thrown.Contains(c): // колесо вбок
                Move(c, (moved == null ? 0 : shift) - (short)(w >> 16) / 120f * WheelStep);
                speed = 0; // у тачпада есть своя инерция, по скорости не судим
                if (MathF.Abs(shift) > 2 * Far) { Win32.KillTimer(Hwnd, WheelTimer); Drop(c); }
                else Win32.SetTimer(Hwnd, WheelTimer, WheelMs, 0);
                return 0;
            case 0x113 when w == WheelTimer:
                Win32.KillTimer(Hwnd, WheelTimer);
                if (held == null && moved != null) Drop(moved);
                return 0;
            case 0x113 when w == ThrowTimer:
                Win32.KillTimer(Hwnd, ThrowTimer);
                foreach (var c in thrown.ToArray()) Source.Remove(c.Of);
                thrown.Clear();
                return 0;
        }
        return base.OnMessage(msg, w, l);
    }

    void Move(Card c, float x)
    {
        var now = Environment.TickCount64;
        if (now > at) speed = 0.5f * speed + 0.5f * (x - shift) / (now - at);
        (moved, shift, at) = (c, x, now);
        c.Root.StopAnimation("Offset");
        c.Root.StopAnimation("Opacity");
        c.Root.Offset = new(Inset + x, c.Top, 0);
        c.Root.Opacity = 1 - 0.7f * MathF.Min(1, MathF.Abs(x) / (Size.X - 2 * Inset));
    }

    void Drop(Card c)
    {
        if (Environment.TickCount64 - at > 80) speed = 0; // остановился и отпустил
        if (MathF.Abs(shift) > Far || MathF.Abs(speed) > Fast && speed * shift > 0) Throw(c, MathF.Sign(shift));
        else Back(c);
    }

    void Back(Card c)
    {
        moved = null;
        Motion.Offset(c.Root, new(Inset, c.Top, 0));
        Motion.Fade(c.Root, 1);
    }

    void Throw(Card c, int side)
    {
        moved = null;
        if (thrown.Contains(c)) return;
        thrown.Add(c);
        Motion.Glide(c.Root, new(Inset + side * Size.X, c.Top, 0));
        Motion.Fade(c.Root, 0, ThrowMs);
        Win32.SetTimer(Hwnd, ThrowTimer, ThrowMs, 0);
    }
}
